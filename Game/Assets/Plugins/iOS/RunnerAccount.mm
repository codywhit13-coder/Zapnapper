// Sign in with Apple, a question for a name, and a safe place for the server's key.
// The game asks for the answers once a frame. A text given back is a copy that Unity frees.
#import <AuthenticationServices/AuthenticationServices.h>
#import <Security/Security.h>
#import <UIKit/UIKit.h>

extern "C" UIViewController *UnityGetGLViewController();

static NSString *signInAnswer, *nameAnswer;
static ASAuthorizationAppleIDButton *appleButton;
static bool appleButtonTapped;

static char *take(NSString *__strong *from)
{
    if (*from == nil) return NULL;
    char *copy = strdup((*from).UTF8String);
    *from = nil;
    return copy;
}

@interface RunnerAccount : NSObject <ASAuthorizationControllerDelegate, ASAuthorizationControllerPresentationContextProviding>
@property(nonatomic, strong) ASAuthorizationController *sheet;
@end

@implementation RunnerAccount
+ (RunnerAccount *)shared
{
    static RunnerAccount *one;
    static dispatch_once_t once;
    dispatch_once(&once, ^{ one = [RunnerAccount new]; });
    return one;
}
- (void)signIn:(NSString *)nonce
{
    ASAuthorizationAppleIDRequest *request = [[ASAuthorizationAppleIDProvider new] createRequest];
    // Neither a name nor an email address is asked for.
    request.requestedScopes = @[];
    request.nonce = nonce;
    self.sheet = [[ASAuthorizationController alloc] initWithAuthorizationRequests:@[ request ]];
    self.sheet.delegate = self;
    self.sheet.presentationContextProvider = self;
    [self.sheet performRequests];
}
- (ASPresentationAnchor)presentationAnchorForAuthorizationController:(ASAuthorizationController *)controller
{
    return UnityGetGLViewController().view.window;
}
- (void)authorizationController:(ASAuthorizationController *)controller didCompleteWithAuthorization:(ASAuthorization *)authorization
{
    self.sheet = nil;
    ASAuthorizationAppleIDCredential *person = (ASAuthorizationAppleIDCredential *)authorization.credential;
    if (![person isKindOfClass:ASAuthorizationAppleIDCredential.class] || person.identityToken == nil || person.authorizationCode == nil) {
        signInAnswer = @"failed";
        return;
    }
    signInAnswer = [NSString stringWithFormat:@"ok|%@|%@", [[NSString alloc] initWithData:person.identityToken encoding:NSUTF8StringEncoding],
        [[NSString alloc] initWithData:person.authorizationCode encoding:NSUTF8StringEncoding]];
}
- (void)authorizationController:(ASAuthorizationController *)controller didCompleteWithError:(NSError *)error
{
    self.sheet = nil;
    signInAnswer = error.code == ASAuthorizationErrorCanceled ? @"cancel" : @"failed";
}
- (void)tapped { appleButtonTapped = true; }
@end

extern "C" void RunnerSignIn(const char *nonce)
{
    signInAnswer = nil;
    [RunnerAccount.shared signIn:@(nonce)];
}

extern "C" char *RunnerSignInAnswer() { return take(&signInAnswer); }

extern "C" void RunnerAskName(const char *say, const char *now)
{
    nameAnswer = nil;
    UIAlertController *box = [UIAlertController alertControllerWithTitle:@"Your name on the board" message:@(say) preferredStyle:UIAlertControllerStyleAlert];
    NSString *start = @(now);
    [box addTextFieldWithConfigurationHandler:^(UITextField *field) {
        field.text = start;
        field.autocapitalizationType = UITextAutocapitalizationTypeWords;
        field.autocorrectionType = UITextAutocorrectionTypeNo;
        field.spellCheckingType = UITextSpellCheckingTypeNo;
        field.keyboardType = UIKeyboardTypeASCIICapable;
        field.clearButtonMode = UITextFieldViewModeWhileEditing;
        // Never offers the owner's real name.
        field.textContentType = UITextContentTypeNickname;
    }];
    __weak UIAlertController *weakBox = box;
    [box addAction:[UIAlertAction actionWithTitle:@"Cancel" style:UIAlertActionStyleCancel handler:^(UIAlertAction *action) { nameAnswer = @""; }]];
    UIAlertAction *save = [UIAlertAction actionWithTitle:@"Save" style:UIAlertActionStyleDefault handler:^(UIAlertAction *action) {
        nameAnswer = [weakBox.textFields.firstObject.text stringByTrimmingCharactersInSet:NSCharacterSet.whitespaceAndNewlineCharacterSet] ?: @"";
    }];
    [box addAction:save];
    box.preferredAction = save;
    UIViewController *under = UnityGetGLViewController();
    while (under.presentedViewController != nil && !under.presentedViewController.isBeingDismissed) under = under.presentedViewController;
    [under presentViewController:box animated:YES completion:nil];
}

extern "C" char *RunnerNameAnswer() { return take(&nameAnswer); }

static NSMutableDictionary *drawer(const char *name)
{
    return [@{
        (__bridge id)kSecClass : (__bridge id)kSecClassGenericPassword,
        (__bridge id)kSecAttrService : NSBundle.mainBundle.bundleIdentifier,
        (__bridge id)kSecAttrAccount : @(name)
    } mutableCopy];
}

extern "C" void RunnerKeep(const char *name, const char *value)
{
    NSMutableDictionary *item = drawer(name);
    SecItemDelete((__bridge CFDictionaryRef)item);
    if (value == NULL) return;
    item[(__bridge id)kSecValueData] = [@(value) dataUsingEncoding:NSUTF8StringEncoding];
    item[(__bridge id)kSecAttrAccessible] = (__bridge id)kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly;
    SecItemAdd((__bridge CFDictionaryRef)item, NULL);
}

extern "C" char *RunnerRecall(const char *name)
{
    NSMutableDictionary *item = drawer(name);
    item[(__bridge id)kSecReturnData] = @YES;
    CFTypeRef found = NULL;
    if (SecItemCopyMatching((__bridge CFDictionaryRef)item, &found) != errSecSuccess) return NULL;
    NSString *text = [[NSString alloc] initWithData:(__bridge_transfer NSData *)found encoding:NSUTF8StringEncoding];
    return text == nil ? NULL : strdup(text.UTF8String);
}

extern "C" void RunnerAppleButton(float x, float y, float width, float height)
{
    if (width <= 0) {
        appleButton.hidden = YES;
        appleButtonTapped = false;
        return;
    }
    UIView *view = UnityGetGLViewController().view;
    if (appleButton == nil) {
        appleButton = [ASAuthorizationAppleIDButton buttonWithType:ASAuthorizationAppleIDButtonTypeSignIn style:ASAuthorizationAppleIDButtonStyleWhite];
        appleButton.cornerRadius = 10;
        [appleButton addTarget:RunnerAccount.shared action:@selector(tapped) forControlEvents:UIControlEventTouchUpInside];
        [view addSubview:appleButton];
    }
    CGSize all = view.bounds.size;
    appleButton.frame = CGRectMake(x * all.width, y * all.height, width * all.width, height * all.height);
    appleButton.hidden = NO;
}

extern "C" bool RunnerAppleButtonTapped()
{
    bool was = appleButtonTapped;
    appleButtonTapped = false;
    return was;
}

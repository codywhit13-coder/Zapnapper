// Short taps from the iPhone's vibration motor, and its Reduce Motion setting.
#import <UIKit/UIKit.h>

static UIImpactFeedbackGenerator *impacts[4];
static UISelectionFeedbackGenerator *tick;
static UINotificationFeedbackGenerator *notice;

extern "C" void RunnerPrepare()
{
    if (tick != nil) return;
    impacts[0] = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
    impacts[1] = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleMedium];
    impacts[2] = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleHeavy];
    impacts[3] = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleSoft];
    tick = [[UISelectionFeedbackGenerator alloc] init];
    notice = [[UINotificationFeedbackGenerator alloc] init];
    [tick prepare];
}

extern "C" void RunnerTap(int kind)
{
    RunnerPrepare();
    if (kind >= 0 && kind < 4) { [impacts[kind] impactOccurred]; [impacts[kind] prepare]; }
    else if (kind == 4) { [tick selectionChanged]; [tick prepare]; }
    else if (kind == 5) [notice notificationOccurred:UINotificationFeedbackTypeSuccess];
    else if (kind == 6) [notice notificationOccurred:UINotificationFeedbackTypeError];
}

extern "C" bool RunnerLessMotion() { return UIAccessibilityIsReduceMotionEnabled(); }

#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

/// <summary>
/// Adds Apple's sign-in library to the Xcode project. While Resources/Server.txt holds an address it also writes
/// Zapnapper.entitlements, the permission to use Sign in with Apple; iphone.yml puts it into the app.
/// </summary>
public static class AppleAccount
{
    [PostProcessBuild(10)]
    public static void Add(BuildTarget target, string folder)
    {
        if (target != BuildTarget.iOS) return;
        string file = PBXProject.GetPBXProjectPath(folder);
        var project = new PBXProject();
        project.ReadFromFile(file);
        project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), "AuthenticationServices.framework", false);
        project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), "Security.framework", false);
        project.WriteToFile(file);

        if (File.ReadAllText("Assets/Resources/Server.txt").Trim().Length == 0) return;
        var list = new PlistDocument();
        list.root.CreateArray("com.apple.developer.applesignin").AddString("Default");
        list.WriteToFile(Path.Combine(folder, "Zapnapper.entitlements"));
    }
}
#endif

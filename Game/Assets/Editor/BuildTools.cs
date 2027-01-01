using System;
using System.IO;
using Runner.Rules;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>One-click builds. The app name and ID always come from Settings.txt.</summary>
public static class BuildTools
{
    private const string ScenePath = "Assets/Main.unity";

    [MenuItem("Runner/Build for iPhone (Xcode project)")]
    public static void BuildIOS()
    {
        Prepare();
        Build(BuildTarget.iOS, "Builds/iOS");
    }

    [MenuItem("Runner/Build for this PC")]
    public static void BuildWindows()
    {
        Prepare();
        // Only the PC build may talk to the test server on this PC, which has no certificate.
        PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
        try { Build(BuildTarget.StandaloneWindows64, "Builds/Windows/Game.exe"); }
        finally { PlayerSettings.insecureHttpOption = InsecureHttpOption.NotAllowed; AssetDatabase.SaveAssets(); }
    }

    /// <summary>Applies names and device options, and makes sure there is a scene to build.
    /// Unity's cloud build service can call this as its pre-export method.</summary>
    [MenuItem("Runner/Apply settings")]
    public static void Prepare()
    {
        var settings = new Settings(File.ReadAllText("Assets/Resources/Settings.txt"));
        PlayerSettings.productName = settings.GameName;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, settings.BundleId);
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, settings.BundleId);

        // Drawn by Art/make_icon.py. Unity makes every size from it.
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icon/AppIcon.png");
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

        // iPhone only, upright only. An iPad runs it as an iPhone app.
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.allowedAutorotateToPortrait = true;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = false;
        PlayerSettings.allowedAutorotateToLandscapeRight = false;
        PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;
        PlayerSettings.iOS.requiresFullScreen = true;
        PlayerSettings.iOS.targetOSVersionString = "17.0";
        // Swipes near the screen edge go to the game first; a second swipe reaches the iPhone's own controls.
        PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.All;
        PlayerSettings.iOS.appleEnableAutomaticSigning = true;

        // A tall window on the PC, shaped like a phone.
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 450;
        PlayerSettings.defaultScreenHeight = 975;
        PlayerSettings.resizableWindow = true;

        if (!File.Exists(ScenePath))
            EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single), ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
    }

    private static void Build(BuildTarget target, string path)
    {
        var options = new BuildPlayerOptions();
        options.scenes = new[] { ScenePath };
        options.target = target;
        options.locationPathName = path;
        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception("Build failed with " + report.summary.totalErrors + " error(s).");
        Debug.Log("Build finished: " + Path.GetFullPath(path));
    }
}

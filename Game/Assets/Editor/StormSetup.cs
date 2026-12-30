using System.IO;
using Runner.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds everything about the storm look that Unity keeps in files: the URP settings, the
/// Global Volume, the fog and moonlight in the scene, and the stolen bolt prefab.
/// Safe to run again after changing a number here.
/// </summary>
public static class StormSetup
{
    private const string Folder = "Assets/Rendering/";

    [MenuItem("Runner/Set up storm look")]
    public static void Apply()
    {
        Directory.CreateDirectory(Folder);
        PlayerSettings.colorSpace = ColorSpace.Linear;
        UsePipeline(Pipeline());
        VolumeProfile look = Look();
        Bolt();
        Scene(look);
        AssetDatabase.SaveAssets();
        Debug.Log("Storm look is set up.");
    }

    /// <summary>Both in one go, for trying out numbers quickly.</summary>
    public static void ApplyAndBuild() { Apply(); BuildTools.BuildWindows(); }

    private static T Asset<T>(string path) where T : ScriptableObject
    {
        var found = AssetDatabase.LoadAssetAtPath<T>(path);
        if (found != null) return found;
        found = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(found, path);
        return found;
    }

    // ------------------------------------------------------------ URP

    private static UniversalRenderPipelineAsset Pipeline()
    {
        var renderer = Asset<UniversalRendererData>(Folder + "StormRenderer.asset");
        renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
        renderer.renderingMode = RenderingMode.Forward;             // the cheapest on a phone, and there is only one extra light
        renderer.depthPrimingMode = DepthPrimingMode.Disabled;
        renderer.intermediateTextureMode = IntermediateTextureMode.Auto;
        EditorUtility.SetDirty(renderer);

        const string path = Folder + "StormURP.asset";
        var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
        if (urp == null)
        {
            urp = UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(urp, path);
        }
        var s = new SerializedObject(urp);
        Set(s, "m_SupportsHDR", true);
        Set(s, "m_HDRColorBufferPrecision", 0);                     // 32 bits: half the memory traffic of 64
        Set(s, "m_MSAA", 4);
        Set(s, "m_RenderScale", 1f);
        Set(s, "m_RequireDepthTexture", false);
        Set(s, "m_RequireOpaqueTexture", false);
        Set(s, "m_MainLightRenderingMode", 1);
        Set(s, "m_MainLightShadowsSupported", true);
        Set(s, "m_MainLightShadowmapResolution", 1024);
        Set(s, "m_ShadowDistance", 30f);
        Set(s, "m_ShadowCascadeCount", 1);
        Set(s, "m_SoftShadowsSupported", true);
        Set(s, "m_SoftShadowQuality", 1);                           // low
        Set(s, "m_AdditionalLightsRenderingMode", 1);               // per pixel, for the bolt
        Set(s, "m_AdditionalLightsPerObjectLimit", 1);
        Set(s, "m_AdditionalLightShadowsSupported", false);
        Set(s, "m_SupportsLightCookies", false);
        Set(s, "m_SupportsLightLayers", false);
        Set(s, "m_UseSRPBatcher", true);
        Set(s, "m_SupportsDynamicBatching", false);
        Set(s, "m_ColorGradingMode", 1);                   // HDR: ACES is baked into the lookup, which is far cheaper per pixel
        Set(s, "m_ColorGradingLutSize", 32);
        Set(s, "m_UseFastSRGBLinearConversion", true);
        Set(s, "m_SupportDataDrivenLensFlare", false);
        Set(s, "m_SupportScreenSpaceLensFlare", false);
        Set(s, "m_VolumeFrameworkUpdateMode", 1);                   // the look never changes while playing
        s.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(urp);
        return urp;
    }

    private static SerializedProperty Find(SerializedObject s, string name)
    {
        SerializedProperty p = s.FindProperty(name);
        if (p == null) throw new System.Exception("URP has no setting called " + name);
        return p;
    }

    private static void Set(SerializedObject s, string name, bool value) { Find(s, name).boolValue = value; }
    private static void Set(SerializedObject s, string name, int value) { Find(s, name).intValue = value; }
    private static void Set(SerializedObject s, string name, float value) { Find(s, name).floatValue = value; }

    private static void UsePipeline(RenderPipelineAsset urp)
    {
        GraphicsSettings.defaultRenderPipeline = urp;
        int now = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = urp;
        }
        QualitySettings.SetQualityLevel(now, false);
    }

    // ------------------------------------------------------------ Global Volume

    private static VolumeProfile Look()
    {
        var profile = Asset<VolumeProfile>(Folder + "StormLook.asset");
        Part<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);

        var bloom = Part<Bloom>(profile);
        bloom.threshold.Override(1.15f);        // only things brighter than white
        bloom.intensity.Override(0.55f);
        bloom.scatter.Override(0.62f);
        bloom.clamp.Override(24f);
        bloom.highQualityFiltering.Override(false);
        bloom.downscale.Override(BloomDownscaleMode.Quarter);
        bloom.maxIterations.Override(5);

        var vignette = Part<Vignette>(profile);
        vignette.intensity.Override(0.27f);
        vignette.smoothness.Override(0.45f);

        var grade = Part<ColorAdjustments>(profile);
        grade.postExposure.Override(0.65f);
        grade.contrast.Override(10f);
        EditorUtility.SetDirty(profile);
        return profile;
    }

    private static T Part<T>(VolumeProfile profile) where T : VolumeComponent
    {
        T part;
        if (profile.TryGet(out part)) return part;
        part = profile.Add<T>();
        AssetDatabase.AddObjectToAsset(part, profile);
        return part;
    }

    // ------------------------------------------------------------ the bolt

    private static void Bolt()
    {
        const string materialPath = Folder + "Electric.mat";
        var electric = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (electric == null)
        {
            electric = new Material(Resources.Load<Shader>("Electric"));
            AssetDatabase.CreateAsset(electric, materialPath);
        }

        var whole = new GameObject("StolenBolt");
        var bolt = whole.AddComponent<StolenBolt>();
        LineRenderer line = Line(whole.transform, "Lightning", electric, 0.34f, 19);
        var arcs = new LineRenderer[4];
        for (int i = 0; i < arcs.Length; i++) arcs[i] = Line(whole.transform, "Arc " + (i + 1), electric, 0.1f, 7);

        var lamp = new GameObject("Blue light");
        lamp.transform.SetParent(whole.transform, false);
        lamp.transform.localPosition = new Vector3(0f, 0f, 0.25f);
        var light = lamp.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.50f, 0.74f, 1f);
        light.intensity = 9f;
        light.range = 8f;
        light.shadows = LightShadows.None;
        light.renderMode = LightRenderMode.ForcePixel;

        bolt.Assemble(line, arcs, light);
        PrefabUtility.SaveAsPrefabAsset(whole, "Assets/Resources/StolenBolt.prefab");
        Object.DestroyImmediate(whole);
    }

    private static LineRenderer Line(Transform parent, string name, Material material, float width, int points)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = material;
        line.useWorldSpace = false;
        line.alignment = LineAlignment.View;
        line.textureMode = LineTextureMode.Stretch;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.lightProbeUsage = LightProbeUsage.Off;
        line.reflectionProbeUsage = ReflectionProbeUsage.Off;
        line.numCornerVertices = 2;
        line.numCapVertices = 1;
        line.positionCount = points;
        line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.2f, 1f), new Keyframe(0.7f, 0.8f), new Keyframe(1f, 0.12f));
        line.widthMultiplier = width;
        return line;
    }

    // ------------------------------------------------------------ the scene

    private static void Scene(VolumeProfile look)
    {
        BuildTools.Prepare();
        var scene = EditorSceneManager.OpenScene("Assets/Main.unity", OpenSceneMode.Single);
        foreach (GameObject old in scene.GetRootGameObjects()) if (old.name == "Storm") Object.DestroyImmediate(old);

        var storm = new GameObject("Storm");
        var moon = new GameObject("Moonlight").AddComponent<Light>();
        moon.transform.SetParent(storm.transform, false);
        moon.transform.rotation = Quaternion.Euler(42f, 218f, 0f);
        moon.type = LightType.Directional;
        moon.color = new Color(0.66f, 0.78f, 0.92f);
        moon.intensity = 1.5f;
        moon.shadows = LightShadows.Soft;
        moon.shadowStrength = 0.85f;

        var volume = new GameObject("Global Volume").AddComponent<Volume>();
        volume.transform.SetParent(storm.transform, false);
        volume.isGlobal = true;
        volume.sharedProfile = look;

        RenderSettings.sun = moon;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.0125f;            // half hidden at about 65 m, gone at 150 m
        RenderSettings.fogColor = new Color32(0x46, 0x55, 0x65, 255);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color32(0x30, 0x3A, 0x46, 255);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}

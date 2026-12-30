using UnityEditor;
using UnityEngine;

/// <summary>How sounds and the computed clouds are stored in the app. Applied by itself whenever a file is added or changed.</summary>
public sealed class ImportRules : AssetPostprocessor
{
    private void OnPreprocessAudio()
    {
        var importer = (AudioImporter)assetImporter;
        bool music = assetPath.Contains("/music");
        AudioImporterSampleSettings s = importer.defaultSampleSettings;
        // Music stays packed in memory; effects are unpacked at the start, so they play without delay.
        s.loadType = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
        s.quality = 0.6f;
        s.preloadAudioData = true;
        importer.defaultSampleSettings = s;
        importer.forceToMono = !music;
        importer.loadInBackground = false;
    }

    private void OnPreprocessTexture()
    {
        if (!assetPath.Contains("/Resources/Clouds/")) return;
        // Four amounts of light, not a picture: kept exactly as computed.
        var importer = (TextureImporter)assetImporter;
        importer.sRGBTexture = false;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.mipmapEnabled = true;
        bool path = assetPath.Contains("Path");
        importer.wrapModeU = path || assetPath.Contains("Front") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        importer.wrapModeV = path ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        importer.anisoLevel = path ? 6 : 1;
        importer.filterMode = FilterMode.Trilinear;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        var phone = importer.GetPlatformTextureSettings("iPhone");
        phone.overridden = true;
        phone.maxTextureSize = 2048;
        phone.format = path ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_4x4;
        importer.SetPlatformTextureSettings(phone);
    }
}

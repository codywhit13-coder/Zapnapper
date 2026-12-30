using UnityEditor;
using UnityEngine;

/// <summary>How sound files are stored in the app. Applied by itself whenever a file is added or changed.</summary>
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
}

using UnityEditor;
using UnityEngine;

// Длинные темы читаются потоком и лежат сжатыми: память слабого ноутбука не растёт.
public class MusicImport : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        if (!assetPath.Contains("/Resources/Music/")) return;
        var importer = (AudioImporter)assetImporter;
        var settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.Streaming;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = 0.55f;
        importer.defaultSampleSettings = settings;
    }
}

using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>How the recorded sounds (SoundBank) are imported: mono; the long beds stay packed in memory, the short ones are ready to play at once.</summary>
public class SoundImport : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        if (!assetPath.Contains("/Resources/Sounds")) return;
        var importer = (AudioImporter)assetImporter;
        importer.forceToMono = true;
        bool bed = new FileInfo(assetPath).Length > 100_000;
        var settings = importer.defaultSampleSettings;
        settings.loadType = bed ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = bed ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
        settings.quality = 0.7f;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;
    }
}

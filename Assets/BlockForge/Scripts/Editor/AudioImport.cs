using UnityEditor;
using UnityEngine;

namespace BlockForge.EditorTools
{
    /// <summary>Musiques : lues en continu depuis le stockage (presque rien en mémoire).</summary>
    sealed class AudioImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/Music/")) return;
            var im = (AudioImporter)assetImporter; im.loadInBackground = true; var s = im.defaultSampleSettings; s.loadType = AudioClipLoadType.Streaming; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.62f; im.defaultSampleSettings = s;
        }
    }
}

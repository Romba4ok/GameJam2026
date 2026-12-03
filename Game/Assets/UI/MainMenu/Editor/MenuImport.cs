using System.IO;
using UnityEditor;
using UnityEngine;

// Картинки меню не сжимаются и не округляются до степени двойки: они должны совпадать с референсом.
class MenuImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/UI/MainMenu/")) return;
        var importer = (TextureImporter)assetImporter;
        var name = Path.GetFileNameWithoutExtension(assetPath);
        var data = name == "noise" || name == "masks";
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.sRGBTexture = !data;
        importer.alphaIsTransparency = !data;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.wrapMode = name == "noise" || name == "panel_fill" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        importer.maxTextureSize = 2048;
    }
}

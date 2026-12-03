using System.IO;
using UnityEditor;
using UnityEngine;

// Настройки импорта временных ресурсов задаются именем файла, чтобы замена текстуры не требовала ручной настройки.
class PlaceholderImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/World/Placeholder/")) return;
        var importer = (TextureImporter)assetImporter;
        var name = Path.GetFileNameWithoutExtension(assetPath);
        importer.anisoLevel = 4;
        if (assetPath.Contains("/Resources/UI/"))
        {
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            return;
        }
        if (name.EndsWith("_n")) importer.textureType = TextureImporterType.NormalMap;
        else if (name.EndsWith("_m")) importer.sRGBTexture = false;
        else if (assetPath.EndsWith(".png"))
        {
            importer.alphaIsTransparency = true;
            importer.wrapMode = name == "rain" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.ToNearest;
        }
    }
}

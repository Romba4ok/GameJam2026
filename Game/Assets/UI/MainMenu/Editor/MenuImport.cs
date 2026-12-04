using System.IO;
using UnityEditor;
using UnityEngine;

// Картинки меню и инвентаря не сжимаются и не округляются до степени двойки: они должны совпадать с референсом.
class MenuImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        var expired = assetPath.StartsWith("Assets/UI/TimeExpired/");
        if (!expired && !assetPath.StartsWith("Assets/UI/MainMenu/") && !assetPath.StartsWith("Assets/UI/Inventory/")) return;
        var importer = (TextureImporter)assetImporter;
        var name = Path.GetFileNameWithoutExtension(assetPath);
        var data = name == "noise" || name == "masks";
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        var icon = assetPath.Contains("/Inventory/Icons/");
        importer.mipmapEnabled = icon; // одна картинка предмета и для ячейки, и для крупного вида
        if (icon) importer.filterMode = FilterMode.Trilinear;
        importer.sRGBTexture = !data;
        importer.alphaIsTransparency = !data;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.wrapMode = name == "noise" || name == "panel_fill" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        importer.maxTextureSize = 2048;
    }
}

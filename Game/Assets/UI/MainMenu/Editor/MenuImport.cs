using System.IO;
using UnityEditor;
using UnityEngine;

// Картинки меню, инвентаря, журнала и доски не сжимаются и не округляются до степени двойки: они должны совпадать с референсом.
class MenuImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/UI/MainMenu/") && !assetPath.StartsWith("Assets/UI/Inventory/") && !assetPath.StartsWith("Assets/UI/Quests/") && !assetPath.StartsWith("Assets/UI/Investigation/")) return;
        var importer = (TextureImporter)assetImporter;
        var name = Path.GetFileNameWithoutExtension(assetPath);
        var data = name == "noise" || name == "masks";
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        var icon = assetPath.Contains("/Inventory/Icons/") || assetPath.Contains("/Investigation/") && name != "board" && name != "thread";
        importer.mipmapEnabled = icon; // одна картинка предмета и для ячейки, и для крупного вида
        if (icon) importer.filterMode = FilterMode.Trilinear;
        importer.sRGBTexture = !data;
        importer.alphaIsTransparency = !data;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.wrapMode = name == "noise" || name == "panel_fill" || name == "thread" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        importer.maxTextureSize = 2048;
    }
}

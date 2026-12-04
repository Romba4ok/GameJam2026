using System.IO;
using UnityEditor;
using UnityEngine;

// Картинки меню, инвентаря, журнала, доски и HUD не сжимаются и не округляются до степени двойки: они должны совпадать с референсом.
class MenuImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/UI/MainMenu/") && !assetPath.StartsWith("Assets/UI/Inventory/") && !assetPath.StartsWith("Assets/UI/Quests/") && !assetPath.StartsWith("Assets/UI/Investigation/") && !assetPath.StartsWith("Assets/UI/Hud/") && !assetPath.StartsWith("Assets/UI/TimeExpired/") && !assetPath.StartsWith("Assets/UI/Upgrades/") && !assetPath.StartsWith("Assets/UI/Documents/")) return;
        var importer = (TextureImporter)assetImporter;
        var name = Path.GetFileNameWithoutExtension(assetPath);
        var data = name == "noise" || name == "masks";
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        var icon = assetPath.Contains("/Inventory/Icons/") || assetPath.Contains("/Investigation/") && name != "board" && name != "thread"
            || assetPath.StartsWith("Assets/UI/Hud/") && name != "ring"; // HUD уменьшает свои картинки на любом разрешении
        importer.mipmapEnabled = icon; // одна картинка предмета и для ячейки, и для крупного вида
        if (icon) importer.filterMode = FilterMode.Trilinear;
        importer.sRGBTexture = !data;
        importer.alphaIsTransparency = !data;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.wrapMode = name == "noise" || name == "panel_fill" || name == "thread" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        importer.maxTextureSize = 2048; // ring.png: 1280x1280
    }
}

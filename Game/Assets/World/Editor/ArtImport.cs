using UnityEditor;
using UnityEngine;

// Свечение моделей перенесено из Blender с силой до 25: под постобработкой игры это белые пятна. Оставляем цвет, ограничиваем яркость.
class ArtImport : AssetPostprocessor
{
    public const float MaxGlow = 1.8f, DialGlow = 0.2f; // циферблаты крупные и под лампами

    public override uint GetVersion() => 4;

    void OnPostprocessModel(GameObject root)
    {
        // Револьвер и патроны настроены раньше, их не трогаем.
        if (!assetPath.StartsWith("Assets/Art/") || assetPath.StartsWith("Assets/Art/Weapons/")) return;
        foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            foreach (var m in renderer.sharedMaterials)
            {
                if (!m || !m.IsKeywordEnabled("_EMISSION")) continue;
                var glow = m.GetColor("_EmissionColor");
                var max = m.name == "CH_ClockFace" ? DialGlow : MaxGlow;
                if (glow.maxColorComponent > max) m.SetColor("_EmissionColor", glow * (max / glow.maxColorComponent));
            }
    }
}

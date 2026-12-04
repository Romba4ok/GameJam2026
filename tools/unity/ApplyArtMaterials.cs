// Создаёт материалы URP по tools/blender/materials.json и назначает их моделям из Art/Locations, Art/Characters, Art/Props.
// Это не код игры: файл лежит вне Game/ и в проект не входит. Как запустить — tools/blender/README_materials.md.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class ApplyArtMaterials
{
    [System.Serializable] class Entry { public string name, color, glow, source; public float metal, rough, strength, alpha; }
    [System.Serializable] class Root { public List<Entry> materials; }

    const string Folder = "Assets/Art/Materials";
    static readonly Dictionary<string, float> Soft = new Dictionary<string, float> { ["WS_WindowLit"] = 0.8f, ["WS_TowerFace"] = 0.9f };
    static readonly string[] ModelFolders = { "Assets/Art/Locations", "Assets/Art/Characters", "Assets/Art/Props" };

    public static void Run()
    {
        var json = Path.GetFullPath(Path.Combine(Application.dataPath, "../../tools/blender/materials.json"));
        var data = JsonUtility.FromJson<Root>(File.ReadAllText(json));
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art", "Materials");
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var made = new Dictionary<string, Material>();
        foreach (var e in data.materials)
        {
            if (e.source == "vanderbilt_revolver.py") continue; // у револьвера свои материалы в Art/Weapons
            var path = $"{Folder}/{e.name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            Setup(m, e);
            EditorUtility.SetDirty(m);
            made[e.name] = m;
        }
        AssetDatabase.SaveAssets();

        int models = 0, links = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Model", ModelFolders))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) continue;
            var changed = false;
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (!(obj is Material src) || !made.TryGetValue(src.name, out var dst)) continue;
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src.name), dst);
                changed = true;
                links++;
            }
            if (!changed) continue;
            importer.SaveAndReimport();
            models++;
        }
        Debug.Log($"ApplyArtMaterials: materials {made.Count}, models {models}, links {links}");
    }

    static Color Hex(string hex, float alpha = 1f)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        c.a = alpha;
        return c;
    }

    static void Setup(Material m, Entry e)
    {
        m.SetColor("_BaseColor", Hex(e.color, e.alpha));
        m.SetFloat("_Metallic", e.metal);
        m.SetFloat("_Smoothness", Mathf.Clamp01(1f - e.rough));
        if (!string.IsNullOrEmpty(e.glow) && e.strength > 0)
        {
            // В Blender сила свечения 1…10, в URP хватает множителя до ~4: иначе всё засвечено блумом.
            // Большие светящиеся поверхности (окна, циферблат башни) под блумом игры уходят в белое: им слабее.
            var power = Soft.TryGetValue(e.name, out var soft) ? soft : Mathf.Clamp(e.strength * 0.4f, 0.3f, 4f);
            m.SetColor("_EmissionColor", Hex(e.glow) * power);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            m.SetColor("_EmissionColor", Color.black);
            m.DisableKeyword("_EMISSION");
        }
        var transparent = e.alpha < 0.999f;
        m.SetFloat("_Surface", transparent ? 1 : 0);
        m.SetFloat("_Blend", 0);
        m.SetFloat("_SrcBlend", transparent ? (float)UnityEngine.Rendering.BlendMode.SrcAlpha : (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_DstBlend", transparent ? (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : (float)UnityEngine.Rendering.BlendMode.Zero);
        m.SetFloat("_ZWrite", transparent ? 0 : 1);
        m.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
        if (transparent) m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); else m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = transparent ? (int)UnityEngine.Rendering.RenderQueue.Transparent : -1;
        m.SetShaderPassEnabled("DepthOnly", !transparent);
        m.SetShaderPassEnabled("ShadowCaster", !transparent);
    }
}

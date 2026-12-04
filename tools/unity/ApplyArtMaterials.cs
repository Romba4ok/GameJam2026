// Создаёт материалы URP по tools/blender/materials.json и назначает их моделям из Art/Locations, Art/Characters, Art/Props.
// Это не код игры: файл лежит вне Game/ и в проект не входит. Как запустить — tools/blender/README_materials.md.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class ApplyArtMaterials
{
    [System.Serializable] class Entry { public string name, color, glow, source, texture; public float metal, rough, strength, alpha, tile; }
    [System.Serializable] class Root { public List<Entry> materials; }

    const string Folder = "Assets/Art/Materials";
    const string Textures = "Assets/Art/Textures"; // T_<вид>.png и T_<вид>_N.png из tools/blender/make_textures.py
    static readonly Dictionary<string, float> Soft = new Dictionary<string, float> { ["WS_WindowLit"] = 0.8f, ["WS_TowerFace"] = 0.9f };
    // В сценах игры нет своих отражений, и гладкая вода под углом отражает серое небо по умолчанию. Лужам его
    // отключаем: остаются только блики от фонарей и окон, вода чёрная, как ночью.
    static readonly HashSet<string> NoSkyReflection = new HashSet<string> { "WS_Puddle", "WS_WetEdge", "WS_Ripple" };
    // Пряди-карточки (шерсть Пожирателя): своя картинка волосков с прозрачностью, Alpha Clip, видны с обеих сторон.
    static readonly Dictionary<string, string> Cards = new Dictionary<string, string> { ["TE_FurCards"] = "Assets/Art/Characters/Enemies/TE_FurStrands.png" };
    static readonly string[] ModelFolders = { "Assets/Art/Locations", "Assets/Art/Characters", "Assets/Art/Props" };

    public static void Run()
    {
        var json = Path.GetFullPath(Path.Combine(Application.dataPath, "../../tools/blender/materials.json"));
        var data = JsonUtility.FromJson<Root>(File.ReadAllText(json));
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art", "Materials");
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        PrepareTextures();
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

    static void PrepareTextures()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Textures }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
            var normal = path.EndsWith("_N.png");
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType == type && ti.wrapMode == TextureWrapMode.Repeat && ti.anisoLevel == 4) continue;
            ti.textureType = type;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.anisoLevel = 4;
            ti.sRGBTexture = !normal;
            ti.SaveAndReimport();
        }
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
        // Текстура поверхности: серый оттенок умножается на цвет, нормали дают рельеф. UV у моделей в метрах.
        var tex = string.IsNullOrEmpty(e.texture) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"{Textures}/T_{e.texture}.png");
        var nrm = tex ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{Textures}/T_{e.texture}_N.png") : null;
        m.SetTexture("_BaseMap", tex);
        m.SetTexture("_BumpMap", nrm);
        var scale = tex && e.tile > 0 ? Vector2.one / e.tile : Vector2.one;
        m.SetTextureScale("_BaseMap", scale);
        m.SetFloat("_BumpScale", 1f);
        if (nrm) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
        var noSky = NoSkyReflection.Contains(e.name);
        m.SetFloat("_EnvironmentReflections", noSky ? 0 : 1);
        if (noSky) m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); else m.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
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
        m.SetFloat("_Cull", 2);
        m.SetFloat("_AlphaClip", 0);
        m.DisableKeyword("_ALPHATEST_ON");
        if (Cards.TryGetValue(e.name, out var cardsPath)) SetupCards(m, cardsPath);
    }

    static void SetupCards(Material m, string path)
    {
        if (AssetImporter.GetAtPath(path) is TextureImporter ti && (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp || !ti.mipmapEnabled))
        {
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.mipmapEnabled = true;
            ti.mipMapsPreserveCoverage = true; // волоски не тают вдали
            ti.alphaTestReferenceValue = 0.35f;
            ti.SaveAndReimport();
        }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        m.SetTextureScale("_BaseMap", Vector2.one);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_AlphaClip", 1);
        m.SetFloat("_Cutoff", 0.35f);
        m.EnableKeyword("_ALPHATEST_ON");
        m.SetFloat("_Cull", 0);
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        m.SetOverrideTag("RenderType", "TransparentCutout");
    }
}

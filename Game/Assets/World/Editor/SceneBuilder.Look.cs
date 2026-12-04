using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Материалы, текстуры и постобработка из временных ресурсов Assets/World/Placeholder.
public static partial class SceneBuilder
{
    const string Placeholder = "Assets/World/Placeholder";
    const string Looks = Placeholder + "/Resources/Looks";
    const string PostDir = Placeholder + "/Resources/PostFx";

    static Material coal, brick, cobble, wood, gold, paper, blue, wine, violet, grey, iron, glow, ghost, rainMat;
    static Material parquet, boards, darkwood, wallGreen, wallViolet, plaster, plasterDark, tiles, tileFloor, stone, flagstone, marble,
        leather, velvet, linen, brass, glass, soot, wax, flame, spark, mist, steam, mote, books1, books2, books3, books4;

    static void MakeMaterials()
    {
        brick = Surface("Brick", "brick", "A58A82", 2.2f, 0.7f, 1.3f);
        stone = Surface("Stone", "stone", "8D8794", 2.6f, 0.65f, 1.3f);
        cobble = Surface("Cobble", "cobble", "6B7886", 2.4f, 1.35f, 1.4f); // мокрая брусчатка
        parquet = Surface("Parquet", "parquet", "8A6A50", 2.2f, 0.9f);
        boards = Surface("Boards", "floor", "A8917A", 2.4f, 0.8f, 1.2f);
        wood = Surface("Wood", "wood", "8E6A4C", 1.1f, 0.75f);
        darkwood = Surface("DarkWood", "darkwood", "E0C4AC", 1.4f, 0.8f);
        wallGreen = Surface("WallGreen", "wallpaper", "6E7A62", 2.2f, 0.35f, 0.7f);
        wallViolet = Surface("WallViolet", "wallpaper", "6A5A78", 2.2f, 0.35f, 0.7f);
        plaster = Surface("Plaster", "plaster", "7E928A", 2.8f, 0.35f);
        plasterDark = Surface("PlasterDark", "paint", "6A5C52", 3f, 0.3f);
        tiles = Surface("Tile", "tiles", "93A89C", 1.6f, 1.2f);
        tileFloor = Surface("TileFloor", "tiles", "6C7A72", 2.4f, 1.1f);
        flagstone = Surface("Flagstone", "rock", "9A94A4", 3f, 0.9f, 1.4f);
        marble = Surface("Marble", "marble", "9C93A6", 2.6f, 1.15f);
        leather = Surface("LeatherBrown", "leather", "8A5E44", 0.7f, 0.8f);
        velvet = Surface("Velvet", "fabric", "7C2C34", 0.6f, 0.25f, 1.4f);
        linen = Surface("Linen", "fabric", "B9B2A0", 0.8f, 0.2f);
        iron = Surface("Iron", "metal", "7C828A", 1f, 0.45f, 1f, 0.7f);
        brass = Surface("Brass", "metal", "D8AE66", 0.8f, 0.62f, 0.6f, 0.85f);
        gold = Surface("Gold", "metal", "C9A560", 0.9f, 0.68f, 0.4f, 0.8f);
        coal = Mat("Coal", "14161B", 0.2f);
        soot = Mat("Soot", "1B1714", 0.05f);
        grey = Mat("Grey", "6C747A", 0.2f);
        wine = Surface("Wine", "fabric", "80343C", 0.7f, 0.2f);
        paper = Picture("Paper", "letter", "E8E0CC", 0.05f);
        blue = Mat("Blue", "5CAFCF", 0.8f, 0f, 2.2f);
        violet = Mat("Violet", "8966B5", 0.6f, 0f, 1.6f);
        glow = Mat("Glow", "FFD27A", 0.2f, 0f, 3.2f);
        wax = Mat("Wax", "D9CBA6", 0.3f, 0f, 0.12f);
        flame = Mat("Flame", "FFB65A", 0f, 0f, 4.5f);
        glass = Transparent("Glass", "Universal Render Pipeline/Lit", new Color(0.6f, 0.75f, 0.8f, 0.22f));
        glass.SetFloat("_Smoothness", 0.92f);
        ghost = Transparent("Ghost", "Universal Render Pipeline/Unlit", new Color(0.45f, 0.78f, 0.95f, 0.34f));
        rainMat = Transparent("Rain", "Universal Render Pipeline/Particles/Unlit", new Color(0.66f, 0.76f, 0.92f, 0.16f));
        spark = Soft("Spark", new Color(1f, 0.86f, 0.56f, 0.75f), true);
        mote = Soft("Mote", new Color(1f, 0.9f, 0.7f, 0.35f), true);
        mist = Soft("Mist", new Color(0.55f, 0.65f, 0.78f, 0.075f), false);
        steam = Soft("Steam", new Color(0.86f, 0.86f, 0.84f, 0.17f), false);
        books1 = Surface("BookRed", "leather", "D8605A", 0.5f, 0.75f);
        books2 = Surface("BookGreen", "leather", "7FA886", 0.5f, 0.75f);
        books3 = Surface("BookBlue", "leather", "7C94C0", 0.5f, 0.75f);
        books4 = Surface("BookTan", "leather", "F0C886", 0.5f, 0.75f);
        Runtime("Cloth", "fabric", 0.5f, 0.22f, 0f, 1.2f);
        Runtime("Leather", "leather", 0.45f, 0.42f, 0f, 1f);
        Runtime("Brass", "metal", 0.5f, 0.6f, 0.8f, 0.6f);
        Runtime("Iron", "metal", 0.7f, 0.42f, 0.7f, 1f);
    }

    static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        return c;
    }

    static Texture2D Tex(string file)
    {
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Placeholder}/Textures/{file}");
        if (!texture) Debug.LogError("Нет временной текстуры " + file + ": запустите tools/visuals/gen_assets.py");
        return texture;
    }

    static Material Asset(string name, string shader, string folder = Materials)
    {
        var path = $"{folder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(material, path);
        }
        else material.shader = Shader.Find(shader);
        return material;
    }

    static Material Mat(string name, string hex, float smooth = 0.15f, float metal = 0f, float emission = 0f)
    {
        var m = Asset(name, "Universal Render Pipeline/Lit");
        m.SetColor("_BaseColor", Hex(hex));
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        if (emission > 0)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", Hex(hex) * emission);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    // PBR-материал: цвет, нормали и маска (затенение, гладкость). meters — размер одного повтора.
    // metal >= 0 задаёт металл постоянными значениями, иначе гладкость берётся из маски.
    static Material Surface(string name, string set, string tint, float meters, float smooth, float bump = 1f, float metal = -1f, string folder = Materials)
    {
        var m = Asset(name, "Universal Render Pipeline/Lit", folder);
        m.SetColor("_BaseColor", Hex(tint));
        m.SetTexture("_BaseMap", Tex(set + "_c.jpg"));
        m.SetTextureScale("_BaseMap", Vector2.one / meters);
        m.SetTexture("_BumpMap", Tex(set + "_n.jpg"));
        m.SetFloat("_BumpScale", bump);
        m.EnableKeyword("_NORMALMAP");
        m.SetFloat("_Smoothness", smooth);
        if (metal < 0)
        {
            var mask = Tex(set + "_m.png");
            m.SetTexture("_MetallicGlossMap", mask);
            m.SetTexture("_OcclusionMap", mask);
            m.SetFloat("_OcclusionStrength", 0.9f);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.EnableKeyword("_OCCLUSIONMAP");
        }
        else m.SetFloat("_Metallic", metal);
        EditorUtility.SetDirty(m);
        return m;
    }

    // Материалы, которые берёт игровой код (Fx.Look) для персонажей и врагов.
    static void Runtime(string name, string set, float meters, float smooth, float metal, float bump)
    {
        Directory.CreateDirectory(Looks);
        AssetDatabase.Refresh();
        Surface(name, set, "FFFFFF", meters, smooth, bump, metal, Looks);
    }

    static Material Picture(string name, string texture, string tint = "FFFFFF", float smooth = 0.12f, float emission = 0f)
    {
        var m = Mat(name, tint, smooth);
        m.SetTexture("_BaseMap", Tex(texture + ".png"));
        if (emission > 0)
        {
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", Tex(texture + ".png"));
            m.SetColor("_EmissionColor", Color.white * emission);
        }
        return m;
    }

    static Material Transparent(string name, string shader, Color color)
    {
        var m = Asset(name, shader);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Surface", 1);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    // Плоские картинки с прозрачностью: пятна, трещины, силуэты, дождь на стекле.
    static Material Overlay(string name, string texture, Color color, bool lit)
    {
        var m = Transparent(name, lit ? "Universal Render Pipeline/Lit" : "Universal Render Pipeline/Unlit", color);
        m.SetTexture("_BaseMap", Tex(texture + ".png"));
        if (lit) m.SetFloat("_Smoothness", 0f);
        return m;
    }

    static Material Soft(string name, Color color, bool additive)
    {
        var m = Transparent(name, "Universal Render Pipeline/Particles/Unlit", color);
        m.SetTexture("_BaseMap", Tex("soft.png"));
        if (additive) m.SetFloat("_DstBlend", (float)BlendMode.One);
        return m;
    }

    // Простой куб отражений: без него металл в закрытых комнатах выглядит чёрным.
    static Cubemap Reflection()
    {
        var path = Placeholder + "/Reflection.cubemap";
        var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        if (cube) return cube;
        cube = new Cubemap(32, TextureFormat.RGBA32, true);
        foreach (CubemapFace face in new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ })
        for (var y = 0; y < 32; y++)
        for (var x = 0; x < 32; x++)
        {
            var v = y / 31f;
            var c = face == CubemapFace.PositiveY ? new Color(0.28f, 0.33f, 0.42f) : face == CubemapFace.NegativeY ? new Color(0.05f, 0.04f, 0.035f)
                : Color.Lerp(new Color(0.34f, 0.28f, 0.22f), new Color(0.07f, 0.06f, 0.06f), v);
            if (face != CubemapFace.NegativeY && (x - 9) * (x - 9) + (y - 11) * (y - 11) < 9) c = new Color(1f, 0.82f, 0.55f);
            cube.SetPixel(face, x, y, c);
        }
        cube.Apply();
        AssetDatabase.CreateAsset(cube, path);
        return cube;
    }

    static T Effect<T>(VolumeProfile profile) where T : VolumeComponent
    {
        var component = profile.Add<T>(false);
        component.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(component, profile);
        return component;
    }

    static void Profile(string name, Action<VolumeProfile> fill)
    {
        var path = $"{PostDir}/{name}.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (!profile)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
        }
        foreach (var old in new List<VolumeComponent>(profile.components))
            if (old) UnityEngine.Object.DestroyImmediate(old, true);
        profile.components.Clear();
        fill(profile);
        EditorUtility.SetDirty(profile);
    }

    // Профили лежат ассетами, чтобы сборка не выбросила нужные варианты шейдеров.
    static void PostProfiles()
    {
        Directory.CreateDirectory(PostDir);
        AssetDatabase.Refresh();
        Profile("Base", p =>
        {
            // Холодные тени против тёплого света ламп; кривая без заваливания теней в черноту.
            Effect<Tonemapping>(p).mode.Override(TonemappingMode.Neutral);
            var bloom = Effect<Bloom>(p);
            bloom.intensity.Override(1.15f);
            bloom.threshold.Override(0.9f);
            bloom.scatter.Override(0.68f);
            var grade = Effect<ColorAdjustments>(p);
            grade.postExposure.Override(0.55f);
            grade.contrast.Override(15f);
            grade.saturation.Override(4f);
            var split = Effect<ShadowsMidtonesHighlights>(p);
            split.shadows.Override(new Vector4(0.9f, 0.98f, 1.14f, 0.05f));
            split.highlights.Override(new Vector4(1.08f, 1f, 0.88f, 0f));
            var vignette = Effect<Vignette>(p);
            vignette.intensity.Override(0.33f);
            vignette.smoothness.Override(0.55f);
            var grain = Effect<FilmGrain>(p);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.16f);
        });
        Profile("Stop", p =>
        {
            var grade = Effect<ColorAdjustments>(p);
            grade.saturation.Override(-72f);
            grade.contrast.Override(22f);
            grade.colorFilter.Override(new Color(0.74f, 0.88f, 1.12f));
            Effect<ChromaticAberration>(p).intensity.Override(0.22f);
        });
        Profile("Slow", p =>
        {
            var grade = Effect<ColorAdjustments>(p);
            grade.saturation.Override(-30f);
            grade.colorFilter.Override(new Color(0.94f, 0.85f, 1.12f));
            Effect<ChromaticAberration>(p).intensity.Override(0.3f);
            var blur = Effect<MotionBlur>(p);
            blur.intensity.Override(0.6f);
            blur.clamp.Override(0.08f);
        });
        Profile("Rewind", p =>
        {
            var grade = Effect<ColorAdjustments>(p);
            grade.saturation.Override(-50f);
            grade.colorFilter.Override(new Color(0.82f, 0.95f, 1.1f));
            Effect<ChromaticAberration>(p).intensity.Override(0.9f);
            var bend = Effect<LensDistortion>(p);
            bend.intensity.Override(-0.28f);
            bend.scale.Override(1.03f);
        });
        Profile("Echo", p =>
        {
            var grade = Effect<ColorAdjustments>(p);
            grade.saturation.Override(-40f);
            grade.colorFilter.Override(new Color(0.84f, 0.96f, 1.1f));
            var bloom = Effect<Bloom>(p);
            bloom.intensity.Override(2.2f);
            bloom.threshold.Override(0.7f);
        });
    }
}

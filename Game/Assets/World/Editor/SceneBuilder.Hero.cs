using System.Linq;
using UnityEditor;
using UnityEngine;

// Главный герой: «Артур (II)» художника. В его ветке только FBX и текстуры, материалы URP и префаб собираются здесь.
public static partial class SceneBuilder
{
    const string HeroArt = "Assets/Art/Characters/Bosses/SecondArtur", HeroFolder = "Assets/Gameplay/Hero";

    static GameObject HeroPrefab()
    {
        var looks = HeroLooks();
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{HeroArt}/Arthur.fbx"));
        var triangles = 0;
        foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var unknown = skin.sharedMaterials.FirstOrDefault(m => !m || !looks.ContainsKey(m.name));
            if (unknown) Debug.LogError("Нет материала героя: " + unknown.name);
            skin.sharedMaterials = skin.sharedMaterials.Select(m => m && looks.TryGetValue(m.name, out var own) ? own : m).ToArray();
            if (skin.name != "Body") skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            triangles += (int)skin.sharedMesh.GetIndexCount(0) / 3;
            for (var i = 1; i < skin.sharedMesh.subMeshCount; i++) triangles += (int)skin.sharedMesh.GetIndexCount(i) / 3;
        }
        var bounds = model.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
        Debug.Log($"ГЕРОЙ: треугольников {triangles}, рост модели {bounds.size.y:0.000}");
        // Художник оставил руки опущенными, а код героя (прицел, оружие, жесты) рассчитан на позу T.
        foreach (var side in new[] { "Left", "Right" })
        {
            Transform upper = Fx.Find(model.transform, side + "UpperArm"), lower = Fx.Find(model.transform, side + "LowerArm"), hand = Fx.Find(model.transform, side + "Hand");
            var outward = new Vector3(Mathf.Sign(upper.position.x), 0, 0);
            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, outward) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, outward) * lower.rotation;
        }
        var prefab = PrefabUtility.SaveAsPrefabAsset(model, HeroFolder + "/Arthur.prefab");
        Object.DestroyImmediate(model);
        return prefab;
    }

    static System.Collections.Generic.Dictionary<string, Material> HeroLooks()
    {
        var looks = new System.Collections.Generic.Dictionary<string, Material>();
        // Цвета, металл и шероховатость из tools/blender/arthur_character.py (там они линейные).
        void Plain(string name, float r, float g, float b, float metal, float rough)
        {
            var m = Asset("Arthur_" + name, "Universal Render Pipeline/Lit", HeroFolder);
            m.SetColor("_BaseColor", new Color(r, g, b).gamma);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", 1f - rough);
            EditorUtility.SetDirty(m);
            looks["Arthur_" + name] = m;
        }
        // Текстурные: настройки отрисовки (обрезка по прозрачности, две стороны) как у Реджинальда.
        void Textured(string name, string texture, bool tinted = false)
        {
            var m = Asset("Arthur_" + name, "Universal Render Pipeline/Lit", HeroFolder);
            m.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>($"Assets/Art/Characters/Reginald/Materials/Reginald_{name}.mat"));
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{HeroArt}/Arthur_{texture}.png"));
            if (tinted) m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            looks["Arthur_" + name] = m;
        }
        if (!AssetDatabase.IsValidFolder(HeroFolder)) AssetDatabase.CreateFolder("Assets/Gameplay", "Hero");
        Plain("Skin", 0.52f, 0.30f, 0.20f, 0, 0.58f);
        Plain("Lips", 0.38f, 0.165f, 0.125f, 0, 0.5f);
        Plain("Hair", 0.024f, 0.013f, 0.007f, 0, 0.55f);
        Plain("HairWarm", 0.070f, 0.038f, 0.019f, 0, 0.55f);
        Plain("Teeth", 0.60f, 0.55f, 0.46f, 0, 0.25f);
        Plain("MouthDark", 0.030f, 0.008f, 0.007f, 0, 0.8f);
        Plain("Frame", 0.012f, 0.012f, 0.014f, 0.6f, 0.3f);
        Plain("FrameMetal", 0.45f, 0.43f, 0.40f, 1, 0.25f);
        Plain("Stubble", 0.105f, 0.062f, 0.043f, 0, 0.7f);
        Plain("NostrilDark", 0.055f, 0.018f, 0.012f, 0, 0.8f);
        Plain("Coat", 0.021f, 0.013f, 0.011f, 0, 0.72f);
        Plain("Velvet", 0.021f, 0.013f, 0.011f, 0, 0.72f);
        Plain("Vest", 0.105f, 0.012f, 0.016f, 0, 0.55f);
        Plain("GoldTrim", 0.50f, 0.32f, 0.10f, 1, 0.42f);
        Plain("Brocade", 0.50f, 0.32f, 0.10f, 1, 0.42f);
        Plain("Trousers", 0.017f, 0.012f, 0.010f, 0, 0.75f);
        Plain("Shirt", 0.70f, 0.62f, 0.48f, 0, 0.65f);
        Plain("Cravat", 0.68f, 0.60f, 0.46f, 0.05f, 0.42f);
        Plain("Gold", 0.62f, 0.40f, 0.12f, 1, 0.32f);
        Plain("Silver", 0.55f, 0.54f, 0.52f, 1, 0.28f);
        Plain("WatchFace", 0.80f, 0.72f, 0.56f, 0, 0.3f);
        Plain("Glove", 0.024f, 0.012f, 0.008f, 0, 0.42f);
        Plain("Shoe", 0.032f, 0.014f, 0.008f, 0.1f, 0.22f);
        Textured("Eye", "Eye");
        Textured("LipSkin", "Lips", true);
        Textured("HairCards", "HairStrands");
        Textured("HairCap", "HairBase");
        var glass = Transparent("Arthur_Glass", "Universal Render Pipeline/Lit", new Color(0.90f, 0.92f, 0.93f, 0.12f));
        looks["Arthur_Glass"] = glass;
        return looks;
    }
}

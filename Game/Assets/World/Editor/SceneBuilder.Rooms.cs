using System;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using Kind = Interactable.Kind;

// Архитектура, двери, персонажи и сюжетные предметы. Коллизии и состав объектов игры сохранены.
public static partial class SceneBuilder
{
    // Размеры текущего зала: по ним лампа решает, крепиться к стене или висеть на цепи.
    static float hallHalf = 5f, hallHeight = 4f;
    static bool hallRoofed = true;

    static GameObject Box(string name, Vector3 at, Vector3 size, Material mat, Transform parent = null, bool solid = true)
    {
        var go = Group(name, at);
        go.AddComponent<MeshFilter>().sharedMesh = Shapes.Box(size, Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > 2.5f ? 0f : 0.015f);
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (solid) go.AddComponent<BoxCollider>().size = size;
        if (parent) go.transform.SetParent(parent, true);
        return go;
    }

    static GameObject Decor(string name, Vector3 at, Vector3 size, Material mat, Transform parent = null) => Box(name, at, size, mat, parent, false);

    // ---------- стены ----------

    static void Hall(float from, float to, float half, Material floor, Material wall, float height = 4f, bool roof = true)
    {
        hallHalf = half;
        hallHeight = height;
        hallRoofed = roof;
        var length = to - from;
        var middle = (from + to) / 2;
        Box("Floor", new Vector3(0, -0.25f, middle), new Vector3(half * 2, 0.5f, length), floor);
        foreach (var s in new[] { -1, 1 })
        {
            Box(s < 0 ? "Wall L" : "Wall R", new Vector3(s * (half + 0.2f), height / 2, middle), new Vector3(0.4f, height, length), wall);
            Decor("Baseboard", new Vector3(s * (half - 0.03f), 0.11f, middle), new Vector3(0.06f, 0.22f, length), darkwood);
            Decor("Cornice", new Vector3(s * (half - 0.07f), height - 0.09f, middle), new Vector3(0.14f, 0.18f, length), roof ? darkwood : stone);
            Decor("Cornice lip", new Vector3(s * (half - 0.04f), height - 0.23f, middle), new Vector3(0.08f, 0.07f, length), roof ? wood : stone);
        }
        if (!roof) return;
        Box("Ceiling", new Vector3(0, height + 0.15f, middle), new Vector3(half * 2 + 0.8f, 0.3f, length), plasterDark);
        for (var z = from + 1.6f; z < to - 0.5f; z += 3.2f)
            Decor("Beam", new Vector3(0, height - 0.09f, z), new Vector3(half * 2, 0.18f, 0.24f), darkwood);
    }

    static void Trim(float x, float z, float width, float height)
    {
        Decor("Baseboard", new Vector3(x, 0.11f, z), new Vector3(width, 0.22f, 0.47f), darkwood);
        Decor("Cornice", new Vector3(x, height - 0.09f, z), new Vector3(width, 0.18f, 0.52f), darkwood);
    }

    // Поперечная стена с проходом 3 м посередине.
    static void Cross(float z, float half, Material mat, float height = 4f)
    {
        var side = half - 1.5f;
        foreach (var s in new[] { -1, 1 })
        {
            var x = s * (1.5f + side / 2);
            Box("Wall", new Vector3(x, height / 2, z), new Vector3(side, height, 0.4f), mat);
            Trim(x, z, side, height);
            Decor("Jamb", new Vector3(s * 1.62f, Mathf.Min(height, 3.5f) / 2, z), new Vector3(0.24f, Mathf.Min(height, 3.5f), 0.52f), darkwood);
            Decor("Plinth", new Vector3(s * 1.62f, 0.17f, z), new Vector3(0.3f, 0.34f, 0.58f), darkwood);
        }
        if (height <= 3.6f) return;
        Box("Lintel", new Vector3(0, (height + 3.5f) / 2, z), new Vector3(3f, height - 3.5f, 0.4f), mat);
        Decor("Architrave", new Vector3(0, 3.62f, z), new Vector3(3.62f, 0.24f, 0.54f), darkwood);
        Decor("Cornice", new Vector3(0, height - 0.09f, z), new Vector3(3f, 0.18f, 0.52f), darkwood);
    }

    static void EndWall(float z, float half, Material mat, float height = 4f)
    {
        Box("End", new Vector3(0, height / 2, z), new Vector3(half * 2 + 0.8f, height, 0.4f), mat);
        Trim(0, z, half * 2, height);
    }

    // Деревянные панели по низу стены. foot — середина стены у пола на её лицевой плоскости.
    static void Panelling(Vector3 foot, Vector3 inward, float length, float height = 1.1f)
    {
        var n = OnWall("Panelling", foot, inward);
        B(n, new Vector3(0, height / 2, 0.015f), new Vector3(length, height, 0.03f), darkwood, null, 0);
        B(n, new Vector3(0, height, 0.045f), new Vector3(length, 0.07f, 0.09f), wood);
        var count = Mathf.Max(1, Mathf.RoundToInt(length / 0.85f));
        for (var i = 0; i < count; i++)
        {
            var x = -length / 2 + (i + 0.5f) * length / count;
            B(n, new Vector3(x, height * 0.56f, 0.04f), new Vector3(length / count - 0.2f, height * 0.56f, 0.025f), wood, null, 0.012f);
        }
        for (var i = 0; i <= count; i++) B(n, new Vector3(-length / 2 + i * length / count, height / 2, 0.04f), new Vector3(0.08f, height, 0.045f), darkwood);
    }

    static void Pilaster(Vector3 foot, Vector3 inward, float height, Material mat)
    {
        var n = OnWall("Pilaster", foot, inward);
        B(n, new Vector3(0, height / 2, 0.06f), new Vector3(0.34f, height, 0.12f), mat, null, 0.02f);
        B(n, new Vector3(0, 0.2f, 0.09f), new Vector3(0.46f, 0.4f, 0.18f), mat, null, 0.03f);
        B(n, new Vector3(0, height - 0.28f, 0.09f), new Vector3(0.48f, 0.16f, 0.2f), mat, null, 0.04f);
    }

    // ---------- двери и преграды ----------

    // sign — резная вывеска над дверью (tools/visuals/gen_signs.py).
    static GameObject Door(string name, Vector3 floor, string sign, bool sideways = false)
    {
        var inward = sideways ? new Vector3(-Mathf.Sign(floor.x), 0, 0) : new Vector3(0, 0, floor.z > 1 ? -1 : 1);
        var root = Group(name, floor);
        var n = Node("Frame", floor, Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg, root.transform);
        var panel = Node("Panel", floor, 0, n);
        panel.localRotation = Quaternion.identity;
        Solid(panel, new Vector3(0, 1.75f, 0), new Vector3(3f, 3.5f, 0.3f));
        var model = Furniture(n, "GrandDoor");
        var lantern = Fx.Find(model, "Light_Warm");
        Point(lantern, Vector3.zero, "FFC27A", 6.5f, 1.5f).gameObject.AddComponent<Flicker>().amount = 0.07f;
        // Петли на осях створок: неподвижные латунные узлы, створка ходит вокруг них.
        foreach (var s in new[] { -1, 1 })
        foreach (var y in new[] { 0.5f, 1.75f, 3f })
            L(n, new Vector3(s * 1.5f, y, 0.16f), brass, 10, P(0, -0.15f), P(0.025f, -0.13f), P(0.042f, -0.12f), P(0.042f, 0.12f), P(0.025f, 0.13f), P(0, 0.17f));
        var swing = root.AddComponent<DoorSwing>();
        swing.left = Fx.Find(model, "GrandDoor_L");
        swing.right = Fx.Find(model, "GrandDoor_R");
        // Чернота в проёме нужна только сцене «Отпечаток»; обычно за дверью видна комната (SceneBuilder.Beyond).
        var dark = Node("Doorway", floor, 0, n);
        dark.localRotation = Quaternion.identity;
        Quad(dark, new Vector3(0, 1.74f, 0.12f), 2.96f, 3.46f, Mat("DoorDark", "050405", 0f));
        dark.gameObject.SetActive(false);
        // Вывеска висит над проёмом, фонарь под ней её и освещает.
        var plate = Overlay("Sign_" + sign, "sign_" + sign, Color.white, true);
        Quad(n, new Vector3(0, 4.19f, 0.34f), 2.4f, 0.8625f, plate, name: "Sign");
        return root;
    }

    // Приоткрытая декоративная дверь в нише: не интерактивна и без фонаря, чтобы не путать с проходом.
    static void AjarDoor(Vector3 foot, Vector3 inward, float open)
    {
        var model = Furniture(OnWall("Ajar door", foot, inward), "AjarDoor");
        var hinge = Fx.Find(model, "AjarDoor_Hinge");
        hinge.localRotation = Rot(0, -open, 0);
        Swing(hinge, Vector3.up, 2.5f, 0.7f); // ходит от сквозняка
    }

    // Преграда в проходе: по сюжетному флагу уезжает вверх.
    static void Gate(float z, string openWhen, string name)
    {
        var root = Group(name, new Vector3(0, 0, z));
        var n = Node("Bars", new Vector3(0, 0, z), 0, root.transform);
        Furniture(n, "Gate");
        var blocker = root.AddComponent<BoxCollider>();
        blocker.center = Vector3.up * 1.75f;
        blocker.size = new Vector3(3f, 3.5f, 0.3f);
        root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        var lift = root.AddComponent<GateLift>();
        lift.openWhen = openWhen;
        lift.bars = Node("Lift", new Vector3(0, 0, z), 0, n);
        lift.blocker = blocker;
        foreach (Transform part in n.Cast<Transform>().ToArray())
            if (part != lift.bars) part.SetParent(lift.bars, true);
    }

    // Отполированная плита с заклёпками: пули отскакивают.
    static void Plate(Vector3 at, Vector3 size)
    {
        var plate = Box("Ricochet plate", at, size, gold);
        plate.AddComponent<RicochetSurface>();
        var flat = size.x < size.z; // плита вдоль боковой стены
        var half = (flat ? size.z : size.x) / 2 - 0.12f;
        foreach (var face in new[] { -1, 1 })
        foreach (var y in new[] { -1, 1 })
        for (var s = -half; s <= half + 0.01f; s += half / Mathf.Max(1, Mathf.RoundToInt(half / 0.6f)))
        {
            var offset = flat ? new Vector3(face * size.x / 2, y * (size.y / 2 - 0.12f), s) : new Vector3(s, y * (size.y / 2 - 0.12f), face * size.z / 2);
            Decor("Rivet", at + offset, Vector3.one * 0.07f, iron, plate.transform);
        }
    }

    // ---------- персонажи ----------

    static Material Plain(string name, string hex, float smooth) => Mat(name, hex, smooth);

    static Figure.Look Dressed(string coat, string trousers, bool hat) => new Figure.Look
    {
        coat = Surface("Coat_" + coat, "fabric", coat, 0.5f, 0.2f),
        trousers = Surface("Cloth_" + trousers, "fabric", trousers, 0.5f, 0.15f),
        leather = Surface("BootLeather", "leather", "4A362A", 0.45f, 0.65f),
        skin = Plain("Skin", "A98571", 0.3f),
        hair = Plain("Hair", "231A16", 0.3f),
        metal = brass,
        hat = hat,
    };

    // Стоящий человек лицом в сторону yaw. Первый коллайдер — "Coat": по нему считается точка взаимодействия.
    static GameObject Person(string name, Vector3 at, float yaw, Action<Transform> figure, bool solid = true)
    {
        var root = Group(name, at);
        if (solid)
        {
            var hit = Node("Coat", at, 0, root.transform).gameObject.AddComponent<CapsuleCollider>();
            hit.center = Vector3.up * 0.8f;
            hit.radius = 0.3f;
            hit.height = 1.6f;
        }
        var body = Node("Body", at, yaw, root.transform);
        var pose = Living(body);
        figure(pose);
        root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        return root;
    }

    // Дыхание, шаг и жесты: поворачивается вложенный узел, а само «Body» остаётся кат-сценам и Patrol.
    static Transform Living(Transform body)
    {
        var pose = Node("Pose", body.position, 0, body);
        pose.localPosition = Vector3.zero;
        pose.localRotation = Quaternion.identity;
        pose.gameObject.AddComponent<Lively>();
        return pose;
    }

    static void Manner(GameObject person, string manner)
    {
        foreach (var one in person.GetComponentsInChildren<Lively>(true)) one.manner = manner;
    }

    // Модель из Art/Characters/People: лицом в +Z, ноги на полу.
    static Transform Human(Transform body, string name) => name == "Eleanor" ? Heroine(body) : Model(body, "Characters/People/" + name, yaw: 0);

    // Элеонора по эскизу (Art/Characters/Eleanor): гуманоидный скелет в позе T. Руки опускаются здесь,
    // а материалы глаз, губ и волос собираются по образцу Реджинальда: файлы художника не меняются.
    static Transform Heroine(Transform body)
    {
        var model = Model(body, "Characters/Eleanor/Eleanor", yaw: 0);
        foreach (var animator in model.GetComponentsInChildren<Animator>()) animator.enabled = false;
        var looks = HeroineLooks();
        foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            skin.sharedMaterials = skin.sharedMaterials.Select(m => looks.TryGetValue(m.name, out var own) ? own : m).ToArray();
            if (skin.name != "Body") skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        foreach (var side in new[] { "Left", "Right" })
        {
            Transform upper = Fx.Find(model, side + "UpperArm"), lower = Fx.Find(model, side + "LowerArm"), hand = Fx.Find(model, side + "Hand");
            var outward = Mathf.Sign(model.InverseTransformPoint(upper.position).x);
            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, model.TransformDirection(outward * 0.24f, -1f, 0)) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, model.TransformDirection(outward * 0.08f, -1f, 0.24f)) * lower.rotation;
        }
        return model;
    }

    // Клип художника гуманоидный, а фигуры ходят без аниматора (позы кодом): в копии FBX читаем его как кости.
    static AnimationClip HeroineWalk()
    {
        const string copy = "Assets/Gameplay/Animations/EleanorWalkSource.fbx", to = "Assets/Gameplay/Animations/Eleanor_Walk.anim";
        System.IO.Directory.CreateDirectory("Assets/Gameplay/Animations");
        AssetDatabase.DeleteAsset(copy);
        AssetDatabase.CopyAsset("Assets/Art/Characters/Eleanor/Eleanor@Walk.fbx", copy);
        var importer = (ModelImporter)AssetImporter.GetAtPath(copy);
        importer.animationType = ModelImporterAnimationType.Legacy;
        importer.SaveAndReimport();
        var source = AssetDatabase.LoadAllAssetsAtPath(copy).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (!source) { Debug.LogError("Нет клипа ходьбы Элеоноры"); return null; }
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(to);
        if (!clip) AssetDatabase.CreateAsset(clip = new AnimationClip(), to);
        EditorUtility.CopySerialized(source, clip);
        clip.name = "Eleanor_Walk";
        clip.legacy = true;
        clip.wrapMode = WrapMode.Loop;
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/Eleanor/Eleanor.fbx").transform;
        var paths = AnimationUtility.GetCurveBindings(clip).Select(b => b.path).Distinct().ToArray();
        var lost = paths.Where(p => p != "" && !model.Find(p)).ToArray();
        Debug.Log($"ХОДЬБА ЭЛЕОНОРЫ: костей {paths.Length}, не найдено {lost.Length}, длина {clip.length:0.00} с");
        if (lost.Length > 0 || paths.Length == 0) Debug.LogError("Клип ходьбы не подходит к модели: " + string.Join(", ", lost.Take(5)));
        EditorUtility.SetDirty(clip);
        AssetDatabase.DeleteAsset(copy);
        return clip;
    }

    static System.Collections.Generic.Dictionary<string, Material> HeroineLooks()
    {
        var looks = new System.Collections.Generic.Dictionary<string, Material>();
        void Like(string name, string texture = "", string hex = "")
        {
            var m = Asset("Eleanor_" + name, "Universal Render Pipeline/Lit");
            m.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>($"Assets/Art/Characters/Reginald/Materials/Reginald_{name}.mat"));
            if (texture != "") m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Characters/Eleanor/Eleanor_{texture}.png"));
            if (hex != "") m.SetColor("_BaseColor", Hex(hex));
            EditorUtility.SetDirty(m);
            looks["Eleanor_" + name] = m;
        }
        Like("Eye", "Eye");
        Like("LipSkin", "Lips");
        Like("HairCards", "HairStrands");
        Like("HairCap", "HairBase");
        Like("Hair", hex: "3C2A1E");
        return looks;
    }

    static GameObject Constable(string name, Vector3 at) => Person(name, at, -100, body =>
    {
        var lantern = Fx.Find(Human(body, "Constable"), "Light_Warm");
        Point(lantern, Vector3.zero, "FFB366", 3.4f, 1.15f); // фонарь Хейла видно через всю улицу
    });

    // Свидетель из петли и его мерцающие повторы; освобождённый — без них.
    static GameObject Witness(string name, Vector3 at, float yaw, bool looped)
    {
        var person = Person(name, at, yaw, body =>
    {
        var model = Human(body, "Witness");
        foreach (var i in new[] { 1, 2 })
        {
            var copy = Fx.Find(model, "Afterimage_" + i);
            if (looped) copy.gameObject.AddComponent<Shimmer>();
            else copy.gameObject.SetActive(false);
        }
    });
        Manner(person, "nervous");
        return person;
    }

    // Призрак эха: фигура из простых деталей полупрозрачным материалом.
    static void Spectral(Transform body) => Figured(body, new Figure.Look { coat = ghost, trousers = ghost, leather = ghost, skin = ghost, hair = ghost, metal = ghost, hat = true });

    static void Figured(Transform body, Figure.Look look)
    {
        Figure.Torso(body, look);
        Figure.Head(body, look);
        foreach (var s in new[] { -1, 1 })
        {
            var side = s < 0 ? "_L" : "_R";
            var hip = Node("Leg" + side, body.position, 0, body);
            hip.localPosition = new Vector3(s * 0.12f, 0.8f, 0);
            Figure.Leg(hip, look);
            var shoulder = Node("Arm" + side, body.position, 0, body);
            shoulder.localPosition = new Vector3(s * 0.34f, 1.38f, 0);
            shoulder.localRotation = Rot(s * 3, 0, s * 6);
            Figure.Arm(shoulder, look);
        }
    }

    static GameObject Echoes(string name, Vector3 at, string showWhen, string stamp)
    {
        var root = Group(name, at);
        var offsets = new[] { Vector3.zero, new Vector3(1.3f, 0, 0.6f) };
        for (var i = 0; i < offsets.Length; i++)
        {
            var figure = Person("Ghost " + i, at + offsets[i], i == 0 ? 65 : -115, Spectral, false);
            figure.transform.SetParent(root.transform, true);
            figure.transform.Find("Body").gameObject.AddComponent<Shimmer>();
            Manner(figure, "echo");
        }
        var light = Point(root.transform, new Vector3(0.65f, 1.4f, 0.3f), "6FC4EA", 4.5f, 1.1f);
        light.gameObject.AddComponent<Shimmer>();
        Particles("Echo dust", at + new Vector3(0.65f, 1.1f, 0.3f), new Vector3(2.4f, 2f, 1.6f), 40, 4f, 0.02f, 0.05f, new Vector3(0, 0.12f, 0), spark).transform.SetParent(root.transform, true);
        var words = Text(stamp, at + new Vector3(0.6f, 2.6f, 0), "8FD6F0");
        words.AddComponent<FaceCamera>();
        words.transform.SetParent(root.transform, true);
        When(root, showWhen);
        return root;
    }

    // ---------- сюжетные предметы ----------

    static void Glint(Transform root, Vector3 at, string hex = "FFD79A")
    {
        var node = Node("Glint", at, 0, root);
        var light = node.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = Hex(hex);
        light.range = 1.7f;
        light.intensity = 0.7f;
        Quad(node, Vector3.zero, 0.09f, 0.09f, spark, null, "Spark");
        node.gameObject.AddComponent<global::Glint>();
    }

    // Столик с предметом: "Stand" и "Object" несут коллизии, look рисует сам предмет вокруг центра "Object".
    static GameObject Thing(string name, Vector3 floor, Vector3 size, Action<Transform> look, float height = 0.9f)
    {
        var root = Group(name, floor);
        var yaw = Mathf.Abs(floor.x) < 0.5f ? 180 : floor.x > 0 ? -115 : 115; // лицом к середине комнаты
        if (height > 0) {
        var stand = Node("Stand", floor + Vector3.up * height / 2, 0, root.transform);
        Solid(stand, Vector3.zero, new Vector3(0.7f, height, 0.7f));
        var table = Node("Table", floor, 0, root.transform);
        L(table, Vector3.zero, darkwood, 18, P(0, 0), P(0.26f, 0), P(0.24f, 0.04f), P(0.07f, 0.1f), P(0.055f, 0.35f), P(0.085f, height * 0.55f), P(0.045f, height - 0.12f), P(0.12f, height - 0.06f));
        L(table, Vector3.zero, wood, 24, P(0, height - 0.06f), P(0.37f, height - 0.06f), P(0.4f, height - 0.035f), P(0.39f, height - 0.004f), P(0, height));
        L(table, Vector3.zero, velvet, 24, P(0.3f, height), P(0.29f, height + 0.006f), P(0, height + 0.006f));
        }
        var item = Node("Object", floor + Vector3.up * (height + size.y / 2 + 0.01f), yaw, root.transform);
        Solid(item, Vector3.zero, size);
        look(item);
        Glint(root.transform, floor + Vector3.up * (height + size.y + 0.22f));
        return root;
    }

    static Action<Transform> Sheet(string texture, string tint, float w, float h, bool seal = false) => item =>
    {
        var floor = -item.GetComponent<BoxCollider>().size.y / 2;
        var mat = Picture($"Sheet_{texture}_{tint}", texture, tint, 0.05f, 0.14f);
        Quad(item, new Vector3(0.025f, floor + 0.004f, -0.02f), w, h, mat, Rot(-90, 170, 0));
        Quad(item, new Vector3(0, floor + 0.012f, 0), w, h, mat, Rot(-90, 188, 0));
        if (seal) L(item, new Vector3(0.07f, floor + 0.012f, 0.12f), Plain("WaxRed", "8E2028", 0.55f), 12, P(0, 0), P(0.032f, 0), P(0.026f, 0.012f), P(0, 0.016f));
    };

    static Action<Transform> Envelope => item =>
    {
        var floor = -item.GetComponent<BoxCollider>().size.y / 2;
        B(item, new Vector3(0, floor + 0.006f, 0), new Vector3(0.27f, 0.012f, 0.17f), Plain("EnvelopePaper", "D9CBA6", 0.1f), null, 0.001f);
        foreach (var side in new[] { -1, 1 })
            B(item, new Vector3(side * 0.062f, floor + 0.0125f, 0.036f), new Vector3(0.145f, 0.0015f, 0.004f), Plain("EnvelopeFold", "8C7A56", 0.1f), Rot(0, side * 30, 0), 0);
        L(item, new Vector3(0, floor + 0.012f, 0), Plain("WaxRed", "8E2028", 0.55f), 12, P(0, 0), P(0.027f, 0), P(0.022f, 0.008f), P(0, 0.011f));
    };

    static GameObject Paper(string name, Vector3 floor) => Thing(name, floor, new Vector3(0.4f, 0.05f, 0.5f), Sheet("letter", "E8E0CC", 0.3f, 0.42f, true));

    static Action<Transform> Charred => item =>
    {
        var floor = -item.GetComponent<BoxCollider>().size.y / 2;
        Sheet("letter", "4A3A2C", 0.34f, 0.44f)(item);
        for (var i = 0; i < 14; i++)
            B(item, new Vector3(Roll(-0.24f, 0.24f), floor + 0.012f, Roll(-0.24f, 0.24f)), new Vector3(Roll(0.02f, 0.07f), 0.006f, Roll(0.02f, 0.06f)), soot, Rot(Roll(-12, 12), Roll(0, 360), Roll(-12, 12)), 0);
    };

    static Action<Transform> Portrait(string picture, float w, float h) => item =>
    {
        var stand = Node("Photo", item.position, 0, item);
        stand.localRotation = Rot(-9, 0, 0);
        Quad(stand, new Vector3(0, 0, 0.012f), w, h, Picture("Photo_" + picture, picture, "E6DCC8", 0.2f, 0.16f));
        Frame(stand, w, h, 0.028f, 0.03f, brass);
        B(stand, new Vector3(0, 0, -0.004f), new Vector3(w + 0.05f, h + 0.05f, 0.015f), darkwood);
        B(item, new Vector3(0, -h * 0.2f, -0.08f), new Vector3(0.05f, h * 0.7f, 0.012f), darkwood, Rot(24, 0, 0));
    };

    static Action<Transform> PocketWatch => item =>
    {
        // Модель стоит в рост с открытой крышкой: кладём её циферблатом вверх, крышкой от игрока.
        var floor = -item.GetComponent<BoxCollider>().size.y / 2;
        var watch = Model(item, "Props/MagicPocketWatch", Vector3.one * 1.25f);
        watch.localRotation = Rot(-90, 0, 0);
        watch.localPosition = new Vector3(0, floor + 0.03f, 0.13f);
    };

    static Action<Transform> RevolverOnCloth => item =>
    {
        var floor = -item.GetComponent<BoxCollider>().size.y / 2;
        B(item, new Vector3(0, floor + 0.012f, 0), new Vector3(0.46f, 0.016f, 0.3f), leather, Rot(0, 8, 0), 0.006f);
        var model = AssetDatabase.LoadAssetAtPath<GameplayConfig>(GameplayResources + "/GameplayConfig.asset")?.revolverModel;
        if (model)
        {
            var gun = (GameObject)PrefabUtility.InstantiatePrefab(model, item);
            gun.transform.localPosition = new Vector3(-0.02f, floor + 0.055f, -0.04f);
            gun.transform.localRotation = Rot(0, 74, 90);
            gun.transform.localScale = Vector3.one * 1.5f;
            foreach (var c in gun.GetComponentsInChildren<Collider>()) c.enabled = false;
        }
        else
        {
            B(item, new Vector3(0.06f, floor + 0.05f, 0), new Vector3(0.26f, 0.05f, 0.05f), iron);
            B(item, new Vector3(-0.1f, floor + 0.05f, -0.06f), new Vector3(0.08f, 0.05f, 0.14f), darkwood, Rot(0, 30, 0));
        }
        for (var i = 0; i < 3; i++)
            Rod(item, new Vector3(0.1f + i * 0.04f, floor + 0.028f, 0.09f + i % 2 * 0.012f), 0.009f, 0.05f, brass, Rot(90, i * 23, 0));
    };

    static Action<Transform> Workings => item =>
    {
        var floor = -item.GetComponent<BoxCollider>().size.y / 2;
        B(item, new Vector3(0, floor + 0.03f, 0), new Vector3(0.46f, 0.06f, 0.4f), darkwood);
        for (var i = 0; i < 3; i++)
        {
            var cog = Node("Cog", item.position, 0, item);
            cog.localPosition = new Vector3(-0.13f + i * 0.13f, floor + 0.085f + i % 2 * 0.035f, (i - 1) * 0.07f);
            var r = 0.1f - i * 0.018f;
            for (var k = 0; k < 6; k++) B(cog, Vector3.zero, new Vector3(r * 2, 0.018f, r * 0.24f), brass, Rot(0, k * 30, 0), 0.003f);
            L(cog, Vector3.zero, brass, 16, P(r * 0.55f, -0.012f), P(r * 0.8f, -0.012f), P(r * 0.8f, 0.012f), P(r * 0.55f, 0.012f));
            cog.gameObject.AddComponent<Spinner>().speed = new Vector3(0, i % 2 == 0 ? 28 : -42, 0);
        }
        L(item, new Vector3(0.15f, floor + 0.06f, -0.12f), glass, 14, P(0.07f, 0), P(0.075f, 0.1f), P(0.03f, 0.16f), P(0, 0.17f));
        L(item, new Vector3(0.15f, floor + 0.07f, -0.12f), blue, 6, P(0, 0), P(0.022f, 0.035f), P(0, 0.08f));
    };

    static Action<Transform> Shard(string hex) => item =>
    {
        var colour = Mat("Shard_" + hex, hex, 0.8f, 0.3f, 1.6f);
        var core = Node("Shard", item.position, 0, item);
        L(core, Vector3.zero, colour, 6, P(0, -0.16f), P(0.085f, -0.02f), P(0.06f, 0.07f), P(0, 0.2f));
        core.gameObject.AddComponent<Spinner>().speed = new Vector3(0, 34, 0);
        Anomaly(item.position, 0.34f, hex).transform.SetParent(item, true);
    };

    static Action<Transform> Dossier(Material cover, bool ribbon) => item =>
    {
        var floor = -item.GetComponent<BoxCollider>().size.y / 2;
        B(item, new Vector3(0, floor + 0.022f, 0), new Vector3(0.32f, 0.044f, 0.42f), paper, Rot(0, 6, 0), 0.006f);
        foreach (var y in new[] { 0.002f, 0.049f }) B(item, new Vector3(-0.006f, floor + y, 0), new Vector3(0.34f, 0.01f, 0.44f), cover, Rot(0, 6, 0), 0.004f);
        B(item, new Vector3(-0.17f, floor + 0.025f, -0.017f), new Vector3(0.025f, 0.058f, 0.44f), cover, Rot(0, 6, 0));
        if (ribbon) B(item, new Vector3(0, floor + 0.056f, 0), new Vector3(0.35f, 0.006f, 0.03f), velvet, Rot(0, 6, 0), 0.002f);
        else B(item, new Vector3(0.03f, floor + 0.056f, 0.05f), new Vector3(0.14f, 0.004f, 0.09f), brass, Rot(0, 6, 0), 0.001f);
    };

    static Action<Transform> ClockCase => item =>
    {
        var size = item.GetComponent<BoxCollider>().size;
        B(item, Vector3.zero, new Vector3(size.x, size.y, size.z), darkwood, null, 0.035f);
        B(item, new Vector3(0, size.y / 2 + 0.02f, 0), new Vector3(size.x + 0.08f, 0.05f, size.z + 0.08f), brass);
        L(item, new Vector3(0, 0, size.z / 2), brass, 24, P(0.2f, 0), P(0.2f, 0.02f), P(0.175f, 0.03f), P(0.17f, 0.008f)).transform.localRotation = Rot(90, 0, 0);
        Quad(item, new Vector3(0, 0, size.z / 2 + 0.012f), 0.35f, 0.35f, Overlay("ClockDial", "clockface", new Color(0.92f, 0.88f, 0.8f), true));
        B(item, new Vector3(0.035f, 0.045f, size.z / 2 + 0.022f), new Vector3(0.016f, 0.13f, 0.006f), soot, Rot(0, 0, -36), 0);
        B(item, new Vector3(-0.02f, -0.025f, size.z / 2 + 0.028f), new Vector3(0.022f, 0.085f, 0.006f), soot, Rot(0, 0, 140), 0);
        foreach (var s in new[] { -1, 1 }) L(item, new Vector3(s * (size.x / 2 + 0.03f), -0.08f, 0), brass, 10, P(0, -0.04f), P(0.045f, -0.02f), P(0.045f, 0.02f), P(0, 0.04f));
    };

    static Action<Transform> Pinned => item =>
    {
        var size = item.GetComponent<BoxCollider>().size;
        B(item, Vector3.zero, new Vector3(size.x, size.y, 0.035f), Surface("Cork", "fabric", "9A7250", 0.4f, 0.05f));
        Frame(item, size.x, size.y, 0.035f, 0.06f, darkwood);
        Clippings(item, size.x, size.y, 0.025f, 5);
    };

    // Заметки, фотографии и красные нити на пробке. Плоскость доски смотрит в +Z.
    static void Clippings(Transform board, float w, float h, float z, int count)
    {
        var pictures = new[] { "newspaper", "portrait_a", "letter", "portrait_b", "photo", "letter" };
        var thread = Plain("Thread", "9A2028", 0.2f);
        var pins = new Vector3[count];
        for (var i = 0; i < count; i++)
        {
            var cw = Mathf.Min(w * 0.24f, 0.34f) * Roll(0.8f, 1.15f);
            var ch = cw * Roll(1.05f, 1.35f);
            var column = (i % 4 + 0.5f) / 4f;
            var at = new Vector3(Mathf.Lerp(-w / 2, w / 2, column) + Roll(-0.03f, 0.03f), (i / 4 % 2 == 0 ? 1 : -1) * h * 0.22f + Roll(-0.05f, 0.05f) - (count <= 4 ? h * 0.2f : 0), z + i * 0.0012f);
            var name = pictures[i % pictures.Length];
            Quad(board, at, cw, Mathf.Min(ch, h * 0.44f), Picture("Clip_" + name, name, "D8CDB4", 0.08f, 0.08f), Rot(0, 0, Roll(-9, 9)));
            pins[i] = at + new Vector3(0, Mathf.Min(ch, h * 0.44f) * 0.42f, 0.014f);
            L(board, pins[i], thread, 8, P(0, -0.012f), P(0.014f, 0), P(0, 0.012f));
        }
        for (var i = 0; i + 2 < count; i += 2)
        {
            var delta = pins[i + 2] - pins[i];
            B(board, (pins[i] + pins[i + 2]) / 2, new Vector3(delta.magnitude, 0.005f, 0.004f), thread, Rot(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg), 0);
        }
    }

    static Action<Transform> Mechanism => item =>
    {
        var size = item.GetComponent<BoxCollider>().size;
        B(item, new Vector3(0, -size.y / 2 + 0.05f, 0), new Vector3(0.62f, 0.1f, 0.62f), darkwood, null, 0.025f);
        foreach (var x in new[] { -0.26f, 0.26f })
        foreach (var z in new[] { -0.26f, 0.26f })
            L(item, new Vector3(x, -size.y / 2, z), brass, 10, P(0.028f, 0.08f), P(0.018f, 0.7f), P(0.035f, 0.76f), P(0, 0.8f));
        B(item, new Vector3(0, size.y / 2 - 0.16f, 0), new Vector3(0.62f, 0.05f, 0.62f), brass);
        for (var i = 0; i < 4; i++)
        {
            var at = item.position + new Vector3((i % 2) * 0.16f - 0.08f, -0.25f + i * 0.14f, (i - 1.5f) * 0.09f);
            Gear(at, 0.42f - i * 0.055f, (i % 2 == 0 ? 36 : -52), true).transform.SetParent(item, true);
        }
        L(item, new Vector3(0, size.y / 2 - 0.13f, 0), glass, 20, P(0.24f, 0), P(0.2f, 0.17f), P(0.1f, 0.25f), P(0, 0.27f));
        L(item, new Vector3(0, size.y / 2 - 0.09f, 0), violet, 6, P(0, 0), P(0.055f, 0.08f), P(0, 0.17f));
        Anomaly(item.position + Vector3.up * 0.4f, 0.8f).transform.SetParent(item, true);
    };

    static Action<Transform> Support => item =>
    {
        var half = item.GetComponent<BoxCollider>().size.y / 2;
        L(item, new Vector3(0, -half, 0), stone, 8, P(0, 0), P(0.17f, 0), P(0.14f, 0.07f), P(0.08f, 0.1f), P(0, 0.1f));
        var crystal = Node("Crystal", item.position, 0, item);
        crystal.localPosition = new Vector3(0, 0.06f, 0);
        L(crystal, Vector3.zero, blue, 6, P(0, -0.1f), P(0.07f, 0), P(0, 0.14f));
        crystal.gameObject.AddComponent<Spinner>().speed = new Vector3(0, 45, 0);
        Rod(item, new Vector3(0.19f, -half + 0.12f, 0), 0.016f, 0.28f, brass, Rot(0, 0, -34));
        L(item, new Vector3(0.268f, -half + 0.236f, 0), velvet, 10, P(0, -0.03f), P(0.032f, 0), P(0, 0.03f));
    };

    // Временной якорь: каменное основание, латунная клетка и вращающийся кристалл.
    static void Anchor(Vector3 floor, string flag = "")
    {
        var root = Group("Anchor", floor);
        Solid(Node("Base", floor + Vector3.up * 0.15f, 0, root.transform), Vector3.zero, new Vector3(0.9f, 0.3f, 0.9f));
        Solid(Node("Crystal", floor + Vector3.up * 1.1f, 0, root.transform), Vector3.zero, Vector3.one * 0.4f);
        var model = Model(root.transform, "Props/TimeAnchor", yaw: 0);
        Fx.Find(model, "TimeAnchor_Crystal").gameObject.AddComponent<Spinner>().speed = new Vector3(0, 60, 0);
        var spins = new[] { new Vector3(25, 0, 0), new Vector3(0, -35, 12), new Vector3(12, 0, -45) };
        for (var i = 0; i < 3; i++) Fx.Find(model, "TimeAnchor_Ring_" + (i + 1)).gameObject.AddComponent<Spinner>().speed = spins[i];
        var light = Point(root.transform, Vector3.up * 1.35f, "62C8F0", 6.5f, 1.6f);
        light.gameObject.AddComponent<Flicker>().speed = 2f;
        Particles("Anchor motes", floor + Vector3.up * 1.1f, new Vector3(0.7f, 1.2f, 0.7f), 22, 3f, 0.018f, 0.04f, new Vector3(0, 0.22f, 0), spark).transform.SetParent(root.transform, true);
        var hum = root.AddComponent<Emitter>();
        hum.kind = "gears";
        hum.volume = 0.18f;
        hum.range = 4f;
        Use(root, Kind.Anchor, "Временной якорь", "Активировать временной якорь", flag: flag);
    }

    // ---------- утварь, нужная только отдельным локациям ----------

    static void CoatStand(Vector3 floor) => Furniture(Node("Coat stand", floor), "CoatStand");

    static void Mirror(Vector3 centre, Vector3 inward, float w, float h, bool cracked)
    {
        var model = Furniture(OnWall("Mirror", centre, inward), "Mirror", new Vector3(w / 0.8f, h / 1.2f, 1f));
        model.localPosition = new Vector3(0, 0, 0.04f); // перед кафелем лечебницы, иначе низ зеркала тонет в нём
        Fx.Find(model, "Mirror_Crack").gameObject.SetActive(cracked);
    }

    static void Screen(Vector3 floor, float yaw) => Furniture(Node("Screen", floor, yaw), "Screen");

    static void Banner(Vector3 top, Vector3 inward, float w, float h)
    {
        var model = Furniture(OnWall("Banner", top, inward), "Banner", new Vector3(w / 0.9f, h / 2.6f, 1f));
        var sway = Fx.Find(model, "Banner_Cloth").gameObject.AddComponent<Sway>();
        sway.axis = Vector3.right;
        sway.angle = 1.2f;
        sway.speed = 0.6f;
    }

    static void Puddle(Vector3 at, float w, float d)
    {
        var water = Transparent("Puddle", "Universal Render Pipeline/Lit", new Color(0.04f, 0.06f, 0.09f, 0.78f));
        water.SetTexture("_BaseMap", Tex("soft.png"));
        water.SetFloat("_Smoothness", 0.96f);
        var n = Node("Puddle", at, Roll(0, 360));
        Quad(n, new Vector3(0, 0.012f, 0), w, d, water, Rot(-90, 0, 0));
    }

    static void Drip(Vector3 ceiling)
    {
        var drops = Particles("Drip", ceiling, new Vector3(0.05f, 0.05f, 0.05f), 4, 0.9f, 0.025f, 0.035f, Vector3.zero, rainMat);
        var main = drops.main;
        main.gravityModifier = 0.85f;
        main.startColor = new Color(0.8f, 0.9f, 1f, 1f);
        var renderer = drops.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 5;
        Puddle(new Vector3(ceiling.x, 0, ceiling.z), 0.8f, 0.7f);
    }

    // Окно фасада: тёплое жилое или тёмное, с переплётом и каменным подоконником.
    static void Casement(Vector3 centre, Vector3 inward, float w, float h, bool lit)
    {
        var n = OnWall("Casement", centre, inward);
        var pane = lit ? Mat("PaneLit", "C98A42", 0.6f, 0f, 1.5f) : Mat("PaneDark", "16222E", 0.93f, 0.4f);
        Quad(n, new Vector3(0, 0, 0.012f), w, h, pane);
        if (lit)
        {
            foreach (var s in new[] { -1, 1 })
                Shapes.Make(n, "Blind", Shapes.Folds(w * 0.24f, h, 2, 0.012f), Surface("Blind", "fabric", "7A4434", 0.5f, 0.1f), new Vector3(s * w * 0.4f, h / 2, 0.035f));
        }
        Frame(n, w, h, 0.07f, 0.1f, darkwood);
        B(n, new Vector3(0, 0, 0.055f), new Vector3(0.035f, h, 0.035f), darkwood);
        B(n, new Vector3(0, h * 0.14f, 0.055f), new Vector3(w, 0.03f, 0.035f), darkwood);
        B(n, new Vector3(0, -h / 2 - 0.1f, 0.1f), new Vector3(w + 0.3f, 0.09f, 0.2f), stone, null, 0.02f);
        B(n, new Vector3(0, h / 2 + 0.17f, 0.07f), new Vector3(w + 0.34f, 0.16f, 0.13f), stone, null, 0.03f);
    }
}

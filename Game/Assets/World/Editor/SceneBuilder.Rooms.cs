using System;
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

    static GameObject Door(string name, Vector3 floor, bool sideways = false)
    {
        var inward = sideways ? new Vector3(-Mathf.Sign(floor.x), 0, 0) : new Vector3(0, 0, floor.z > 1 ? -1 : 1);
        var root = Group(name, floor);
        var n = Node("Frame", floor, Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg, root.transform);
        var panel = Node("Panel", floor, 0, n);
        panel.localRotation = Quaternion.identity;
        Solid(panel, new Vector3(0, 1.75f, 0), new Vector3(3f, 3.5f, 0.3f));
        B(panel, new Vector3(0, 1.75f, 0), new Vector3(3f, 3.5f, 0.2f), darkwood, null, 0);
        foreach (var s in new[] { -1, 1 })
        {
            B(panel, new Vector3(s * 0.75f, 1.75f, 0.11f), new Vector3(1.42f, 3.42f, 0.04f), wood);
            foreach (var (y, h) in new[] { (0.62f, 0.7f), (1.68f, 1.05f), (2.86f, 0.9f) })
            {
                B(panel, new Vector3(s * 0.75f, y, 0.135f), new Vector3(1.02f, h, 0.03f), darkwood, null, 0.015f);
                B(panel, new Vector3(s * 0.75f, y, 0.155f), new Vector3(0.82f, h - 0.2f, 0.025f), wood, null, 0.012f);
            }
            B(panel, new Vector3(s * 0.14f, 1.2f, 0.16f), new Vector3(0.09f, 0.28f, 0.025f), brass);
            L(panel, new Vector3(s * 0.14f, 1.22f, 0.21f), brass, 12, P(0, -0.05f), P(0.045f, -0.025f), P(0.05f, 0.02f), P(0, 0.05f));
            foreach (var y in new[] { 0.5f, 3f }) B(panel, new Vector3(s * 1.25f, y, 0.14f), new Vector3(0.45f, 0.07f, 0.025f), iron);
            B(n, new Vector3(s * 1.62f, 1.8f, 0.08f), new Vector3(0.24f, 3.6f, 0.3f), darkwood, null, 0.03f);
        }
        B(n, new Vector3(0, 3.65f, 0.08f), new Vector3(3.6f, 0.22f, 0.32f), darkwood, null, 0.03f);
        B(n, new Vector3(0, 3.8f, 0.1f), new Vector3(3.8f, 0.08f, 0.36f), wood, null, 0.025f);
        B(n, new Vector3(0, 0.02f, 0.2f), new Vector3(3.1f, 0.04f, 0.3f), stone);
        Rod(n, new Vector3(0, 3.52f, 0.36f), 0.018f, 0.55f, brass, Rot(112, 0, 0));
        Lantern(n, new Vector3(0, 3.2f, 0.62f), "FFC27A", 0.9f);
        Point(n, new Vector3(0, 3.05f, 0.7f), "FFC27A", 6.5f, 1.5f).gameObject.AddComponent<Flicker>().amount = 0.07f;
        return root;
    }

    // Приоткрытая декоративная дверь в нише: не интерактивна и без фонаря, чтобы не путать с проходом.
    static void AjarDoor(Vector3 foot, Vector3 inward, float open)
    {
        var n = OnWall("Ajar door", foot, inward);
        B(n, new Vector3(0, 1.2f, 0.01f), new Vector3(1.1f, 2.4f, 0.02f), soot, null, 0);
        foreach (var s in new[] { -1, 1 }) B(n, new Vector3(s * 0.61f, 1.22f, 0.06f), new Vector3(0.13f, 2.44f, 0.12f), darkwood);
        B(n, new Vector3(0, 2.5f, 0.06f), new Vector3(1.35f, 0.13f, 0.14f), darkwood);
        var hinge = Node("Hinge", foot, 0, n);
        hinge.localPosition = new Vector3(-0.54f, 0, 0.09f);
        hinge.localRotation = Rot(0, -open, 0);
        B(hinge, new Vector3(0.53f, 1.18f, 0), new Vector3(1.06f, 2.36f, 0.06f), wood);
        foreach (var y in new[] { 0.65f, 1.72f }) B(hinge, new Vector3(0.53f, y, 0.035f), new Vector3(0.74f, 0.82f, 0.02f), darkwood);
        L(hinge, new Vector3(0.93f, 1.12f, 0.07f), brass, 10, P(0, -0.03f), P(0.032f, 0), P(0, 0.03f));
    }

    // Преграда в проходе, исчезающая по сюжетному флагу.
    static void Gate(float z, string openWhen, string name)
    {
        var root = Group(name, new Vector3(0, 0, z));
        var n = Node("Bars", new Vector3(0, 0, z), 0, root.transform);
        for (var x = -1.25f; x <= 1.26f; x += 0.3125f)
        {
            L(n, new Vector3(x, 0, 0), iron, 8, P(0.045f, 0), P(0.045f, 3.2f), P(0.07f, 3.24f), P(0, 3.48f));
        }
        foreach (var y in new[] { 0.25f, 1.3f, 2.9f })
        {
            B(n, new Vector3(0, y, 0), new Vector3(2.95f, 0.1f, 0.14f), iron);
            for (var x = -1.25f; x <= 1.26f; x += 0.625f) B(n, new Vector3(x, y, 0), new Vector3(0.11f, 0.13f, 0.17f), brass, Rot(0, 0, 45));
        }
        var blocker = root.AddComponent<BoxCollider>();
        blocker.center = Vector3.up * 1.75f;
        blocker.size = new Vector3(3f, 3.5f, 0.3f);
        root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        When(root, "", openWhen);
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

    static Figure.Look Spectre => new Figure.Look { coat = ghost, trousers = ghost, leather = ghost, skin = ghost, hair = ghost, metal = ghost, hat = true };

    // Стоящая фигура лицом в сторону yaw. Первый коллайдер — "Coat": по нему считается точка взаимодействия.
    static GameObject Person(string name, Vector3 at, Figure.Look look, float yaw, bool solid = true, bool dress = false)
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
        Figure.Torso(body, look);
        Figure.Head(body, look);
        if (dress) L(body, Vector3.zero, look.coat, 20, P(0.46f, 0.02f), P(0.43f, 0.08f), P(0.3f, 0.55f), P(0.25f, 0.9f), P(0.24f, 1.0f)).transform.localScale = new Vector3(1, 1, 0.82f);
        foreach (var s in new[] { -1, 1 })
        {
            if (!dress)
            {
                var hip = Node("Hip", at, 0, body);
                hip.localPosition = new Vector3(s * 0.12f, 0.8f, 0);
                Figure.Leg(hip, look);
            }
            var shoulder = Node("Shoulder", at, 0, body);
            shoulder.localPosition = new Vector3(s * 0.34f, 1.38f, 0);
            shoulder.localRotation = Rot(s * 3, 0, s * 6);
            Figure.Arm(shoulder, look);
        }
        if (solid)
        {
            var breath = body.gameObject.AddComponent<Sway>();
            breath.angle = 0.7f;
            breath.speed = 1.1f;
        }
        root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        return root;
    }

    static GameObject Constable(string name, Vector3 at)
    {
        var look = Dressed("2A3A66", "232C48", false);
        var root = Person(name, at, look, -100);
        var head = root.transform.Find("Body");
        L(head, Vector3.zero, look.coat, 20, P(0, 1.79f), P(0.17f, 1.79f), P(0.15f, 1.9f), P(0.1f, 1.99f), P(0.03f, 2.03f), P(0, 2.03f));
        L(head, Vector3.zero, brass, 8, P(0.022f, 2.02f), P(0.012f, 2.07f), P(0, 2.08f));
        B(head, new Vector3(0, 1.86f, 0.15f), new Vector3(0.07f, 0.08f, 0.02f), brass);
        B(head, new Vector3(-0.1f, 1.33f, 0.215f), new Vector3(0.07f, 0.09f, 0.015f), brass);
        return root;
    }

    static GameObject Echoes(string name, Vector3 at, string showWhen, string stamp)
    {
        var root = Group(name, at);
        var offsets = new[] { Vector3.zero, new Vector3(1.3f, 0, 0.6f) };
        for (var i = 0; i < offsets.Length; i++)
        {
            var figure = Person("Ghost " + i, at + offsets[i], Spectre, i == 0 ? 65 : -115, false);
            figure.transform.SetParent(root.transform, true);
            figure.transform.Find("Body").gameObject.AddComponent<Shimmer>();
        }
        var light = Point(root.transform, new Vector3(0.65f, 1.4f, 0.3f), "6FC4EA", 4.5f, 1.1f);
        light.gameObject.AddComponent<Shimmer>();
        Particles("Echo dust", at + new Vector3(0.65f, 1.1f, 0.3f), new Vector3(2.4f, 2f, 1.6f), 40, 4f, 0.02f, 0.05f, new Vector3(0, 0.12f, 0), spark).transform.SetParent(root.transform, true);
        Text(stamp, at + new Vector3(0.6f, 2.6f, 0), "8FD6F0").transform.SetParent(root.transform, true);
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
        var stand = Node("Stand", floor + Vector3.up * height / 2, 0, root.transform);
        Solid(stand, Vector3.zero, new Vector3(0.7f, height, 0.7f));
        var table = Node("Table", floor, 0, root.transform);
        L(table, Vector3.zero, darkwood, 18, P(0, 0), P(0.26f, 0), P(0.24f, 0.04f), P(0.07f, 0.1f), P(0.055f, 0.35f), P(0.085f, height * 0.55f), P(0.045f, height - 0.12f), P(0.12f, height - 0.06f));
        L(table, Vector3.zero, wood, 24, P(0, height - 0.06f), P(0.37f, height - 0.06f), P(0.4f, height - 0.035f), P(0.39f, height - 0.004f), P(0, height));
        L(table, Vector3.zero, velvet, 24, P(0.3f, height), P(0.29f, height + 0.006f), P(0, height + 0.006f));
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
        var floor = -item.GetComponent<BoxCollider>().size.y / 2;
        var watch = Node("Watch", item.position, 0, item);
        watch.localPosition = new Vector3(0, floor + 0.004f, 0);
        L(watch, Vector3.zero, brass, 24, P(0, 0), P(0.095f, 0), P(0.11f, 0.016f), P(0.108f, 0.03f), P(0.092f, 0.036f), P(0.088f, 0.028f));
        Quad(watch, new Vector3(0, 0.031f, 0), 0.176f, 0.176f, Overlay("ClockDial", "clockface", new Color(0.92f, 0.88f, 0.8f), true), Rot(-90, 180, 0));
        B(watch, new Vector3(0.004f, 0.035f, -0.028f), new Vector3(0.006f, 0.003f, 0.06f), soot, null, 0);
        B(watch, new Vector3(0.018f, 0.037f, 0.004f), new Vector3(0.045f, 0.003f, 0.006f), soot, null, 0);
        L(watch, new Vector3(0, 0.016f, 0.125f), brass, 10, P(0, -0.014f), P(0.016f, -0.01f), P(0.016f, 0.012f), P(0, 0.016f));
        // Открытая крышка и цепочка.
        L(watch, new Vector3(0, 0.1f, -0.15f), brass, 24, P(0, 0), P(0.104f, 0), P(0.092f, 0.016f), P(0, 0.02f)).transform.localRotation = Rot(-62, 0, 0);
        for (var i = 0; i < 14; i++)
        {
            var a = i * 0.34f;
            B(watch, new Vector3(Mathf.Sin(a) * 0.2f, 0.008f, 0.16f + (1 - Mathf.Cos(a)) * 0.06f - i * 0.019f), new Vector3(0.026f, 0.007f, 0.012f), brass, Rot(0, a * 70 + (i % 2) * 40, 0), 0.003f);
        }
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
        var stand = Node("Base", floor + Vector3.up * 0.15f, 0, root.transform);
        Solid(stand, Vector3.zero, new Vector3(0.9f, 0.3f, 0.9f));
        var n = Node("Frame", floor, 0, root.transform);
        L(n, Vector3.zero, stone, 12, P(0, 0), P(0.52f, 0), P(0.5f, 0.1f), P(0.38f, 0.14f), P(0.34f, 0.28f), P(0.22f, 0.32f), P(0, 0.32f));
        L(n, Vector3.zero, brass, 24, P(0.39f, 0.13f), P(0.4f, 0.17f), P(0.36f, 0.19f));
        for (var i = 0; i < 3; i++)
        {
            var a = i * Mathf.PI * 2 / 3;
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var tilt = Quaternion.AngleAxis(14, new Vector3(d.z, 0, -d.x));
            Rod(n, d * 0.3f + Vector3.up * 0.62f, 0.022f, 0.66f, brass, tilt);
            Rod(n, d * 0.29f + Vector3.up * 1.18f, 0.018f, 0.54f, brass, Quaternion.AngleAxis(-17, new Vector3(d.z, 0, -d.x)));
        }
        L(n, Vector3.zero, brass, 24, P(0.39f, 0.93f), P(0.41f, 0.955f), P(0.39f, 0.98f), P(0.37f, 0.955f), P(0.39f, 0.93f));
        L(n, Vector3.zero, brass, 16, P(0.2f, 1.42f), P(0.22f, 1.45f), P(0.05f, 1.52f), P(0, 1.57f));
        var crystal = Node("Crystal", floor + Vector3.up * 1.2f, 0, root.transform);
        Solid(crystal, Vector3.zero, Vector3.one * 0.4f);
        L(crystal, Vector3.zero, blue, 6, P(0, -0.24f), P(0.13f, 0), P(0, 0.24f));
        crystal.gameObject.AddComponent<Spinner>().speed = new Vector3(0, 60, 0);
        var ring = Node("Ring", floor + Vector3.up * 1.2f, 0, root.transform);
        for (var i = 0; i < 12; i++) B(ring, Rot(0, i * 30, 0) * new Vector3(0, 0, 0.27f), new Vector3(0.1f, 0.014f, 0.014f), brass, Rot(0, i * 30, 0), 0.002f);
        ring.localRotation = Rot(18, 0, 10);
        ring.gameObject.AddComponent<Spinner>().speed = new Vector3(0, -35, 0);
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

    static void CoatStand(Vector3 floor)
    {
        var n = Node("Coat stand", floor);
        L(n, Vector3.zero, darkwood, 10, P(0, 0), P(0.24f, 0), P(0.2f, 0.04f), P(0.032f, 0.09f), P(0.028f, 1.7f), P(0.05f, 1.74f), P(0, 1.8f));
        for (var i = 0; i < 4; i++) Rod(n, Rot(0, i * 90, 0) * new Vector3(0.09f, 1.66f, 0), 0.012f, 0.2f, brass, Rot(0, i * 90, 0) * Rot(0, 0, -62));
        var coat = Surface("HungCoat", "fabric", "3C342C", 0.5f, 0.15f);
        L(n, new Vector3(0.11f, 0, 0), coat, 12, P(0.2f, 0.62f), P(0.19f, 0.9f), P(0.15f, 1.38f), P(0.09f, 1.56f), P(0, 1.62f)).transform.localScale = new Vector3(0.65f, 1, 1);
        L(n, new Vector3(-0.13f, 1.69f, 0.02f), soot, 16, P(0.15f, 0), P(0.15f, 0.012f), P(0.082f, 0.016f), P(0.078f, 0.12f), P(0, 0.125f)).transform.localRotation = Rot(0, 0, 24);
    }

    static void Mirror(Vector3 centre, Vector3 inward, float w, float h, bool cracked)
    {
        var n = OnWall("Mirror", centre, inward);
        Quad(n, new Vector3(0, 0, 0.015f), w, h, Mat("MirrorGlass", "5A6E76", 0.96f, 1f));
        Frame(n, w, h, 0.07f, 0.05f, darkwood);
        if (cracked) Quad(n, new Vector3(0, 0, 0.022f), w, h, Overlay("MirrorCrack", "crack", new Color(0.85f, 0.9f, 0.95f, 0.9f), false));
    }

    static void Screen(Vector3 floor, float yaw)
    {
        var n = Node("Screen", floor, yaw);
        for (var i = -1; i <= 1; i++)
        {
            var leaf = Node("Leaf", n.TransformPoint(new Vector3(i * 0.56f, 0, Mathf.Abs(i) * 0.09f)), yaw - i * 18, n);
            foreach (var s in new[] { -1, 1 }) Rod(leaf, new Vector3(s * 0.27f, 0.85f, 0), 0.016f, 1.7f, iron);
            Rod(leaf, new Vector3(0, 1.66f, 0), 0.012f, 0.54f, iron, Rot(0, 0, 90));
            Shapes.Make(leaf, "Cloth", Shapes.Folds(0.52f, 1.38f, 3, 0.03f), linen, new Vector3(0, 1.64f, 0));
        }
        Decal(floor + new Vector3(0, 0.9f, 0) + n.forward * 0.06f, n.forward, 0.5f, 0.7f, "stain");
    }

    static void Banner(Vector3 top, Vector3 inward, float w, float h)
    {
        var n = OnWall("Banner", top, inward);
        Rod(n, new Vector3(0, 0.03f, 0.08f), 0.03f, w + 0.3f, brass, Rot(0, 0, 90));
        var cloth = Shapes.Make(n, "Cloth", Shapes.Folds(w, h, 3, 0.05f), velvet, new Vector3(0, 0, 0.09f));
        var sway = cloth.AddComponent<Sway>();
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

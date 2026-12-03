using UnityEngine;
using Random = System.Random;

// Временная мебель и декор. Координаты внутри предмета: пол в нуле, лицевая сторона смотрит в +Z.
public static partial class SceneBuilder
{
    static Random dice = new Random(13);
    static float Roll(float from, float to) => from + (float)dice.NextDouble() * (to - from);
    // Случайный размер из короткого ряда: одинаковые сетки переиспользуются и сцена не разрастается.
    static float Step(float from, float to, int sizes) => from + dice.Next(sizes) * (to - from) / (sizes - 1);

    static Vector2 P(float radius, float y) => new Vector2(radius, y);
    static Quaternion Rot(float x, float y, float z) => Quaternion.Euler(x, y, z);

    static Transform Node(string name, Vector3 at, float yaw = 0, Transform parent = null)
    {
        var go = new GameObject(name);
        go.transform.SetPositionAndRotation(at, Rot(0, yaw, 0));
        if (parent) go.transform.SetParent(parent, true);
        return go.transform;
    }

    // Деталь: ящик с фаской.
    static GameObject B(Transform parent, Vector3 at, Vector3 size, Material mat, Quaternion? rot = null, float bevel = 0.012f, string name = "Part") =>
        Shapes.Make(parent, name, Shapes.Box(size, bevel), mat, at, rot);

    // Деталь: тело вращения.
    static GameObject L(Transform parent, Vector3 at, Material mat, int sides, params Vector2[] profile) =>
        Shapes.Make(parent, "Part", Shapes.Lathe(sides, profile), mat, at);

    static GameObject Rod(Transform parent, Vector3 at, float radius, float length, Material mat, Quaternion? rot = null)
    {
        var go = Shapes.Make(parent, "Rod", Shapes.Lathe(8, P(0, -length / 2), P(radius, -length / 2), P(radius, length / 2), P(0, length / 2)), mat, at, rot);
        return go;
    }

    // Плоскость лицом в +Z с картинкой целиком.
    static GameObject Quad(Transform parent, Vector3 at, float w, float h, Material mat, Quaternion? rot = null, string name = "Picture", Vector2? tiling = null)
    {
        var t = tiling ?? Vector2.one;
        var mesh = new Mesh { name = name };
        mesh.vertices = new[] { new Vector3(-w / 2, -h / 2), new Vector3(w / 2, -h / 2), new Vector3(w / 2, h / 2), new Vector3(-w / 2, h / 2) };
        mesh.uv = new[] { new Vector2(t.x, 0), new Vector2(0, 0), new Vector2(0, t.y), new Vector2(t.x, t.y) };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        return Shapes.Make(parent, name, mesh, mat, at, rot);
    }

    static void Solid(Transform node, Vector3 centre, Vector3 size)
    {
        var box = node.gameObject.AddComponent<BoxCollider>();
        box.center = centre;
        box.size = size;
    }

    // ---------- свет и пламя ----------

    static Light Point(Transform parent, Vector3 at, string hex, float range, float intensity)
    {
        var go = Node("Light", Vector3.zero, 0, parent).gameObject;
        go.transform.localPosition = at;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = Hex(hex);
        light.range = range;
        light.intensity = intensity;
        return light;
    }

    static Light Spot(Transform parent, Vector3 at, Vector3 direction, string hex, float range, float intensity, float angle, bool shadows)
    {
        var light = Point(parent, at, hex, range, intensity);
        light.type = LightType.Spot;
        light.spotAngle = angle;
        light.innerSpotAngle = angle * 0.45f;
        light.transform.rotation = Quaternion.LookRotation(direction, Mathf.Abs(direction.y) > 0.95f ? Vector3.forward : Vector3.up);
        if (shadows)
        {
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.85f;
        }
        return light;
    }

    static void Tongue(Transform parent, Vector3 at, float size)
    {
        var tongue = L(parent, at, flame, 8, P(0, -0.5f * size), P(0.32f * size, -0.15f * size), P(0, 0.75f * size));
        tongue.AddComponent<Flicker>().amount = 0.45f;
    }

    static void Candle(Vector3 at, float height = 0.22f, bool lit = false, Transform parent = null)
    {
        var node = Node("Candle", at, 0, parent);
        L(node, Vector3.zero, brass, 12, P(0, 0), P(0.065f, 0), P(0.07f, 0.012f), P(0.025f, 0.03f));
        L(node, Vector3.zero, wax, 10, P(0.024f, 0.02f), P(0.022f, height), P(0.012f, height + 0.008f), P(0, height));
        Tongue(node, new Vector3(0, height + 0.045f, 0), 0.055f);
        if (lit) Point(node, new Vector3(0, height + 0.12f, 0), "FFAE5C", 4.5f, 1.1f).gameObject.AddComponent<Flicker>();
    }

    static void OilLamp(Vector3 at, bool lit = true, Transform parent = null)
    {
        var node = Node("OilLamp", at, 0, parent);
        L(node, Vector3.zero, brass, 14, P(0, 0), P(0.09f, 0), P(0.1f, 0.02f), P(0.04f, 0.05f), P(0.085f, 0.11f), P(0.03f, 0.16f), P(0.045f, 0.18f));
        L(node, Vector3.zero, glass, 14, P(0.045f, 0.18f), P(0.075f, 0.25f), P(0.04f, 0.37f), P(0.045f, 0.4f));
        Tongue(node, new Vector3(0, 0.245f, 0), 0.075f);
        if (!lit) return;
        Point(node, new Vector3(0, 0.3f, 0), "FFB366", 6, 1.5f).gameObject.AddComponent<Flicker>().amount = 0.12f;
        node.gameObject.AddComponent<Emitter>().kind = "fire";
        node.GetComponent<Emitter>().volume = 0.25f;
        node.GetComponent<Emitter>().range = 5f;
    }

    static Material GlassOf(string hex) => Mat("Lantern_" + hex, hex, 0.5f, 0f, 2.4f);

    // Стеклянный фонарь в латунной оправе: видимая причина каждого крупного источника света.
    static void Lantern(Transform node, Vector3 at, string hex, float scale = 1f)
    {
        var body = Node("Lantern", Vector3.zero, 0, node);
        body.localPosition = at;
        body.localScale = Vector3.one * scale;
        L(body, Vector3.zero, GlassOf(hex), 8, P(0.07f, -0.13f), P(0.11f, 0.09f));
        L(body, Vector3.zero, brass, 8, P(0, -0.19f), P(0.035f, -0.17f), P(0.085f, -0.13f), P(0.07f, -0.12f));
        L(body, Vector3.zero, brass, 8, P(0.135f, 0.09f), P(0.14f, 0.11f), P(0.05f, 0.19f), P(0.02f, 0.24f), P(0, 0.24f));
        for (var i = 0; i < 4; i++)
        {
            var a = i * Mathf.PI / 2 + Mathf.PI / 4;
            B(body, new Vector3(Mathf.Cos(a) * 0.093f, -0.02f, Mathf.Sin(a) * 0.093f), new Vector3(0.012f, 0.23f, 0.012f), brass,
                Quaternion.AngleAxis(10, new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a))));
        }
    }

    // Источник света с оправой: уличный столб, настенное бра или лампа на цепи.
    static void Lamp(Vector3 at, string hex, float range, float intensity, bool post = false, bool shadows = false)
    {
        var root = Node("Lamp", at);
        var warm = Hex(hex).r > Hex(hex).b;
        var side = Mathf.Sign(at.x);
        var light = Point(root, Vector3.zero, hex, range, shadows ? intensity * 0.55f : intensity);
        if (post)
        {
            var foot = new Vector3(0, -at.y, 0);
            L(root, foot, iron, 12, P(0, 0), P(0.22f, 0), P(0.2f, 0.1f), P(0.11f, 0.22f), P(0.075f, 0.5f), P(0.05f, at.y - 0.28f), P(0.09f, at.y - 0.22f), P(0, at.y - 0.2f));
            Rod(root, new Vector3(0, -0.55f, 0), 0.018f, 0.55f, iron, Rot(0, 0, 90));
            Lantern(root, Vector3.zero, hex, 1.45f);
            Solid(root, new Vector3(0, -at.y / 2 - 0.2f, 0), new Vector3(0.24f, at.y - 0.4f, 0.24f));
        }
        else if (Mathf.Abs(at.x) > hallHalf - 1.6f)
        {
            var wall = side * (hallHalf - Mathf.Abs(at.x));
            B(root, new Vector3(wall - side * 0.03f, -0.05f, 0), new Vector3(0.06f, 0.42f, 0.18f), brass);
            Rod(root, new Vector3(wall / 2, -0.2f, 0), 0.022f, Mathf.Abs(wall), brass, Rot(0, 0, 90));
            Lantern(root, Vector3.zero, hex);
        }
        else
        {
            var chain = Mathf.Max(0.15f, hallHeight - at.y - 0.2f);
            var swing = Node("Swing", at + Vector3.up * (0.2f + chain), 0, root);
            Rod(swing, new Vector3(0, -chain / 2, 0), 0.012f, chain, iron);
            Lantern(swing, new Vector3(0, -chain - 0.2f, 0), hex, 1.15f);
            if (hallRoofed) L(swing, Vector3.zero, brass, 12, P(0.13f, -0.04f), P(0.1f, 0.01f));
            var sway = swing.gameObject.AddComponent<Sway>();
            sway.angle = 0.9f;
            sway.speed = 0.8f;
            Motes(at + Vector3.down * 0.9f, new Vector3(2.2f, 1.8f, 2.2f), 14);
        }
        if (shadows) Spot(root, new Vector3(0, -0.25f, 0), Vector3.down, hex, range * 1.1f, intensity * 1.7f, 138, true);
        if (warm) light.gameObject.AddComponent<Flicker>().amount = 0.07f;
    }

    // ---------- частицы ----------

    static ParticleSystem Particles(string name, Vector3 at, Vector3 area, int count, float life, float sizeFrom, float sizeTo, Vector3 drift, Material mat)
    {
        var go = Node(name, at).gameObject;
        var system = go.AddComponent<ParticleSystem>();
        var main = system.main;
        main.startSpeed = 0;
        main.startLifetime = life;
        main.startSize = new ParticleSystem.MinMaxCurve(sizeFrom, sizeTo);
        main.maxParticles = count;
        main.prewarm = true;
        main.loop = true;
        var emission = system.emission;
        emission.rateOverTime = count / life;
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = area;
        var velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = new ParticleSystem.MinMaxCurve(drift.x - 0.03f, drift.x + 0.03f);
        velocity.y = new ParticleSystem.MinMaxCurve(drift.y - 0.02f, drift.y + 0.02f);
        velocity.z = new ParticleSystem.MinMaxCurve(drift.z - 0.03f, drift.z + 0.03f);
        var colour = system.colorOverLifetime;
        colour.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.25f), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) });
        colour.color = fade;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return system;
    }

    static void Motes(Vector3 at, Vector3 area, int count) =>
        Particles("Motes", at, area, count, 8f, 0.012f, 0.03f, new Vector3(0.02f, -0.025f, 0), mote);

    static void Fog(Vector3 at, Vector3 area, int count) =>
        Particles("Fog", at, area, count, 18f, 3.5f, 6.5f, new Vector3(0.12f, 0, 0.03f), mist);

    // ---------- мебель ----------

    static Material[] BookColors => new[] { books1, books2, books3, books4, leather };

    static void BookRow(Transform parent, float from, float to, float y, float z, float depth)
    {
        var colors = BookColors;
        for (var x = from; x < to;)
        {
            var w = Step(0.04f, 0.076f, 3);
            var h = Step(0.21f, 0.31f, 5);
            if (dice.NextDouble() < 0.1) { x += Roll(0.06f, 0.16f); continue; }
            var lean = dice.NextDouble() < 0.08 ? Roll(8, 16) : 0;
            B(parent, new Vector3(x + w / 2, y + h / 2, z + Roll(-0.02f, 0.02f)), new Vector3(w * 0.92f, h, depth * Step(0.78f, 0.92f, 2)),
                colors[dice.Next(colors.Length)], Rot(0, 0, -lean), 0);
            x += w + (lean > 0 ? 0.05f : 0.002f);
        }
    }

    static void Bookshelf(Vector3 floor, float yaw, float width = 1.6f, float height = 2.4f, bool solid = true)
    {
        var n = Node("Bookshelf", floor, yaw);
        B(n, new Vector3(0, height / 2, -0.26f), new Vector3(width, height, 0.05f), darkwood);
        foreach (var s in new[] { -1, 1 }) B(n, new Vector3(s * (width / 2 - 0.035f), height / 2, 0), new Vector3(0.07f, height, 0.56f), darkwood);
        B(n, new Vector3(0, height + 0.05f, 0.02f), new Vector3(width + 0.12f, 0.1f, 0.66f), wood);
        B(n, new Vector3(0, 0.06f, 0.01f), new Vector3(width + 0.04f, 0.12f, 0.6f), darkwood);
        for (var y = 0.12f; y < height - 0.35f; y += 0.47f)
        {
            B(n, new Vector3(0, y + 0.015f, 0), new Vector3(width - 0.1f, 0.035f, 0.52f), wood);
            BookRow(n, -width / 2 + 0.09f, width / 2 - 0.12f, y + 0.035f, 0.02f, 0.34f);
        }
        if (solid) Solid(n, new Vector3(0, height / 2, 0), new Vector3(width, height, 0.6f));
    }

    static void BookStack(Vector3 at, int count)
    {
        var n = Node("Books", at, Roll(0, 360));
        var y = 0f;
        for (var i = 0; i < count; i++)
        {
            var h = Step(0.035f, 0.065f, 3);
            B(n, new Vector3(Roll(-0.02f, 0.02f), y + h / 2, Roll(-0.02f, 0.02f)), new Vector3(Step(0.21f, 0.29f, 3), h * 0.94f, Step(0.15f, 0.2f, 2)), BookColors[dice.Next(5)], Rot(0, Roll(-22, 22), 0), 0.006f);
            y += h;
        }
    }

    static void Loose(Vector3 floor, float radius, int count)
    {
        var n = Node("Loose papers", floor);
        var sheets = new[] { paper, Picture("Document", "letter", "C9BC9C") };
        for (var i = 0; i < count; i++)
            Quad(n, new Vector3(Roll(-radius, radius), 0.028f + i * 0.0012f, Roll(-radius, radius)), 0.21f, 0.29f, sheets[i % 2], Rot(-90, Roll(0, 360), 0));
    }

    static void Bottle(Vector3 at, Transform parent = null)
    {
        var colour = new[] { "35503C", "4A2E22", "2E3C52" }[dice.Next(3)];
        var m = Mat("Bottle_" + colour, colour, 0.88f, 0.2f);
        var n = Node("Bottle", at, 0, parent);
        var s = Step(0.8f, 1.15f, 3);
        L(n, Vector3.zero, m, 10, P(0, 0), P(0.045f * s, 0), P(0.047f * s, 0.15f * s), P(0.016f * s, 0.2f * s), P(0.016f * s, 0.26f * s), P(0, 0.265f * s));
    }

    static void Cup(Vector3 at)
    {
        var n = Node("Cup", at, Roll(0, 360));
        var china = Mat("China", "C9C2B4", 0.75f);
        L(n, Vector3.zero, china, 14, P(0, 0), P(0.075f, 0.004f), P(0.08f, 0.012f), P(0.03f, 0.013f));
        L(n, Vector3.zero, china, 14, P(0.028f, 0.013f), P(0.042f, 0.075f), P(0.036f, 0.075f), P(0, 0.06f));
        B(n, new Vector3(0.055f, 0.045f, 0), new Vector3(0.025f, 0.035f, 0.008f), china);
    }

    static void Inkwell(Vector3 at, Transform parent)
    {
        var n = Node("Inkwell", at, Roll(0, 360), parent);
        L(n, Vector3.zero, soot, 8, P(0, 0), P(0.045f, 0), P(0.035f, 0.055f), P(0.018f, 0.075f), P(0, 0.07f));
        Rod(n, new Vector3(0.07f, 0.16f, 0), 0.004f, 0.24f, soot, Rot(0, 0, -32));
        B(n, new Vector3(0.125f, 0.25f, 0), new Vector3(0.012f, 0.12f, 0.05f), linen, Rot(0, 0, -32), 0.003f);
    }

    static void Desk(Vector3 floor, float yaw)
    {
        var n = Node("Desk", floor, yaw);
        B(n, new Vector3(0, 0.8f, 0), new Vector3(1.7f, 0.07f, 0.85f), darkwood, null, 0.022f);
        B(n, new Vector3(0, 0.838f, 0.02f), new Vector3(1.35f, 0.006f, 0.6f), Surface("DeskLeather", "leather", "4A6252", 0.6f, 0.7f));
        foreach (var x in new[] { -0.76f, 0.76f })
        foreach (var z in new[] { -0.34f, 0.34f })
            L(n, new Vector3(x, 0, z), wood, 10, P(0.03f, 0), P(0.045f, 0.08f), P(0.028f, 0.2f), P(0.05f, 0.62f), P(0.055f, 0.77f));
        foreach (var x in new[] { -0.52f, 0.52f })
        {
            B(n, new Vector3(x, 0.68f, 0), new Vector3(0.5f, 0.17f, 0.76f), wood);
            B(n, new Vector3(x, 0.68f, 0.39f), new Vector3(0.43f, 0.12f, 0.02f), darkwood);
            B(n, new Vector3(x, 0.68f, 0.41f), new Vector3(0.1f, 0.022f, 0.022f), brass);
        }
        // Раскрытая книга, бумаги, чернильница и лампа.
        foreach (var s in new[] { -1, 1 })
        {
            B(n, new Vector3(-0.12f + s * 0.11f, 0.855f, 0.08f), new Vector3(0.22f, 0.028f, 0.3f), leather, Rot(0, 8, s * 4));
            Quad(n, new Vector3(-0.12f + s * 0.108f, 0.875f, 0.08f), 0.2f, 0.28f, paper, Rot(-90, 8, 0));
        }
        Quad(n, new Vector3(0.38f, 0.847f, 0.14f), 0.22f, 0.3f, paper, Rot(-90, -19, 0));
        Quad(n, new Vector3(0.46f, 0.849f, 0.03f), 0.22f, 0.3f, paper, Rot(-90, 12, 0));
        Inkwell(new Vector3(0.24f, 0.84f, -0.18f), n);
        OilLamp(n.TransformPoint(new Vector3(-0.6f, 0.838f, -0.2f)), true, n);
        BookStack(n.TransformPoint(new Vector3(0.66f, 0.838f, -0.2f)), 3);
        Cup(n.TransformPoint(new Vector3(-0.5f, 0.84f, 0.22f)));
        Solid(n, new Vector3(0, 0.42f, 0), new Vector3(1.7f, 0.84f, 0.85f));
    }

    static void Chair(Vector3 floor, float yaw, bool fallen = false)
    {
        var n = Node("Chair", floor, yaw);
        var c = Node("Frame", floor, yaw, n);
        if (fallen)
        {
            c.localPosition = new Vector3(0, 0.26f, 0);
            c.localRotation = Rot(-90, 0, 12);
        }
        B(c, new Vector3(0, 0.47f, 0), new Vector3(0.48f, 0.06f, 0.46f), darkwood, null, 0.018f);
        B(c, new Vector3(0, 0.515f, 0.01f), new Vector3(0.4f, 0.045f, 0.38f), velvet, null, 0.02f);
        foreach (var x in new[] { -0.2f, 0.2f })
        {
            L(c, new Vector3(x, 0, 0.19f), wood, 8, P(0.018f, 0), P(0.03f, 0.45f));
            L(c, new Vector3(x, 0, -0.2f), wood, 8, P(0.022f, 0), P(0.028f, 1.05f), P(0.038f, 1.08f), P(0, 1.1f));
        }
        B(c, new Vector3(0, 0.96f, -0.2f), new Vector3(0.42f, 0.13f, 0.035f), darkwood, null, 0.015f);
        B(c, new Vector3(0, 0.72f, -0.2f), new Vector3(0.12f, 0.36f, 0.02f), wood);
    }

    static void Cabinet(Vector3 floor, float yaw)
    {
        var n = Node("Cabinet", floor, yaw);
        B(n, new Vector3(0, 0.5f, 0), new Vector3(1.1f, 0.9f, 0.5f), darkwood, null, 0.02f);
        B(n, new Vector3(0, 0.975f, 0.01f), new Vector3(1.2f, 0.05f, 0.57f), wood, null, 0.018f);
        for (var row = 0; row < 3; row++)
        foreach (var x in new[] { -0.26f, 0.26f })
        {
            B(n, new Vector3(x, 0.24f + row * 0.27f, 0.257f), new Vector3(0.47f, 0.22f, 0.02f), wood);
            B(n, new Vector3(x, 0.24f + row * 0.27f, 0.275f), new Vector3(0.09f, 0.025f, 0.025f), brass);
        }
        Bottle(n.TransformPoint(new Vector3(-0.35f, 1f, 0.02f)));
        Bottle(n.TransformPoint(new Vector3(-0.22f, 1f, -0.08f)));
        Candle(n.TransformPoint(new Vector3(0.3f, 1f, 0.02f)), 0.2f, true);
        BookStack(n.TransformPoint(new Vector3(0.02f, 1f, 0)), 2);
        Solid(n, new Vector3(0, 0.5f, 0), new Vector3(1.15f, 1f, 0.55f));
    }

    static void Crate(Vector3 floor, float size, float yaw, bool solid = true)
    {
        var n = Node("Crate", floor, yaw);
        B(n, new Vector3(0, size / 2, 0), Vector3.one * size * 0.92f, boards);
        foreach (var a in new[] { -1, 1 })
        foreach (var b in new[] { -1, 1 })
        {
            B(n, new Vector3(a * size * 0.45f, size / 2, b * size * 0.45f), new Vector3(size * 0.11f, size, size * 0.11f), wood);
            B(n, new Vector3(0, size / 2 + a * size * 0.45f, b * size * 0.45f), new Vector3(size, size * 0.11f, size * 0.11f), wood);
            B(n, new Vector3(a * size * 0.45f, size / 2 + b * size * 0.45f, 0), new Vector3(size * 0.11f, size * 0.11f, size), wood);
        }
        B(n, new Vector3(0, size / 2, size * 0.47f), new Vector3(size * 1.15f, size * 0.09f, size * 0.03f), wood, Rot(0, 0, 45));
        if (solid) Solid(n, new Vector3(0, size / 2, 0), Vector3.one * size);
    }

    static void Barrel(Vector3 floor, bool solid = true)
    {
        var n = Node("Barrel", floor, Roll(0, 360));
        L(n, Vector3.zero, wood, 16, P(0, 0), P(0.27f, 0), P(0.34f, 0.28f), P(0.35f, 0.48f), P(0.34f, 0.68f), P(0.27f, 0.96f), P(0.24f, 0.93f), P(0, 0.93f));
        foreach (var y in new[] { 0.08f, 0.29f, 0.67f, 0.86f })
        {
            var r = y < 0.15f || y > 0.8f ? 0.292f : 0.346f;
            L(n, Vector3.zero, iron, 16, P(r, y), P(r + 0.006f, y + 0.025f), P(r - 0.004f, y + 0.05f));
        }
        if (solid) Solid(n, new Vector3(0, 0.48f, 0), new Vector3(0.65f, 0.96f, 0.65f));
    }

    static void Suitcase(Vector3 at, float yaw)
    {
        var n = Node("Suitcase", at, yaw);
        B(n, new Vector3(0, 0.15f, 0), new Vector3(0.7f, 0.3f, 0.44f), leather, null, 0.05f);
        foreach (var x in new[] { -0.2f, 0.2f }) B(n, new Vector3(x, 0.15f, 0), new Vector3(0.06f, 0.312f, 0.452f), soot);
        B(n, new Vector3(0, 0.33f, 0), new Vector3(0.18f, 0.035f, 0.035f), soot);
        foreach (var x in new[] { -0.07f, 0.07f }) B(n, new Vector3(x, 0.3f, 0), new Vector3(0.025f, 0.05f, 0.025f), soot);
        foreach (var x in new[] { -0.2f, 0.2f }) B(n, new Vector3(x, 0.22f, 0.228f), new Vector3(0.05f, 0.05f, 0.015f), brass);
    }

    static void Rug(Vector3 centre, float width, float length)
    {
        var n = Node("Rug", centre);
        Quad(n, new Vector3(0, 0.017f, 0), width, length, Picture("Rug", "rug", "C8BEB4", 0.02f), Rot(-90, 0, 0));
    }

    // ---------- стены: картины, часы, окна, пятна ----------

    static Transform OnWall(string name, Vector3 centre, Vector3 inward) => Node(name, centre, Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg);

    static void Frame(Transform n, float w, float h, float thick, float depth, Material mat)
    {
        foreach (var s in new[] { -1, 1 })
        {
            B(n, new Vector3(s * (w / 2 + thick / 2), 0, depth / 2), new Vector3(thick, h + thick * 2, depth), mat);
            B(n, new Vector3(0, s * (h / 2 + thick / 2), depth / 2), new Vector3(w, thick, depth), mat);
        }
    }

    static void Painting(Vector3 centre, Vector3 inward, float w, float h, string picture, float tilt = 0)
    {
        var n = OnWall("Painting", centre, inward);
        var inner = Node("Canvas", centre, 0, n);
        inner.localRotation = Rot(0, 0, tilt);
        Quad(inner, new Vector3(0, 0, 0.022f), w, h, Picture("Art_" + picture, picture, "D8D0C4", 0.25f));
        Frame(inner, w, h, 0.065f, 0.05f, brass);
    }

    static void Decal(Vector3 centre, Vector3 inward, float w, float h, string texture)
    {
        var n = OnWall("Decal", centre, inward);
        Quad(n, new Vector3(0, 0, 0.008f), w, h, Overlay("Decal_" + texture, texture, Color.white, true), Rot(0, 0, texture == "crack" ? 0 : Roll(-30, 30)));
    }

    static void WallClock(Vector3 centre, Vector3 inward, float radius, bool stopped = false, bool sound = false)
    {
        var n = OnWall("WallClock", centre, inward);
        B(n, new Vector3(0, -radius * 0.75f, 0.06f), new Vector3(radius * 1.5f, radius * 3.5f, 0.12f), darkwood, null, 0.03f);
        L(n, new Vector3(0, 0, 0.12f), brass, 24, P(radius * 1.12f, 0), P(radius * 1.12f, 0.03f), P(radius * 0.98f, 0.045f), P(radius * 0.96f, 0.01f)).transform.localRotation = Rot(90, 0, 0);
        Quad(n, new Vector3(0, 0, 0.134f), radius * 2, radius * 2, Overlay("ClockDial", "clockface", new Color(0.92f, 0.88f, 0.8f), true));
        for (var i = 0; i < 2; i++)
        {
            var hand = Node("Hand", centre, 0, n);
            hand.localPosition = new Vector3(0, 0, 0.15f + i * 0.006f);
            var length = radius * (i == 0 ? 0.78f : 0.52f);
            var angle = Roll(0, 360);
            hand.localRotation = Rot(0, 0, angle);
            B(hand, new Vector3(0, length / 2 - 0.02f, 0), new Vector3(radius * 0.06f * (i + 1), length, 0.006f), soot, null, 0);
            hand.gameObject.AddComponent<ClockHands>().period = stopped ? 0 : i == 0 ? 60 : 720;
        }
        var swing = Node("Pendulum", centre, 0, n);
        swing.localPosition = new Vector3(0, -radius * 1.15f, 0.14f);
        Rod(swing, new Vector3(0, -radius * 0.55f, 0), 0.008f, radius * 1.1f, brass);
        L(swing, new Vector3(0, -radius * 1.2f, 0), brass, 16, P(0, -0.01f), P(radius * 0.25f, -0.008f), P(radius * 0.25f, 0.008f), P(0, 0.01f)).transform.localRotation = Rot(90, 0, 0);
        if (!stopped)
        {
            var sway = swing.gameObject.AddComponent<Sway>();
            sway.angle = 11;
            sway.speed = 3.14f;
        }
        if (!sound) return;
        var emitter = n.gameObject.AddComponent<Emitter>();
        emitter.volume = 0.55f;
        emitter.range = 9;
    }

    // Окно: вид на ночной город, рама с переплётом, стекло с дождём, подоконник, шторы и холодный свет внутрь.
    static void Window(Vector3 centre, Vector3 inward, float w, float h, bool curtains = true, bool light = true, bool warm = false, bool rain = true)
    {
        var n = OnWall("Window", centre, inward);
        var view = warm ? Picture("WindowWarm", "window_view", "8A6038", 0f, 1.4f) : Picture("WindowNight", "window_view", "9CB4D0", 0f, 1.15f);
        Quad(n, new Vector3(0, 0, 0.012f), w, h, view);
        if (rain)
        {
            var wet = Quad(n, new Vector3(0, 0, 0.03f), w, h, Overlay("WindowRain", "rain", new Color(0.8f, 0.9f, 1f, 0.65f), false), null, "Rain glass", new Vector2(w / 1.1f, h / 1.8f));
            wet.AddComponent<Scroll>().speed = new Vector2(0, 0.28f);
        }
        Decal(centre + n.forward * 0.035f, inward, w * 0.9f, h * 0.5f, "damp");
        Frame(n, w, h, 0.09f, 0.11f, darkwood);
        B(n, new Vector3(0, 0, 0.06f), new Vector3(0.04f, h, 0.04f), darkwood);
        foreach (var y in new[] { -h / 6, h / 6 }) B(n, new Vector3(0, y, 0.058f), new Vector3(w, 0.032f, 0.036f), darkwood);
        B(n, new Vector3(0, -h / 2 - 0.11f, 0.11f), new Vector3(w + 0.34f, 0.07f, 0.22f), wood, null, 0.02f);
        B(n, new Vector3(0, h / 2 + 0.14f, 0.07f), new Vector3(w + 0.3f, 0.09f, 0.14f), wood, null, 0.025f);
        if (curtains)
        {
            Rod(n, new Vector3(0, h / 2 + 0.24f, 0.17f), 0.02f, w + 0.85f, brass, Rot(0, 0, 90));
            foreach (var s in new[] { -1, 1 })
            {
                var drape = Shapes.Make(n, "Curtain", Shapes.Folds(w * 0.36f, h + 0.55f, 4), velvet, new Vector3(s * (w / 2 + 0.08f), h / 2 + 0.22f, 0.17f));
                var sway = drape.AddComponent<Sway>();
                sway.axis = Vector3.right;
                sway.angle = 0.8f;
                sway.speed = 0.9f;
                B(n, new Vector3(s * (w / 2 + 0.1f), -h * 0.18f, 0.2f), new Vector3(w * 0.3f, 0.05f, 0.09f), brass);
            }
        }
        if (!light) return;
        Spot(n, new Vector3(0, h * 0.25f, 0.3f), (n.forward + Vector3.down * 0.55f).normalized, warm ? "FFB870" : "96B4E8", 9, 3.2f, 96, false);
        if (!rain) return;
        var emitter = n.gameObject.AddComponent<Emitter>();
        emitter.kind = "rain";
        emitter.volume = 0.4f;
        emitter.range = 7;
        Motes(centre + n.forward * 0.9f + Vector3.down * 0.4f, new Vector3(1.4f, 1.4f, 1.4f), 18);
    }

    // ---------- прочее ----------

    static GameObject Gear(Vector3 at, float size, float speed, bool facingZ = false)
    {
        var root = Node("Gear", at, facingZ ? 0 : 90);
        var wheel = Node("Wheel", at, facingZ ? 0 : 90, root);
        var r = size / 2;
        L(wheel, Vector3.zero, brass, 28, P(r * 0.72f, -0.07f), P(r * 0.9f, -0.07f), P(r * 0.9f, 0.07f), P(r * 0.72f, 0.07f), P(r * 0.72f, -0.07f)).transform.localRotation = Rot(90, 0, 0);
        var teeth = Mathf.Max(10, Mathf.RoundToInt(size * 8));
        for (var i = 0; i < teeth; i++)
        {
            var a = i * 360f / teeth;
            B(wheel, Rot(0, 0, a) * new Vector3(0, r * 0.95f, 0), new Vector3(r * 3f / teeth, r * 0.18f, 0.13f), brass, Rot(0, 0, a));
        }
        for (var i = 0; i < 3; i++) B(wheel, Vector3.zero, new Vector3(r * 1.55f, r * 0.12f, 0.08f), iron, Rot(0, 0, i * 60));
        L(wheel, Vector3.zero, iron, 14, P(0, -0.11f), P(r * 0.17f, -0.11f), P(r * 0.17f, 0.11f), P(0, 0.11f)).transform.localRotation = Rot(90, 0, 0);
        wheel.gameObject.AddComponent<Spinner>().speed = new Vector3(0, 0, speed);
        return root.gameObject;
    }

    // Обломки, шестерни и свет, висящие вопреки тяжести.
    static GameObject Anomaly(Vector3 at, float radius, string hex = "8966B5", bool pages = false)
    {
        var root = Node("Anomaly", at);
        var light = root.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = Hex(hex);
        light.range = radius * 3.5f;
        light.intensity = 1.3f;
        var shard = Mat("Shard_" + hex, hex, 0.8f, 0.3f, 1.4f);
        for (var i = 0; i < 9; i++)
        {
            var a = i * Mathf.PI * 2 / 9;
            var node = Node("Piece", at, 0, root);
            node.localPosition = new Vector3(Mathf.Cos(a) * radius * Roll(0.5f, 1f), Roll(-0.5f, 0.5f), Mathf.Sin(a) * radius * Roll(0.5f, 1f));
            node.localRotation = Rot(Roll(0, 360), Roll(0, 360), Roll(0, 360));
            if (pages && i % 2 == 0) Quad(node, Vector3.zero, 0.2f, 0.27f, paper);
            else if (i % 3 == 0)
                for (var k = 0; k < 4; k++) B(node, Vector3.zero, new Vector3(0.2f, 0.035f, 0.025f), brass, Rot(0, 0, k * 45));
            else L(node, Vector3.zero, shard, 4, P(0, -0.07f), P(0.028f, 0), P(0, 0.07f));
        }
        root.gameObject.AddComponent<Anomaly>();
        return root.gameObject;
    }

    static void Bed(Vector3 floor, float yaw)
    {
        var n = Node("Bed", floor, yaw);
        foreach (var x in new[] { -0.88f, 0.88f })
        {
            var top = x < 0 ? 1.15f : 0.85f;
            foreach (var z in new[] { -0.42f, 0.42f }) L(n, new Vector3(x, 0, z), iron, 8, P(0.028f, 0), P(0.028f, top), P(0.045f, top + 0.04f), P(0, top + 0.07f));
            Rod(n, new Vector3(x, top - 0.05f, 0), 0.018f, 0.84f, iron, Rot(90, 0, 0));
            for (var i = -2; i <= 2; i++) Rod(n, new Vector3(x, (top + 0.35f) / 2, i * 0.14f), 0.01f, top - 0.4f, iron);
        }
        foreach (var z in new[] { -0.42f, 0.42f }) B(n, new Vector3(0, 0.36f, z), new Vector3(1.76f, 0.06f, 0.04f), iron);
        B(n, new Vector3(0, 0.48f, 0), new Vector3(1.72f, 0.2f, 0.8f), linen, null, 0.07f);
        B(n, new Vector3(-0.62f, 0.63f, 0), new Vector3(0.34f, 0.12f, 0.58f), linen, Rot(0, Roll(-8, 8), 0), 0.055f);
        B(n, new Vector3(0.28f, 0.595f, 0.02f), new Vector3(1.05f, 0.05f, 0.88f), Surface("Blanket", "fabric", "5E6C60", 0.7f, 0.15f), Rot(0, Roll(-4, 4), 0), 0.02f);
        Decal(floor + new Vector3(0, 0.5f, 0) + n.forward * 0.405f, n.forward, 0.5f, 0.2f, "stain");
        Solid(n, new Vector3(0, 0.35f, 0), new Vector3(1.8f, 0.5f, 0.9f));
    }

    static void Workbench(Vector3 floor, float yaw)
    {
        var n = Node("Workbench", floor, yaw);
        B(n, new Vector3(0, 0.88f, 0), new Vector3(1.9f, 0.1f, 0.7f), boards, null, 0.025f);
        foreach (var x in new[] { -0.84f, 0.84f })
        foreach (var z in new[] { -0.27f, 0.27f }) B(n, new Vector3(x, 0.42f, z), new Vector3(0.1f, 0.84f, 0.1f), darkwood);
        B(n, new Vector3(0, 0.25f, 0), new Vector3(1.75f, 0.05f, 0.6f), darkwood);
        B(n, new Vector3(0, 1.5f, -0.36f), new Vector3(1.9f, 0.05f, 0.24f), wood);
        for (var i = 0; i < 6; i++)
        {
            var r = Roll(0.05f, 0.12f);
            var gearNode = Node("Cog", n.TransformPoint(new Vector3(Roll(-0.75f, 0.75f), 0.945f, Roll(-0.2f, 0.2f))), Roll(0, 90), n);
            for (var k = 0; k < 4; k++) B(gearNode, Vector3.zero, new Vector3(r * 2, 0.02f, r * 0.35f), brass, Rot(0, k * 45, 0), 0.004f);
            L(gearNode, Vector3.zero, brass, 12, P(r * 0.5f, -0.012f), P(r * 0.78f, -0.012f), P(r * 0.78f, 0.012f), P(r * 0.5f, 0.012f));
        }
        for (var i = 0; i < 4; i++) Rod(n, new Vector3(-0.6f + i * 0.4f, 0.95f, Roll(-0.1f, 0.25f)), 0.012f, Roll(0.18f, 0.32f), i % 2 == 0 ? iron : brass, Rot(0, Roll(0, 180), 90));
        for (var i = 0; i < 5; i++) Bottle(n.TransformPoint(new Vector3(-0.75f + i * 0.34f, 1.53f, -0.36f)));
        Candle(n.TransformPoint(new Vector3(0.8f, 0.93f, -0.18f)), 0.16f, true);
        Quad(n, new Vector3(-0.45f, 0.936f, 0.1f), 0.3f, 0.4f, paper, Rot(-90, 17, 0));
        Solid(n, new Vector3(0, 0.47f, 0), new Vector3(1.9f, 0.94f, 0.7f));
    }

    static void Column(Vector3 floor, float height, Material mat, float radius = 0.65f)
    {
        var n = Node("Column", floor);
        B(n, new Vector3(0, 0.22f, 0), new Vector3(radius * 2.6f, 0.44f, radius * 2.6f), mat, null, 0.05f);
        L(n, Vector3.zero, mat, 18, P(radius * 1.2f, 0.44f), P(radius * 1.2f, 0.62f), P(radius, 0.72f), P(radius * 0.86f, height - 0.8f), P(radius * 1.05f, height - 0.7f), P(radius * 1.25f, height - 0.35f));
        B(n, new Vector3(0, height - 0.18f, 0), new Vector3(radius * 2.8f, 0.36f, radius * 2.8f), mat, null, 0.06f);
        for (var i = 0; i < 8; i++)
        {
            var a = i * Mathf.PI / 4;
            B(n, new Vector3(Mathf.Cos(a) * radius * 0.93f, height * 0.5f, Mathf.Sin(a) * radius * 0.93f), new Vector3(0.09f, height - 1.7f, 0.09f), mat, Rot(0, -i * 45, 0), 0.03f);
        }
        var solid = n.gameObject.AddComponent<CapsuleCollider>();
        solid.radius = radius;
        solid.height = height;
        solid.center = Vector3.up * height / 2;
    }
}

using System.Collections.Generic;
using UnityEngine;

// Эффекты из простых фигур. В тестах без запуска игры ничего не создают.
public static class Fx
{
    public static readonly Color Past = Hex("5CAFCF"), Present = Hex("E3C27E"), Future = Hex("8966B5"), Rift = Hex("B0202C");

    static readonly Dictionary<(Color, bool), Material> materials = new Dictionary<(Color, bool), Material>();

    public static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        return c;
    }

    // Часть модели по имени. Blender добавляет к повторяющимся именам хвост вида ".001".
    public static Transform Find(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name || t.name.StartsWith(name + ".")) return t;
        return null;
    }

    // Материал по умолчанию в сборке URP отсутствует, поэтому задаём свой.
    public static Material Mat(Color color, bool glow = false)
    {
        if (materials.TryGetValue((color, glow), out var m) && m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
        m.SetFloat("_Smoothness", 0.18f); // по умолчанию URP даёт пластиковый блеск
        if (glow)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * 2f);
        }
        materials[(color, glow)] = m;
        return m;
    }

    static readonly Dictionary<(string, Color), Material> looks = new Dictionary<(string, Color), Material>();

    // Материал с фактурой из временных ресурсов (ткань, кожа, латунь, железо), перекрашенный в нужный цвет.
    public static Material Look(string name, Color tint)
    {
        if (looks.TryGetValue((name, tint), out var m) && m != null) return m;
        var template = Resources.Load<Material>("Looks/" + name);
        if (!template) return Mat(tint);
        return looks[(name, tint)] = new Material(template) { color = tint };
    }

    public static Material Ghost => Resources.Load<Material>("FxGhost");

    public static Transform Pivot(Transform parent, string name, Vector3 at)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = at;
        return t;
    }

    // Деталь модели без коллайдера.
    public static GameObject Part(Transform parent, PrimitiveType type, Vector3 at, Vector3 size, Material material, string name = "Part")
    {
        var part = GameObject.CreatePrimitive(type);
        part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = at;
        part.transform.localScale = size;
        if (material) part.GetComponent<Renderer>().sharedMaterial = material;
        return part;
    }

    public static void Remove(GameObject go)
    {
        if (Application.isPlaying) Object.Destroy(go);
        else Object.DestroyImmediate(go);
    }

    static LineRenderer Line(string name, Color color, float width, float life)
    {
        var go = new GameObject(name);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = Mat(color, true);
        line.widthMultiplier = width;
        line.useWorldSpace = true;
        go.AddComponent<FxFade>().life = life;
        return line;
    }

    public static void Tracer(IList<Vector3> path, Color color)
    {
        if (!Application.isPlaying) return;
        var line = Line("Tracer", color, 0.06f, 0.28f);
        line.positionCount = path.Count;
        for (var i = 0; i < path.Count; i++) line.SetPosition(i, path[i]);
        BulletGlow.Spawn(path, color);
    }

    public static void Ring(Vector3 centre, float radius, Color color, float life, bool grow = true)
    {
        if (!Application.isPlaying) return;
        var line = Line("Ring", color, 0.08f, life);
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = 48;
        for (var i = 0; i < 48; i++)
        {
            var a = i * Mathf.PI * 2 / 48;
            line.SetPosition(i, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius);
        }
        line.transform.position = centre;
        if (grow) line.GetComponent<FxFade>().grow = 1f / life;
    }

    public static void Sparks(Vector3 point, Color color, int count = 8, float speed = 4f)
    {
        if (!Application.isPlaying) return;
        for (var i = 0; i < count; i++)
        {
            var bit = Part(null, PrimitiveType.Cube, point, Vector3.one * 0.07f, Mat(color, true), "Spark");
            var fade = bit.AddComponent<FxFade>();
            fade.life = 0.35f + Random.value * 0.35f;
            fade.velocity = Random.onUnitSphere * speed + Vector3.up * 1.5f;
            fade.gravity = 9f;
        }
    }

    // Тяжёлое встало на место: пыль, лязг и дрожь камеры, если герой рядом.
    public static void Thud(Vector3 at)
    {
        if (!Application.isPlaying) return;
        Sparks(at, Hex("5A5448"), 22, 2.5f);
        Sounds.Play(Sfx.Metal);
        var hero = PlayerController.Current;
        if (hero && hero.View && Vector3.Distance(hero.transform.position, at) < 16f) hero.View.Shake(0.3f);
    }

    public static void Flash(Vector3 point, Color color, float intensity = 3f)
    {
        if (!Application.isPlaying) return;
        var go = new GameObject("Flash");
        go.transform.position = point;
        var light = go.AddComponent<Light>();
        light.color = color;
        light.range = 6;
        light.intensity = intensity;
        go.AddComponent<FxFade>().life = 0.1f;
    }

    // Призрачная копия фигуры на месте, где она была.
    public static void Echo(Transform source, Vector3 position, float life)
    {
        if (!Application.isPlaying || Ghost == null) return;
        var root = new GameObject("Ghost");
        root.transform.position = position;
        foreach (var renderer in source.GetComponentsInChildren<MeshRenderer>())
        {
            var mesh = renderer.GetComponent<MeshFilter>();
            if (!mesh) continue;
            var copy = new GameObject("Mesh");
            copy.transform.SetPositionAndRotation(renderer.transform.position - source.position + position, renderer.transform.rotation);
            copy.transform.localScale = renderer.transform.lossyScale;
            copy.transform.SetParent(root.transform, true);
            copy.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
            var parts = new Material[mesh.sharedMesh.subMeshCount]; // у моделей несколько материалов на сетку
            for (var i = 0; i < parts.Length; i++) parts[i] = Ghost;
            copy.AddComponent<MeshRenderer>().sharedMaterials = parts;
        }
        foreach (var skin in source.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (skin.name.Contains("Hair")) continue;
            var baked = new Mesh();
            skin.BakeMesh(baked, true);
            var copy = new GameObject("Skin");
            copy.transform.SetPositionAndRotation(skin.transform.position - source.position + position, skin.transform.rotation);
            copy.transform.SetParent(root.transform, true);
            copy.AddComponent<MeshFilter>().sharedMesh = baked;
            var parts = new Material[baked.subMeshCount];
            for (var i = 0; i < parts.Length; i++) parts[i] = Ghost;
            copy.AddComponent<MeshRenderer>().sharedMaterials = parts;
            Object.Destroy(baked, life + 0.1f);
        }
        root.AddComponent<FxFade>().life = life;
    }
}

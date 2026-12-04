using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// Окружения monami66 из Assets/Art/Locations (описание: tools/blender/README_locations.md).
public static partial class SceneBuilder
{
    const string Cuts = "Assets/World/Meshes";

    // Без коллайдера: задник, воздух, плоская мелочь на полу и то, что висит выше головы или движется.
    static readonly Regex Ghostly = new Regex("^(Rain|FogWall|Skyline|SkyGlow|Puddles|Papers|Newspapers|Vault|VaultGlass|GlassVault|Skylight|TimeRing|TimeRift|HangingGear|Lantern|Candle$|CandleSconce|Ivy|Banner|PillarBanner|DeathCertificate|Portrait|PocketWatch|OilLamp|Inkwell|Magnifier|TeaCup|Tools|ClothDrape|GreatWindow_|GreatClock_|Hand_|LancetWindows|ArchWindows|Armillary|WardClock)");

    static string Plainly(Transform t) => Regex.Replace(t.name, @"(__away)?(\.\d+)?$", "");

    static void Swing(Transform part, Vector3 axis, float angle, float speed)
    {
        var sway = part.gameObject.AddComponent<Sway>();
        sway.axis = axis;
        sway.angle = angle;
        sway.speed = speed;
    }

    // Модель локации целиком: масштаб 1 = 1 м, вход со стороны Z=0, смотрит в +Z. Коллайдеры по сеткам,
    // огни на пустышках Light_*, стрелки и шестерни крутятся вокруг своей оси Z.
    static Transform Environment(string name, Vector3 at = default, params string[] without)
    {
        var root = Model(null, $"Locations/{name}/{name}", yaw: 0);
        root.position = at;
        foreach (Transform part in root.Cast<Transform>().ToArray())
            if (without.Contains(Plainly(part))) part.gameObject.SetActive(false);
        foreach (var t in root.GetComponentsInChildren<Transform>(false))
        {
            var n = Plainly(t);
            if (n.StartsWith("Light_Warm")) Point(t, Vector3.zero, "FFC27A", 7f, 1.5f).gameObject.AddComponent<Flicker>().amount = 0.07f;
            else if (n.StartsWith("Light_Magic")) Point(t, Vector3.zero, "7FD0F0", 9f, 2f).gameObject.AddComponent<Flicker>().speed = 1.5f;
            else if (n.StartsWith("Light_Cold")) Point(t, Vector3.zero, "B9A0E8", 6f, 1.3f);
            if (n.EndsWith("MinuteHand") || n == "Hand_Minute") t.gameObject.AddComponent<Spinner>().speed = new Vector3(0, 0, -6);
            else if (n.EndsWith("HourHand") || n == "Hand_Hour") t.gameObject.AddComponent<Spinner>().speed = new Vector3(0, 0, -0.5f);
            else if (n.EndsWith("_Wheel")) t.gameObject.AddComponent<Spinner>().speed = new Vector3(0, 0, t.position.x > 0 ? 14 : -18);
            else if (n.StartsWith("TimeRing")) t.gameObject.AddComponent<Spinner>().speed = new Vector3(0, 0, n.EndsWith("2") ? -3 : 4);
            else if (n == "Pendulum") { var sway = t.gameObject.AddComponent<Sway>(); sway.angle = 9f; sway.speed = 3f; }
        }
        foreach (Transform part in root)
        {
            if (!part.gameObject.activeSelf) continue;
            var side = part.position.x > 0 ? 1 : -1;
            switch (Plainly(part))
            {
                case "Curtain": Swing(part, Vector3.forward, 1.6f, 0.9f); break;
                case "Banner": case "PillarBanner": Swing(part, Vector3.forward, 1.1f, 0.8f); break;
                case "Lantern": Swing(part, Vector3.forward, 2.2f, 0.9f); break;
                case "VioletLamp": Swing(part, Vector3.forward, 3f, 1.1f); break;
                case "HangingGear": Swing(part, Vector3.right, 1.6f, 0.5f); break;
                case "PocketWatch_Hanging": Swing(part, Vector3.forward, 9f, 2.2f); break;
                case "TeaCup": Particles("Steam", part.position + Vector3.up * 0.13f, new Vector3(0.03f, 0.02f, 0.03f), 10, 1.8f, 0.035f, 0.09f, new Vector3(0, 0.13f, 0), steam); break;
                case "Gear_Large": part.gameObject.AddComponent<Spinner>().speed = new Vector3(side * 7, 0, 0); break;
                case "Gear_Medium": part.gameObject.AddComponent<Spinner>().speed = new Vector3(side * -12, 0, 0); break;
                case "Gear_Small": part.gameObject.AddComponent<Spinner>().speed = new Vector3(side * 20, 0, 0); break;
            }
        }
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(false))
        {
            if (Plainly(filter.transform).StartsWith("FogWall")) filter.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var top = filter.transform;
            while (top.parent && top.parent != root) top = top.parent;
            if (top == root || !Ghostly.IsMatch(Plainly(top))) filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
        }
        return root;
    }

    // Прячет мелкие предметы модели на участке пола: там стоят объекты сюжета.
    static void Clear(Transform root, float xMin, float xMax, float zMin, float zMax)
    {
        foreach (Transform part in root)
        {
            var views = part.GetComponentsInChildren<Renderer>();
            if (views.Length == 0) continue;
            var b = views[0].bounds;
            foreach (var view in views) b.Encapsulate(view.bounds);
            if (b.size.x < 4 && b.size.z < 4 && b.min.y < 2.5f && b.center.x > xMin && b.center.x < xMax && b.center.z > zMin && b.center.z < zMax)
                part.gameObject.SetActive(false);
        }
    }

    static Light Glow(Vector3 at, string hex, float range, float intensity, bool shadows = false)
    {
        var light = Point(Group("Fill light", at).transform, Vector3.zero, hex, range, intensity);
        if (shadows) { light.shadows = LightShadows.Soft; light.shadowStrength = 0.8f; }
        return light;
    }

    // Невидимая граница там, где модель продолжается дальше игрового уровня.
    static void Fence(Vector3 at, Vector3 size) => Group("Fence", at).AddComponent<BoxCollider>().size = size;

    // Вырезает из части модели коробку (провал в полу, проём в стене): треугольники режутся по её граням.
    static void Hole(Transform root, string part, Bounds box)
    {
        Directory.CreateDirectory(Cuts);
        foreach (var filter in root.Cast<Transform>().Where(t => Plainly(t) == part).SelectMany(t => t.GetComponentsInChildren<MeshFilter>()))
            Cut(filter, box, root.name + "_" + part);
    }

    static void Cut(MeshFilter filter, Bounds box, string name)
    {
        Directory.CreateDirectory(Cuts);
        var removed = false;
        var source = filter.sharedMesh;
        var toWorld = filter.transform.localToWorldMatrix;
        var points = source.vertices;
        var normals = source.normals;
        var uvs = source.uv;
        // Прежние вершины остаются общими: иначе вырез в большой модели утраивал бы их число.
        var newPoints = new List<Vector3>(points);
        var newNormals = new List<Vector3>(normals);
        var newUvs = new List<Vector2>(uvs.Length > 0 ? uvs : new Vector2[points.Length]);
        var parts = new List<int>[source.subMeshCount];
        for (var s = 0; s < source.subMeshCount; s++)
        {
            parts[s] = new List<int>();
            var indices = source.GetTriangles(s);
            for (var i = 0; i < indices.Length; i += 3)
            {
                var area = new Bounds(toWorld.MultiplyPoint3x4(points[indices[i]]), Vector3.zero);
                for (var k = 1; k < 3; k++) area.Encapsulate(toWorld.MultiplyPoint3x4(points[indices[i + k]]));
                if (!box.Intersects(area))
                {
                    for (var k = 0; k < 3; k++) parts[s].Add(indices[i + k]);
                    continue;
                }
                var rest = new List<Corner>();
                for (var k = 0; k < 3; k++)
                {
                    var v = indices[i + k];
                    rest.Add(new Corner { at = points[v], world = toWorld.MultiplyPoint3x4(points[v]), normal = normals[v], uv = uvs.Length > 0 ? uvs[v] : Vector2.zero });
                }
                for (var face = 0; face < 6 && rest.Count > 2; face++)
                {
                    var axis = face / 2;
                    var sign = face % 2 == 0 ? -1f : 1f;
                    var edge = sign < 0 ? box.min[axis] : box.max[axis];
                    var outside = Split(rest, c => (c.world[axis] - edge) * sign, true);
                    rest = Split(rest, c => (c.world[axis] - edge) * sign, false);
                    for (var t = 2; t < outside.Count; t++)
                        foreach (var c in new[] { outside[0], outside[t - 1], outside[t] })
                        {
                            parts[s].Add(newPoints.Count);
                            newPoints.Add(c.at);
                            newNormals.Add(c.normal);
                            newUvs.Add(c.uv);
                        }
                }
                removed |= rest.Count > 2;
            }
        }
        if (!removed) return; // в коробку ничего не попало: модель остаётся как есть
        var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, subMeshCount = parts.Length };
        mesh.SetVertices(newPoints);
        mesh.SetNormals(newNormals);
        mesh.SetUVs(0, newUvs);
        for (var s = 0; s < parts.Length; s++) mesh.SetTriangles(parts[s], s);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        var path = $"{Cuts}/{mesh.name}.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        filter.sharedMesh = mesh;
        var collider = filter.GetComponent<MeshCollider>();
        if (collider) collider.sharedMesh = mesh;
    }

    struct Corner
    {
        public Vector3 at, world, normal;
        public Vector2 uv;
    }

    // Часть выпуклого многоугольника по одну сторону плоскости: side > 0 это «снаружи».
    static List<Corner> Split(List<Corner> shape, System.Func<Corner, float> side, bool outside)
    {
        var result = new List<Corner>();
        for (var i = 0; i < shape.Count; i++)
        {
            Corner a = shape[i], b = shape[(i + 1) % shape.Count];
            float da = side(a) * (outside ? 1 : -1), db = side(b) * (outside ? 1 : -1);
            if (da >= 0) result.Add(a);
            if (da * db >= 0) continue;
            var t = da / (da - db);
            result.Add(new Corner { at = Vector3.Lerp(a.at, b.at, t), world = Vector3.Lerp(a.world, b.world, t), normal = Vector3.Lerp(a.normal, b.normal, t), uv = Vector2.Lerp(a.uv, b.uv, t) });
        }
        return result;
    }
}

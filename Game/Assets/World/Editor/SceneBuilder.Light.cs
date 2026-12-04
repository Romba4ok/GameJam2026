using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Свет идёт от самих вещей: у каждого пламени, фонаря и кристалла свой огонёк, а заливки без источника приглушены.
public static partial class SceneBuilder
{
    static void Sources()
    {
        var all = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID)
            .Where(l => l.type != LightType.Directional && l.intensity > 0).ToList();
        var fills = all.Where(l => l.transform.parent && l.transform.parent.name.StartsWith("Fill light")).ToList();
        var lamps = all.Except(fills).ToList();
        var glowing = Glowing().ToList();

        // Свет ламп достаёт чуть дальше и ярче: теперь он, а не общая подсветка, показывает локацию.
        foreach (var lamp in lamps)
        {
            lamp.intensity *= 1.25f;
            lamp.range *= 1.15f;
        }
        var added = 0;
        foreach (var (view, at, color) in glowing)
        {
            if (lamps.Any(l => Vector3.Distance(l.transform.position, at) < 1.7f)) continue;
            var light = new GameObject("Glow light").AddComponent<Light>();
            light.transform.position = at;
            light.transform.SetParent(view.transform, true); // гаснет вместе с вещью
            light.type = LightType.Point;
            light.color = color;
            var warm = color.r > color.b;
            light.range = 4.5f;
            light.intensity = warm ? 1.25f : 1.1f;
            if (warm) light.gameObject.AddComponent<Flicker>().amount = 0.08f;
            lamps.Add(light);
            added++;
        }
        // Заливка, у которой рядом нет ни лампы, ни пламени, почти гаснет: иначе вся карта освещена одинаково.
        foreach (var fill in fills)
        {
            if (glowing.Any(g => Vector3.Distance(g.at, fill.transform.position) < 2.5f)) continue;
            fill.intensity *= 0.5f;
            fill.range *= 0.85f;
        }
        foreach (var lamp in lamps)
            if (lamp.type == LightType.Point) lamp.gameObject.AddComponent<Halo>();
        Debug.Log($"Свет от вещей: добавлено {added}, ламп {lamps.Count}, заливок {fills.Count}");
    }

    // Небольшие светящиеся части сцены: где они, там и источник света.
    static IEnumerable<(Renderer view, Vector3 at, Color color)> Glowing()
    {
        foreach (var view in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
        {
            var mesh = view.GetComponent<MeshFilter>() ? view.GetComponent<MeshFilter>().sharedMesh : null;
            if (!mesh || view.GetComponent<TextMesh>() || view.GetComponentInParent<Shimmer>(true)) continue;
            var materials = view.sharedMaterials;
            for (var s = 0; s < Mathf.Min(materials.Length, mesh.subMeshCount); s++)
            {
                var m = materials[s];
                if (!m || !m.IsKeywordEnabled("_EMISSION") || !m.HasProperty("_EmissionColor")) continue;
                var glow = m.GetColor("_EmissionColor");
                var peak = glow.maxColorComponent;
                if (peak < 0.9f) continue;
                var local = mesh.GetSubMesh(s).bounds;
                var size = Vector3.Scale(local.size, view.transform.lossyScale);
                if (Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) > 1.2f) continue; // небо, луна и витрины не лампы
                view.shadowCastingMode = ShadowCastingMode.Off;
                yield return (view, view.transform.TransformPoint(local.center), new Color(glow.r / peak, glow.g / peak, glow.b / peak));
            }
        }
    }

    // Луч из окна: два скрещённых полотна от узкого конца к широкому.
    static void Beam(Vector3 from, Vector3 to, float narrow, float wide, string hex, float strength)
    {
        var go = Group("Beam", from);
        var axis = to - from;
        var first = Vector3.Cross(axis, Vector3.up).normalized;
        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        foreach (var side in new[] { first, Vector3.Cross(axis, first).normalized })
        {
            var start = points.Count;
            var normal = Vector3.Cross(axis, side).normalized;
            points.AddRange(new[] { -side * narrow / 2, side * narrow / 2, axis + side * wide / 2, axis - side * wide / 2 });
            normals.AddRange(new[] { normal, normal, normal, normal });
            uvs.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }
        var mesh = new Mesh { name = "Beam" };
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var view = go.AddComponent<MeshRenderer>();
        var material = Asset("Beam_" + hex, "ThirteenthHour/Beam");
        material.SetColor("_Color", Hex(hex) * strength);
        EditorUtility.SetDirty(material);
        view.sharedMaterial = material;
        view.shadowCastingMode = ShadowCastingMode.Off;
        view.receiveShadows = false;
    }
}

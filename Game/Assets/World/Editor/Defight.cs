using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Две грани в одной плоскости мерцают друг сквозь друга. Меньшая выдвигается на пару миллиметров наружу.
// Модели художника правятся при импорте (файлы FBX не меняются), геометрия из кода — при сборке сцен.
public static class Defight
{
    const float Same = 0.0016f, Lift = 0.0025f, Enough = 0.002f;

    class Face
    {
        public int part, axis, sign, level, rank;
        public float c, at, area; // at — плоскость после выдвижения
        public List<Vector2[]> triangles = new List<Vector2[]>();
        public HashSet<int> corners = new HashSet<int>();
        public Vector2 min = Vector2.one * float.MaxValue, max = Vector2.one * float.MinValue;
    }

    public class Part
    {
        public Transform node;
        public Mesh mesh;
        public bool movable;
        public int[] rank; // по подмешам: кто кого накрывает (кайма над полом, лужа над каймой)
    }

    // Возвращает изменённые вершины по частям; space — оси, в которых ищутся общие плоскости.
    public static Dictionary<Part, Vector3[]> Solve(Transform space, List<Part> parts)
    {
        var faces = new List<Face>();
        for (var p = 0; p < parts.Count; p++)
        {
            var mesh = parts[p].mesh;
            var matrix = space.worldToLocalMatrix * parts[p].node.localToWorldMatrix;
            var v = mesh.vertices.Select(q => matrix.MultiplyPoint3x4(q)).ToArray();
            // Треугольники одной плоскости с общими вершинами — одна грань.
            var root = new Dictionary<(int, int, int, int), int>();
            var up = new List<int>();
            var found = new List<(int slot, int sub, int axis, int sign, float c, int[] i, float area)>();
            int Top(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
            for (var s = 0; s < mesh.subMeshCount; s++)
            {
                var t = mesh.GetTriangles(s);
                for (var k = 0; k + 2 < t.Length; k += 3)
                {
                    Vector3 a = v[t[k]], b = v[t[k + 1]], c = v[t[k + 2]];
                    var n = Vector3.Cross(b - a, c - a);
                    var area = n.magnitude / 2;
                    if (area < 0.0004f) continue;
                    n.Normalize();
                    for (var axis = 0; axis < 3; axis++)
                    {
                        if (Mathf.Abs(n[axis]) < 0.9995f) continue;
                        var at = (a[axis] + b[axis] + c[axis]) / 3;
                        var slot = up.Count;
                        up.Add(slot);
                        var index = new[] { t[k], t[k + 1], t[k + 2] };
                        foreach (var i in index)
                        {
                            var key = (i, s, axis, n[axis] > 0 ? 1 : -1);
                            if (root.TryGetValue(key, out var other)) up[Top(slot)] = Top(other);
                            else root[key] = slot;
                        }
                        found.Add((slot, s, axis, n[axis] > 0 ? 1 : -1, at, index, area));
                    }
                }
            }
            var joined = new Dictionary<int, Face>();
            foreach (var f in found)
            {
                var id = Top(f.slot);
                if (!joined.TryGetValue(id, out var face))
                {
                    joined[id] = face = new Face { part = p, axis = f.axis, sign = f.sign, c = f.c };
                    var ranks = parts[p].rank;
                    if (ranks != null && f.sub < ranks.Length) face.rank = ranks[f.sub];
                    faces.Add(face);
                }
                var tri = f.i.Select(i => new Vector2(v[i][(f.axis + 1) % 3], v[i][(f.axis + 2) % 3])).ToArray();
                face.triangles.Add(tri);
                face.area += f.area;
                foreach (var q in tri) { face.min = Vector2.Min(face.min, q); face.max = Vector2.Max(face.max, q); }
                foreach (var i in f.i) face.corners.Add(i);
            }
        }

        // Неподвижные и крупные грани остаются на месте, остальные встают поверх тех, с кем накладываются.
        var placed = new Dictionary<(int, int, int), List<Face>>();
        var moved = new Dictionary<Part, Vector3[]>();

        bool Busy(Face face)
        {
            var slot = Mathf.FloorToInt(face.at / Same);
            for (var d = -1; d <= 1; d++)
                if (placed.TryGetValue((face.axis, face.sign, slot + d), out var near))
                    foreach (var other in near)
                        if (Mathf.Abs(other.at - face.at) <= Same && Overlaps(face, other))
                            return true;
            return false;
        }

        foreach (var face in faces.OrderBy(f => parts[f.part].movable ? 1 : 0).ThenBy(f => f.rank).ThenByDescending(f => f.area).ThenBy(f => f.part))
        {
            face.at = face.c;
            while (parts[face.part].movable && face.level < 6 && Busy(face))
                face.at = face.c + face.sign * ++face.level * Lift;
            var slot = Mathf.FloorToInt(face.at / Same);
            if (!placed.TryGetValue((face.axis, face.sign, slot), out var list)) placed[(face.axis, face.sign, slot)] = list = new List<Face>();
            list.Add(face);
            if (face.level == 0) continue;
            var part = parts[face.part];
            if (!moved.TryGetValue(part, out var vertices)) moved[part] = vertices = part.mesh.vertices;
            var normal = Vector3.zero;
            normal[face.axis] = face.sign * face.level * Lift;
            var shift = part.node.InverseTransformVector(space.TransformVector(normal));
            foreach (var i in face.corners) vertices[i] += shift;
        }
        return moved;
    }

    static bool Overlaps(Face a, Face b)
    {
        if (a.max.x <= b.min.x || b.max.x <= a.min.x || a.max.y <= b.min.y || b.max.y <= a.min.y) return false;
        var sum = 0f;
        foreach (var x in a.triangles)
        foreach (var y in b.triangles)
            if ((sum += Common(x, y)) > Enough) return true;
        return false;
    }

    // Площадь пересечения двух треугольников: первый обрезается сторонами второго.
    public static float Common(Vector2[] a, Vector2[] b)
    {
        var turn = Mathf.Sign((b[1].x - b[0].x) * (b[2].y - b[0].y) - (b[1].y - b[0].y) * (b[2].x - b[0].x));
        var shape = new List<Vector2>(a);
        for (var e = 0; e < 3 && shape.Count > 0; e++)
        {
            Vector2 from = b[e], to = b[(e + 1) % 3];
            float Side(Vector2 q) => ((to.x - from.x) * (q.y - from.y) - (to.y - from.y) * (q.x - from.x)) * turn;
            var next = new List<Vector2>();
            for (var i = 0; i < shape.Count; i++)
            {
                Vector2 p = shape[i], n = shape[(i + 1) % shape.Count];
                float sp = Side(p), sn = Side(n);
                if (sp >= 0) next.Add(p);
                if (sp >= 0 != sn >= 0) next.Add(Vector2.Lerp(p, n, sp / (sp - sn)));
            }
            shape = next;
        }
        var area = 0f;
        for (var i = 0; i < shape.Count; i++) area += shape[i].x * shape[(i + 1) % shape.Count].y - shape[(i + 1) % shape.Count].x * shape[i].y;
        return Mathf.Abs(area) / 2;
    }

    // Геометрия из кода в открытой сцене: модели из файлов неподвижны, наши детали отступают.
    public static int Scene()
    {
        var space = new GameObject("Defight").transform;
        var parts = new List<Part>();
        var owners = new Dictionary<Part, MeshFilter>();
        foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
        {
            var renderer = filter.GetComponent<MeshRenderer>();
            if (!renderer || !renderer.enabled || !filter.sharedMesh || !filter.sharedMesh.isReadable) continue;
            var part = new Part { node = filter.transform, mesh = filter.sharedMesh, movable = !AssetDatabase.Contains(filter.sharedMesh) };
            parts.Add(part);
            owners[part] = filter;
        }
        var moved = Solve(space, parts);
        foreach (var pair in moved)
        {
            var copy = Object.Instantiate(pair.Key.mesh); // меш ящика общий для одинаковых деталей
            copy.name = pair.Key.mesh.name;
            copy.vertices = pair.Value;
            copy.RecalculateBounds();
            owners[pair.Key].sharedMesh = copy;
        }
        Object.DestroyImmediate(space.gameObject);
        return moved.Count;
    }
}

class DefightModels : AssetPostprocessor
{
    public override uint GetVersion() => 3;

    static int Rank(string material) => material.Contains("Puddle") || material.Contains("Pattern") ? 2 : material.Contains("WetEdge") || material.Contains("Rug") ? 1 : 0;

    void OnPostprocessModel(GameObject model)
    {
        if (!assetPath.StartsWith("Assets/Art/Locations/") && !assetPath.StartsWith("Assets/Art/Props/")) return;
        var parts = model.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh)
            .Select(f => new Defight.Part
            {
                node = f.transform, mesh = f.sharedMesh, movable = true,
                rank = f.GetComponent<Renderer>()?.sharedMaterials.Select(m => Rank(m ? m.name : "")).ToArray(),
            }).ToList();
        foreach (var pair in Defight.Solve(model.transform, parts))
        {
            pair.Key.mesh.vertices = pair.Value;
            pair.Key.mesh.RecalculateBounds();
        }
    }
}

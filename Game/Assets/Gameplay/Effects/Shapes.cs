using System.Collections.Generic;
using UnityEngine;

// Временная геометрия вместо голых кубов: ящики с фасками и тела вращения.
// UV заданы в метрах, поэтому текстуры не растягиваются на больших поверхностях.
public static class Shapes
{
    static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

    class Builder
    {
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> triangles = new List<int>();

        // Выпуклый многоугольник вокруг начала координат: обход сам разворачивается наружу.
        public void Face(params Vector3[] corners)
        {
            var normal = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]);
            var centre = Vector3.zero;
            foreach (var c in corners) centre += c;
            if (Vector3.Dot(normal, centre) < 0)
            {
                System.Array.Reverse(corners);
                normal = -normal;
            }
            var abs = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
            var first = points.Count;
            foreach (var c in corners)
            {
                points.Add(c);
                uvs.Add(abs.x >= abs.y && abs.x >= abs.z ? new Vector2(c.z, c.y)
                    : abs.y >= abs.z ? new Vector2(c.z, c.x) : new Vector2(c.x, c.y));
            }
            for (var i = 2; i < corners.Length; i++) triangles.AddRange(new[] { first, first + i - 1, first + i });
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    public static void ClearCache() => cache.Clear();

    public static Mesh Box(Vector3 size, float bevel = 0.015f)
    {
        var key = $"box {size.x:0.###} {size.y:0.###} {size.z:0.###} {bevel:0.###}";
        if (cache.TryGetValue(key, out var mesh) && mesh) return mesh;
        var h = size / 2;
        bevel = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.45f);
        // Угол ящика на грани axis: по этой оси полный размер, по остальным отступ на фаску.
        Vector3 P(int axis, int sx, int sy, int sz)
        {
            var s = new Vector3(sx, sy, sz);
            var p = Vector3.zero;
            for (var i = 0; i < 3; i++) p[i] = s[i] * (h[i] - (i == axis ? 0f : bevel));
            return p;
        }
        var b = new Builder();
        var signs = new[] { -1, 1 };
        foreach (var s in signs)
        {
            b.Face(P(0, s, -1, -1), P(0, s, 1, -1), P(0, s, 1, 1), P(0, s, -1, 1));
            b.Face(P(1, -1, s, -1), P(1, 1, s, -1), P(1, 1, s, 1), P(1, -1, s, 1));
            b.Face(P(2, -1, -1, s), P(2, 1, -1, s), P(2, 1, 1, s), P(2, -1, 1, s));
        }
        if (bevel > 0)
            foreach (var s in signs)
            foreach (var t in signs)
            {
                b.Face(P(0, s, t, -1), P(0, s, t, 1), P(1, s, t, 1), P(1, s, t, -1));
                b.Face(P(0, s, -1, t), P(0, s, 1, t), P(2, s, 1, t), P(2, s, -1, t));
                b.Face(P(1, -1, s, t), P(1, 1, s, t), P(2, 1, s, t), P(2, -1, s, t));
                foreach (var u in signs) b.Face(P(0, s, t, u), P(1, s, t, u), P(2, s, t, u));
            }
        return cache[key] = b.Build(key);
    }

    // Тело вращения вокруг Y. Профиль: пары (радиус, высота) снизу вверх; радиус 0 закрывает торец.
    public static Mesh Lathe(int sides, params Vector2[] profile)
    {
        var key = "lathe " + sides;
        foreach (var p in profile) key += $" {p.x:0.###},{p.y:0.###}";
        if (cache.TryGetValue(key, out var mesh) && mesh) return mesh;
        var points = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        var run = 0f;
        for (var k = 0; k + 1 < profile.Length; k++)
        {
            var low = profile[k];
            var high = profile[k + 1];
            var length = Vector2.Distance(low, high);
            var first = points.Count;
            var around = Mathf.PI * (low.x + high.x);
            for (var i = 0; i <= sides; i++)
            {
                var a = i * Mathf.PI * 2 / sides;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                points.Add(d * low.x + Vector3.up * low.y);
                points.Add(d * high.x + Vector3.up * high.y);
                uvs.Add(new Vector2(around * i / sides, run));
                uvs.Add(new Vector2(around * i / sides, run + length));
            }
            for (var i = 0; i < sides; i++)
            {
                var v = first + i * 2;
                triangles.AddRange(new[] { v, v + 1, v + 3, v, v + 3, v + 2 });
            }
            run += length;
        }
        mesh = new Mesh { name = key.Length > 60 ? key.Substring(0, 60) : key };
        mesh.SetVertices(points);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return cache[key] = mesh;
    }

    // Штора: полотно складками, верхний край в начале координат, смотрит в +Z.
    public static Mesh Folds(float width, float height, int folds = 5, float depth = 0.07f)
    {
        var key = $"folds {width:0.###} {height:0.###} {folds} {depth:0.###}";
        if (cache.TryGetValue(key, out var mesh) && mesh) return mesh;
        const int rows = 6;
        var columns = folds * 8;
        var points = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        for (var side = 0; side < 2; side++)
        {
            var first = points.Count;
            for (var y = 0; y <= rows; y++)
            for (var x = 0; x <= columns; x++)
            {
                var u = x / (float)columns;
                var v = y / (float)rows;
                var wave = Mathf.Sin(u * folds * Mathf.PI * 2) * depth * (0.45f + 0.55f * v);
                points.Add(new Vector3((u - 0.5f) * width * (0.82f + 0.18f * v), -v * height, wave));
                uvs.Add(new Vector2(u * width * 1.4f, -v * height));
            }
            for (var y = 0; y < rows; y++)
            for (var x = 0; x < columns; x++)
            {
                var a = first + y * (columns + 1) + x;
                var c = a + columns + 1;
                triangles.AddRange(side == 0 ? new[] { a, a + 1, c, a + 1, c + 1, c } : new[] { a, c, a + 1, a + 1, c, c + 1 });
            }
        }
        mesh = new Mesh { name = key };
        mesh.SetVertices(points);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return cache[key] = mesh;
    }

    // Объект с готовой сеткой, без коллайдера.
    public static GameObject Make(Transform parent, string name, Mesh mesh, Material material, Vector3 localPosition, Quaternion? rotation = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = rotation ?? Quaternion.identity;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }
}

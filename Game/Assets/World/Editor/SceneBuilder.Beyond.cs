using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Что видно за открытой дверью: в стене прорезан проём, а за ним небольшая комната или кусок улицы.
public static partial class SceneBuilder
{
    public const float BeyondDepth = 4.4f;

    static void Passages(string scene)
    {
        var cuts = new Dictionary<MeshFilter, string>();
        foreach (var door in Object.FindObjectsByType<DoorSwing>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
        {
            var frame = door.transform.Find("Frame");
            // Сначала убираем всё, что стояло в проёме и за стеной, потом ставим комнату.
            Carve(door, frame, new Vector3(0, 1.745f, -0.45f), new Vector3(2.92f, 3.45f, 1.14f), scene, cuts);
            Carve(door, frame, new Vector3(0, 1.88f, -2.45f), new Vector3(4.2f, 3.72f, 3.9f), scene, cuts);
            var sign = frame.Find("Sign").GetComponent<Renderer>().sharedMaterial.name.Replace("Sign_", "");
            Room(Node("Beyond", frame.position, frame.eulerAngles.y, door.transform.parent), sign);
        }
    }

    static void Carve(DoorSwing door, Transform frame, Vector3 centre, Vector3 size, string scene, Dictionary<MeshFilter, string> cuts)
    {
        var across = Mathf.Abs(frame.forward.x) > 0.5f; // двери стоят только по осям
        var box = new Bounds(frame.TransformPoint(centre), across ? new Vector3(size.z, size.y, size.x) : size);
        var inner = new Bounds(box.center, box.size - Vector3.one * 0.02f);
        foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
        {
            var view = filter.GetComponent<MeshRenderer>();
            if (!view || !filter.sharedMesh || filter.GetComponent<TextMesh>() || filter.transform.IsChildOf(door.transform)
                || !view.bounds.Intersects(inner) || Moves(filter.transform)) continue;
            // У каждой модели один файл на все её проёмы: повторный вырез его заменяет.
            if (!cuts.TryGetValue(filter, out var name)) cuts[filter] = name = $"Door_{scene}_{cuts.Count}";
            Cut(filter, box, name);
        }
    }

    static void Room(Transform n, string sign)
    {
        var street = sign == "exit";
        var cold = sign == "asylum" || sign == "wing";
        var stony = sign == "cathedral" || sign == "archive";
        var floor = street ? cobble : cold ? tileFloor : stony ? flagstone : boards;
        var wall = street ? brick : cold ? plaster : stony ? stone : sign == "workshop" ? brick : wallGreen;
        void Slab(Vector3 at, Vector3 size, Material mat) => B(n, at, size, mat, null, 0);

        Slab(new Vector3(0, -0.105f, -2.25f), new Vector3(4.4f, 0.2f, 4.45f), floor);
        Slab(new Vector3(0, 1.85f, -BeyondDepth - 0.1f), new Vector3(4.6f, 3.9f, 0.2f), wall);
        foreach (var s in new[] { -1, 1 }) Slab(new Vector3(s * 2.2f, 1.85f, -2.3f), new Vector3(0.2f, 3.9f, 4.3f), wall);
        Slab(new Vector3(0, 3.8f, -2.3f), new Vector3(4.6f, 0.2f, 4.3f), street ? coal : darkwood);

        var back = -BeyondDepth + 0.05f;
        if (street)
        {
            // Ночная улица: фонарный столб, окна дома напротив и лужа света.
            Rod(n, new Vector3(1.25f, 1.45f, -3.2f), 0.06f, 2.9f, iron);
            Lantern(n, new Vector3(1.25f, 3f, -3.2f), "FFC46B", 0.9f);
            foreach (var x in new[] { -1.1f, 0f })
            {
                Slab(new Vector3(x, 2.3f, back), new Vector3(0.7f, 1f, 0.06f), blue);
                Slab(new Vector3(x, 2.3f, back + 0.04f), new Vector3(0.06f, 1.06f, 0.04f), darkwood);
                Slab(new Vector3(x, 2.3f, back + 0.04f), new Vector3(0.76f, 0.06f, 0.04f), darkwood);
            }
            Slab(new Vector3(-1.5f, 0.4f, -3.4f), new Vector3(0.8f, 0.8f, 0.8f), wood);
        }
        else if (stony)
        {
            // Ниши с книгами или свечами.
            foreach (var y in new[] { 0.9f, 1.65f, 2.4f })
            {
                Slab(new Vector3(-0.7f, y, back + 0.15f), new Vector3(2.2f, 0.07f, 0.32f), darkwood);
                for (var i = 0; i < 9; i++)
                    Slab(new Vector3(-1.65f + i * 0.23f, y + 0.22f + i % 3 * 0.02f, back + 0.15f), new Vector3(0.13f, 0.36f + i % 3 * 0.04f, 0.24f), BookColors[(i + (int)(y * 3)) % 5]);
            }
            foreach (var x in new[] { 1.1f, 1.45f }) Candle(n.TransformPoint(new Vector3(x, 0, -3.8f)), 0.5f + x * 0.2f, true, n);
        }
        else if (cold)
        {
            Slab(new Vector3(-1.45f, 0.45f, -3.2f), new Vector3(1.1f, 0.14f, 2f), iron);
            Slab(new Vector3(-1.45f, 0.58f, -3.2f), new Vector3(1.05f, 0.12f, 1.95f), linen);
            foreach (var x in new[] { -1.95f, -0.95f })
                foreach (var z in new[] { -4.15f, -2.25f }) Slab(new Vector3(x, 0.2f, z), new Vector3(0.07f, 0.4f, 0.07f), iron);
            for (var x = 0.4f; x < 1.7f; x += 0.22f) Rod(n, new Vector3(x, 2.35f, back + 0.1f), 0.02f, 1.1f, iron);
            Slab(new Vector3(1.05f, 2.35f, back), new Vector3(1.5f, 1.1f, 0.04f), blue);
        }
        else
        {
            // Кабинет или мастерская: стол со свечой и то, чем здесь занимаются.
            Slab(new Vector3(-1.3f, 0.8f, -3.7f), new Vector3(1.4f, 0.08f, 0.8f), darkwood);
            foreach (var x in new[] { -1.9f, -0.7f })
                foreach (var z in new[] { -4f, -3.4f }) Slab(new Vector3(x, 0.4f, z), new Vector3(0.08f, 0.8f, 0.08f), darkwood);
            Candle(n.TransformPoint(new Vector3(-1.5f, 0.84f, -3.6f)), 0.24f, true, n);
            if (sign == "workshop")
                foreach (var (x, y, r) in new[] { (0.8f, 2.1f, 0.75f), (1.5f, 0.95f, 0.45f), (-0.4f, 2.7f, 0.35f) })
                {
                    L(n, new Vector3(x, y, back + 0.1f), brass, 14, P(r * 0.2f, -0.06f), P(r, -0.06f), P(r, 0.06f), P(r * 0.2f, 0.06f)).transform.localRotation = Rot(90, 0, 0);
                    for (var a = 0; a < 360; a += 30)
                        B(n, new Vector3(x, y, back + 0.1f) + Quaternion.Euler(0, 0, a) * Vector3.up * r, new Vector3(r * 0.18f, r * 0.2f, 0.12f), brass, Rot(0, 0, a));
                }
            else
            {
                Slab(new Vector3(1.1f, 1.2f, back + 0.18f), new Vector3(1.5f, 2.4f, 0.36f), darkwood);
                foreach (var y in new[] { 0.55f, 1.2f, 1.85f })
                    for (var i = 0; i < 6; i++)
                        Slab(new Vector3(0.52f + i * 0.23f, y + 0.2f, back + 0.4f), new Vector3(0.14f, 0.34f + i % 3 * 0.05f, 0.12f), BookColors[(i + (int)(y * 4)) % 5]);
            }
        }
        var lamp = Point(n, new Vector3(0, 2.9f, -2.2f), street ? "8FB0E0" : cold ? "9CD8C8" : stony ? "E8B878" : "FFC98A", 4.6f, 1.7f);
        lamp.shadows = LightShadows.None;
    }
}

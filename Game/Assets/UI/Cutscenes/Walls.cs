using System.Collections.Generic;
using UnityEngine;

// Проверка для автопрогона: на пути фигуры не должно быть стен, мебели и других людей.
public static class Walls
{
    public static bool Watching;
    public static readonly List<string> Bumps = new List<string>();
    static readonly HashSet<string> seen = new HashSet<string>();

    public static void Check(Transform walker, params Vector3[] path)
    {
        if (!seen.Add(walker.name + path[0] + path[path.Length - 1])) return;
        for (var i = 1; i < path.Length; i++)
        {
            var steps = Mathf.CeilToInt(Vector3.Distance(path[i - 1], path[i]) / 0.15f);
            for (var s = 0; s <= steps; s++)
            {
                var at = Vector3.Lerp(path[i - 1], path[i], steps == 0 ? 0 : s / (float)steps);
                foreach (var hit in Physics.OverlapCapsule(at + Vector3.up * 0.6f, at + Vector3.up * 1.4f, 0.22f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform.IsChildOf(walker) || Doorway(hit.transform, at)) continue;
                    var what = $"{walker.name}: «{hit.transform.root.name}/{hit.name}» у {at.x:0.0} {at.z:0.0}";
                    if (!Bumps.Exists(b => b.StartsWith($"{walker.name}: «{hit.transform.root.name}/{hit.name}»"))) Bumps.Add(what);
                }
            }
        }
    }

    // Сквозь проём собственной двери ходить можно.
    static bool Doorway(Transform hit, Vector3 at)
    {
        foreach (var door in Object.FindObjectsByType<DoorSwing>(FindObjectsSortMode.None))
        {
            var local = door.transform.Find("Frame").InverseTransformPoint(at);
            if (Mathf.Abs(local.x) < 1.4f && local.z < 0.6f && local.z > -4.4f) return true;
        }
        return false;
    }
}

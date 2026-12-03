using System;
using System.Collections.Generic;
using UnityEngine;

// Полёт пули лучом с отражениями. Одна пуля ранит не больше одной цели.
public static class Ballistics
{
    public class Result
    {
        public readonly List<Vector3> path = new List<Vector3>();
        public int bounces;
        public IDamageable target;
        public bool damaged, killed;
    }

    public static Result Fire(Vector3 origin, Vector3 direction, float damage, int maxBounces, float range, BulletKind kind, Transform shooter)
    {
        var result = new Result();
        direction.Normalize();
        result.path.Add(origin);
        var left = range;
        while (left > 0)
        {
            if (!First(origin, direction, left, shooter, out var hit))
            {
                result.path.Add(origin + direction * left);
                break;
            }
            result.path.Add(hit.point);
            var target = hit.collider.GetComponentInParent<IDamageable>();
            if (target != null && !target.IsDead)
            {
                result.target = target;
                result.damaged = target.Hit(damage, hit.point, result.bounces > 0, kind);
                result.killed = result.damaged && target.IsDead;
                if (result.killed && result.bounces > 0) GameEvents.RaiseRicochetKill();
                break;
            }
            // Число отражений ограничено, поэтому бесконечного цикла между зеркалами нет.
            if (result.bounces >= maxBounces || hit.collider.GetComponentInParent<RicochetSurface>() == null) break;
            result.bounces++;
            left -= hit.distance;
            direction = Vector3.Reflect(direction, hit.normal).normalized;
            origin = hit.point + hit.normal * 0.02f;
        }
        return result;
    }

    // Ближайшее твёрдое препятствие, не считая игнорируемого объекта.
    public static bool First(Vector3 origin, Vector3 direction, float distance, Transform ignore, out RaycastHit best)
    {
        var hits = Physics.RaycastAll(origin, direction, distance, ~0, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            if (ignore != null && hit.transform.IsChildOf(ignore)) continue;
            best = hit;
            return true;
        }
        best = default;
        return false;
    }
}

using UnityEngine;

public enum BulletKind { Normal, Slow, Freeze }

public interface IDamageable
{
    bool IsDead { get; }
    // true, если урон прошёл.
    bool Hit(float damage, Vector3 point, bool bounced, BulletKind kind);
}

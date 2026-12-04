using UnityEngine;

// Вражеская пуля: летит по своему времени, поэтому замирает вместе с миром.
public class Projectile : MonoBehaviour
{
    public Vector3 velocity;
    public float damage, life = 6f;
    public bool Spent { get; private set; }
    TimeAffected clock;
    Transform owner, core;
    float beat;

    public static Projectile Spawn(Vector3 position, Vector3 velocity, float damage, Transform owner)
    {
        var go = new GameObject("Projectile");
        go.transform.position = position;
        var shot = go.AddComponent<Projectile>();
        shot.clock = go.AddComponent<TimeAffected>();
        shot.velocity = velocity;
        shot.damage = damage;
        shot.owner = owner;
        shot.core = Fx.Part(go.transform, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.26f, Fx.Mat(Fx.Rift, true)).transform;
        var trail = go.AddComponent<TrailRenderer>();
        trail.sharedMaterial = Fx.Mat(Fx.Rift, true);
        trail.time = 0.16f;
        trail.widthCurve = AnimationCurve.Linear(0, 0.16f, 1, 0);
        BulletGlow.Light(go, Fx.Rift);
        return shot;
    }

    void Update() => Tick(Time.deltaTime, PlayerController.Current);

    public void Tick(float dt, PlayerController player)
    {
        if (Spent) return;
        var own = clock.Step(dt);
        if (own <= 0 || (player && !player.InPlay)) return;
        if (core) core.localScale = Vector3.one * (0.26f + 0.06f * Mathf.Sin(beat += own * 34f));
        var from = transform.position;
        var step = velocity * own;
        // Попадание по игроку считаем по расстоянию от отрезка полёта до груди.
        if (player)
        {
            var chest = player.transform.position + Vector3.up * 1.1f;
            var t = Mathf.Clamp01(Vector3.Dot(chest - from, step) / Mathf.Max(step.sqrMagnitude, 0.0001f));
            if (Vector3.Distance(from + step * t, chest) < 0.55f)
            {
                player.TakeDamage(damage);
                Vanish(chest);
                return;
            }
        }
        foreach (var hit in Physics.RaycastAll(from, step.normalized, step.magnitude, ~0, QueryTriggerInteraction.Ignore))
        {
            if ((owner && hit.transform.IsChildOf(owner)) || hit.collider.GetComponentInParent<IDamageable>() != null) continue;
            Vanish(hit.point);
            return;
        }
        transform.position = from + step;
        life -= own;
        if (life <= 0) Vanish(transform.position);
    }

    void Vanish(Vector3 at)
    {
        Spent = true;
        Fx.Sparks(at, Fx.Rift, 5, 2f);
        Fx.Remove(gameObject);
    }
}

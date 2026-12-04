using UnityEngine;

// Опасный круг: сначала предупреждает, потом бьёт. Замирает вместе со временем.
public class DangerZone : MonoBehaviour
{
    public float radius, warn, damage;
    public bool Spent { get; private set; }
    TimeAffected clock;
    Transform fill;
    float total, beat;

    public static DangerZone Spawn(Vector3 position, float radius, float warn, float damage)
    {
        var go = new GameObject("DangerZone");
        go.transform.position = position;
        var zone = go.AddComponent<DangerZone>();
        zone.clock = go.AddComponent<TimeAffected>();
        zone.radius = radius;
        zone.warn = zone.total = warn;
        zone.damage = damage;
        Fx.Ring(position + Vector3.up * 0.06f, radius, Fx.Rift, warn, false);
        zone.fill = Fx.Part(go.transform, PrimitiveType.Cylinder, Vector3.up * 0.02f, new Vector3(0.1f, 0.01f, 0.1f), Fx.Mat(Fx.Rift, true)).transform;
        return zone;
    }

    void Update() => Tick(Time.deltaTime, PlayerController.Current);

    public void Tick(float dt, PlayerController player)
    {
        if (Spent) return;
        var own = clock.Step(dt);
        if (own <= 0 || (player && !player.InPlay)) return;
        warn -= own;
        // Заливка бьётся всё чаще: удар близко.
        beat += own * Mathf.Lerp(30f, 8f, Mathf.Clamp01(warn / total));
        var size = radius * 2f * Mathf.Clamp01(1f - warn / total) * (1f + 0.05f * Mathf.Sin(beat));
        fill.localScale = new Vector3(size, 0.01f, size);
        if (warn > 0) return;
        Spent = true;
        if (player)
        {
            var away = player.transform.position - transform.position;
            away.y = 0;
            if (away.magnitude <= radius) player.TakeDamage(damage);
        }
        Fx.Sparks(transform.position + Vector3.up * 0.3f, Fx.Rift, 20, 6f);
        if (Application.isPlaying)
        {
            var pillar = new GameObject("Pillar").transform;
            pillar.position = transform.position;
            Fx.Part(pillar, PrimitiveType.Cylinder, Vector3.up * 1.4f, new Vector3(radius * 1.5f, 1.4f, radius * 1.5f), Fx.Ghost);
            var fade = pillar.gameObject.AddComponent<FxFade>();
            fade.life = 0.28f;
            fade.grow = 5f;
        }
        Fx.Remove(gameObject);
    }
}

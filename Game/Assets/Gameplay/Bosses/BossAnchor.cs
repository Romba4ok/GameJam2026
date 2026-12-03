using UnityEngine;

// Якорь босса. Пока работает, лечит и защищает его. Разбить можно только остановленный.
public class BossAnchor : MonoBehaviour, IDamageable
{
    public float Health = 50f;
    public TimeAffected Clock { get; private set; }
    public bool IsDead { get; private set; }
    public bool Working => !IsDead && !Clock.Frozen;
    Transform crystal;
    float hintAt = -10f;

    public static BossAnchor Spawn(Vector3 position)
    {
        var go = new GameObject("Якорь Первого Артура");
        go.transform.position = position;
        var anchor = go.AddComponent<BossAnchor>();
        anchor.Clock = go.AddComponent<TimeAffected>();
        var shape = go.AddComponent<BoxCollider>();
        shape.center = Vector3.up * 1.2f;
        shape.size = new Vector3(0.9f, 2.4f, 0.9f);
        Fx.Part(go.transform, PrimitiveType.Cylinder, new Vector3(0, 0.15f, 0), new Vector3(0.9f, 0.15f, 0.9f), Fx.Mat(Fx.Hex("140A0C")));
        anchor.crystal = Fx.Part(go.transform, PrimitiveType.Cube, new Vector3(0, 1.4f, 0), Vector3.one * 0.6f, Fx.Mat(Fx.Rift, true)).transform;
        var light = go.AddComponent<Light>();
        light.color = Fx.Rift;
        light.range = 7;
        light.intensity = 2.5f;
        return anchor;
    }

    void Update() => Tick(Time.deltaTime);

    public void Tick(float dt)
    {
        var own = Clock.Step(dt);
        crystal.Rotate(new Vector3(40, 90, 20) * own);
    }

    public bool Hit(float damage, Vector3 point, bool bounced, BulletKind kind)
    {
        if (IsDead) return false;
        if (kind == BulletKind.Freeze) Clock.Freeze(1.5f);
        if (!Clock.Frozen)
        {
            Fx.Sparks(point, Fx.Rift, 5);
            Sounds.Play(Sfx.Armor);
            if (Time.unscaledTime - hintAt < 4f) return false;
            hintAt = Time.unscaledTime;
            GameEvents.RaiseHint("Работающий якорь неуязвим: остановите время (Q).");
            return false;
        }
        Health -= damage;
        Fx.Sparks(point, Fx.Rift, 8);
        Sounds.Play(Sfx.Hit);
        if (Health > 0) return true;
        IsDead = true;
        Fx.Sparks(transform.position + Vector3.up * 1.4f, Fx.Rift, 24, 5f);
        Sounds.Play(Sfx.Death);
        Fx.Remove(gameObject);
        return true;
    }
}

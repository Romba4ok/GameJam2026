using UnityEngine;

// Якорь босса. Пока работает, лечит и защищает его. Разбить можно только остановленный.
public class BossAnchor : MonoBehaviour, IDamageable
{
    public float Health = 50f;
    public TimeAffected Clock { get; private set; }
    public bool IsDead { get; private set; }
    public bool Working => !IsDead && !Clock.Frozen;
    Transform crystal;
    readonly Transform[] rings = new Transform[3];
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
        var model = Instantiate(GameplayConfig.Current.anchorModel, go.transform, false).transform;
        model.localScale *= 1.25f; // боевой якорь крупнее тех, что стоят в локациях
        anchor.crystal = Fx.Find(model, "TimeAnchor_Crystal");
        for (var i = 0; i < 3; i++) anchor.rings[i] = Fx.Find(model, "TimeAnchor_Ring_" + (i + 1));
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
        crystal.Rotate(0, 90 * own, 0);
        rings[0].Rotate(new Vector3(40, 0, 0) * own);
        rings[1].Rotate(new Vector3(0, 55, 20) * own);
        rings[2].Rotate(new Vector3(20, 0, -70) * own);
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

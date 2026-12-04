using UnityEngine;

// Временной якорь Первого Артура. Каждый проверяет одну освоенную способность:
//   I   — защита раскрывается на миг: остановите время, пока она открыта, и стреляйте;
//   II  — стоит на площадке, которую Первый Артур рушит: перемотайте площадку и отключите якорь вручную (E);
//   III — открыт, только пока Элеонора держит заслонку.
// Работает только текущий якорь; остальные ждут своей очереди.
public class BossAnchor : MonoBehaviour, IDamageable
{
    public const float ShieldPeriod = 3.2f, ShieldOpenTime = 0.8f;

    public int Index = 1;
    public float Health = 50f;
    public bool Active;          // очередь этого якоря
    public bool PlatformMode;    // якорь II в соборе: отключается только руками с площадки
    public TimeAffected Clock { get; private set; }
    public bool IsDead { get; private set; }
    public float ExposeLeft { get; private set; }
    Transform model, crystal, shield;
    Light light;
    Vector3 crystalSize;
    float wide = 1f, jolt, pulse;
    readonly Transform[] rings = new Transform[3];
    float cycle, hintAt = -10f;

    public bool ShieldOpen => Index == 1 ? Mathf.Repeat(cycle, ShieldPeriod) < ShieldOpenTime
        : Index == 3 ? ExposeLeft > 0
        : !PlatformMode && Clock.Frozen;

    public static BossAnchor Spawn(Vector3 position, int index)
    {
        var go = new GameObject("Якорь Первого Артура " + index);
        go.transform.position = position;
        var anchor = go.AddComponent<BossAnchor>();
        anchor.Index = index;
        anchor.Clock = go.AddComponent<TimeAffected>();
        var shape = go.AddComponent<BoxCollider>();
        shape.center = Vector3.up * 1.2f;
        shape.size = new Vector3(0.9f, 2.4f, 0.9f);
        var model = anchor.model = Instantiate(GameplayConfig.Current.anchorModel, go.transform, false).transform;
        model.localScale *= 1.25f; // боевой якорь крупнее тех, что стоят в локациях
        anchor.crystal = Fx.Find(model, "TimeAnchor_Crystal");
        anchor.crystalSize = anchor.crystal.localScale;
        for (var i = 0; i < 3; i++) anchor.rings[i] = Fx.Find(model, "TimeAnchor_Ring_" + (i + 1));
        // Защита: латунная клетка из прутьев, половины разъезжаются, когда якорь уязвим.
        anchor.shield = new GameObject("Shield").transform;
        anchor.shield.SetParent(go.transform, false);
        var brass = Fx.Look("Brass", Fx.Hex("C9A35A"));
        foreach (var side in new[] { -1, 1 })
        {
            var half = Fx.Pivot(anchor.shield, "Half", new Vector3(side * 0.42f, 1.4f, 0));
            void Bar(Vector3 at, Vector3 size) => Fx.Part(half, PrimitiveType.Cube, at, size, brass);
            for (var k = -1; k <= 1; k++) Bar(new Vector3(0, 0, k * 0.24f), new Vector3(0.055f, 1.2f, 0.055f));
            foreach (var d in new[] { -1, 1 })
            {
                foreach (var x in new[] { 0f, 0.18f, 0.34f }) Bar(new Vector3(-side * x, 0, d * 0.48f), new Vector3(0.055f, 1.2f, 0.055f));
                Bar(new Vector3(0, d * 0.62f, 0), new Vector3(0.1f, 0.08f, 1.04f));
                foreach (var y in new[] { -0.62f, 0.62f }) Bar(new Vector3(-side * 0.19f, y, d * 0.48f), new Vector3(0.44f, 0.08f, 0.08f));
            }
        }
        var light = anchor.light = go.AddComponent<Light>();
        light.color = Fx.Rift;
        light.range = 7;
        light.intensity = 2.5f;
        return anchor;
    }

    void Update() => Tick(Time.deltaTime);

    public void Tick(float dt)
    {
        var own = Clock.Step(dt);
        cycle += own;
        ExposeLeft = Mathf.Max(0, ExposeLeft - own);
        crystal.Rotate(0, 90 * own, 0);
        rings[0].Rotate(new Vector3(40, 0, 0) * own);
        rings[1].Rotate(new Vector3(0, 55, 20) * own);
        rings[2].Rotate(new Vector3(20, 0, -70) * own);
        // Клетка раздвигается плавно и по времени игрока: у якоря II её открывает как раз остановка.
        var open = ShieldOpen && Active;
        wide = open ? Mathf.MoveTowards(Mathf.Max(wide, 1.5f), 2.2f, dt * 7f) : 1f; // щель с первого кадра окна и не дольше него
        for (var i = 0; i < shield.childCount; i++) shield.GetChild(i).localPosition = new Vector3((i == 0 ? -0.42f : 0.42f) * wide, 1.4f, 0);
        pulse += own;
        jolt = Mathf.MoveTowards(jolt, 0, own * 4f);
        var beat = open ? 0.5f + 0.5f * Mathf.Sin(pulse * 11f) : 0f;
        crystal.localScale = crystalSize * (1f + 0.12f * beat + 0.3f * Mathf.Sin(jolt * 20f) * jolt);
        light.intensity = Active ? 2.5f + 1.5f * beat + 3f * jolt : 1.2f;
    }

    public void Expose(float seconds)
    {
        if (IsDead || !Active) return;
        ExposeLeft = Mathf.Max(ExposeLeft, seconds);
        Fx.Ring(transform.position + Vector3.up * 0.2f, 3f, Fx.Present, 0.6f);
    }

    public bool Hit(float damage, Vector3 point, bool bounced, BulletKind kind)
    {
        if (IsDead) return false;
        if (kind == BulletKind.Freeze) Clock.Freeze(1.5f);
        if (!Active || !ShieldOpen)
        {
            Fx.Sparks(point, Fx.Rift, 5);
            Sounds.Play(Sfx.Armor);
            Hint(!Active ? "Этот якорь пока закрыт. Сначала разбейте предыдущий."
                : Index == 1 ? "Защита закрыта. Дождитесь, когда она раскроется, и остановите время (Q)."
                : Index == 2 ? (PlatformMode ? "Пуля не берёт этот якорь. Доберитесь до площадки и отключите его (E)." : "Остановите время (Q) и стреляйте.")
                : "Ждите: Элеонора откроет заслонку, и якорь будет открыт несколько секунд.");
            return false;
        }
        Health -= damage;
        jolt = 1f;
        Fx.Sparks(point, Fx.Rift, 8);
        Sounds.Play(Sfx.Hit);
        if (Health <= 0) Destroy();
        return true;
    }

    // Отключение руками (якорь II с площадки).
    public bool Disable()
    {
        if (IsDead || !Active) return false;
        Destroy();
        return true;
    }

    void Hint(string text)
    {
        if (Time.unscaledTime - hintAt < 4f) return;
        hintAt = Time.unscaledTime;
        GameEvents.RaiseHint(text);
    }

    void Destroy()
    {
        IsDead = true;
        Active = false;
        Fx.Sparks(transform.position + Vector3.up * 1.4f, Fx.Rift, 24, 5f);
        Sounds.Play(Sfx.Death);
        GameEvents.RaiseAnchorDestroyed(Index);
        Shatter();
        Fx.Remove(gameObject);
    }

    // Кольца, кристалл и створки клетки разлетаются, основание оседает.
    void Shatter()
    {
        var remains = Remains.Take(gameObject, model);
        remains.Life = 2.8f;
        remains.Fling(crystal, new Vector3(0.6f, 4f, -0.8f));
        for (var i = 0; i < 3; i++) remains.Fling(rings[i], Quaternion.Euler(0, i * 120f + 40f, 0) * new Vector3(0, 3f, 2.2f));
        for (var i = shield.childCount - 1; i >= 0; i--) remains.Fling(shield.GetChild(i), new Vector3(i * 4f - 2f, 2f, 0));
    }
}

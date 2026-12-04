using UnityEngine;

// Часовой: броня, ядро открывается по кругу. Остановленное время держит ядро открытым.
public class Clockwork : Enemy
{
    public const float Closed = 3.2f, Open = 1.8f;
    float cycle;
    GameObject shutter;
    Transform model, gear;
    float spin;
    Light glow;

    public bool CoreOpen => cycle % (Closed + Open) >= Closed;
    protected override bool Vulnerable => CoreOpen;
    protected override string Deflect => "Броня: пули отскакивают, трость пробивает вполсилы. В полную силу — по открытому ядру (Q удержит его).";
    protected override float CaneThrough => 0.5f;

    protected override void Configure()
    {
        Title = "Часовой";
        MaxHealth = 90f;
        Speed = 1.6f;
        Damage = 18f;
        Range = 2.1f;
        Windup = 0.8f;
        Rest = 1.5f;
        Fragments = 3;
        height = 2.2f;
        radius = 0.55f;
        color = Fx.Hex("A8864A");
    }

    protected override void Build()
    {
        model = Model(GameplayConfig.Current.clockworkModel);
        gear = Fx.Find(model, "Gear");
        shutter = Fx.Find(model, "Shutter").gameObject;
        glow = new GameObject("Core light").AddComponent<Light>();
        glow.transform.SetParent(Fx.Find(model, "Light_Magic"), false);
        glow.color = Fx.Past;
        glow.range = 3f;
        Reveal();
    }

    void Reveal()
    {
        // Ядро горит всегда и видно сквозь крест в заслонке; открытое светит заметно ярче.
        shutter.SetActive(!CoreOpen);
        glow.intensity = CoreOpen ? 2.5f : 0.6f;
    }

    protected override void Advance(float own)
    {
        cycle += own;
        Reveal();
    }

    // Ходьба и замах — из клипов художника, шестерня на спине крутится поверх них.
    protected override void Pose(float own, float moved)
    {
        var c = GameplayConfig.Current;
        Act(model, null, c.clockworkWalk, c.clockworkAttack, 20f / 24f, 1.33f, own, moved);
        gear.localRotation *= Quaternion.Euler(0, 0, spin += own * 90f);
    }

    protected override void Show() { } // наклон в замахе уже есть в клипе
}

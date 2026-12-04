using UnityEngine;

// Часовой: броня, ядро открывается по кругу. Остановленное время держит ядро открытым.
public class Clockwork : Enemy
{
    public const float Closed = 3.2f, Open = 1.8f;
    float cycle;
    GameObject core, shutter;
    Transform gear;

    public bool CoreOpen => cycle % (Closed + Open) >= Closed;
    protected override bool Vulnerable => CoreOpen;
    protected override string Deflect => "Броня. Ждите, пока откроется ядро; остановка времени (Q) удержит его открытым.";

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
        var model = Model(GameplayConfig.Current.clockworkModel);
        gear = Fx.Find(model, "Gear");
        core = Fx.Find(model, "Core").gameObject;
        shutter = Fx.Find(model, "Shutter").gameObject;
        Reveal();
    }

    void Reveal()
    {
        core.SetActive(CoreOpen);
        shutter.SetActive(!CoreOpen);
    }

    protected override void Advance(float own)
    {
        cycle += own;
        Reveal();
        gear.localRotation *= Quaternion.Euler(0, 0, own * 90f);
    }
}

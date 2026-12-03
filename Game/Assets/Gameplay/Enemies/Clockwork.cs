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
        var brass = Fx.Mat(color);
        var iron = Fx.Mat(Fx.Hex("33363B"));
        Part(PrimitiveType.Cube, new Vector3(0, 1.25f, 0), new Vector3(0.95f, 1.05f, 0.6f), brass);
        Part(PrimitiveType.Cylinder, new Vector3(0, 1.98f, 0), new Vector3(0.45f, 0.18f, 0.45f), iron);
        foreach (var side in new[] { -1, 1 })
        {
            Part(PrimitiveType.Cube, new Vector3(side * 0.66f, 1.15f, 0), new Vector3(0.24f, 1.05f, 0.3f), iron);
            Part(PrimitiveType.Cube, new Vector3(side * 0.24f, 0.36f, 0), new Vector3(0.26f, 0.72f, 0.3f), iron);
        }
        gear = Fx.Pivot(visual, "Gear", new Vector3(0, 1.35f, -0.36f));
        for (var i = 0; i < 4; i++)
            Fx.Part(gear, PrimitiveType.Cube, Vector3.zero, new Vector3(0.7f, 0.12f, 0.08f), iron).transform.localRotation = Quaternion.Euler(0, 0, i * 45);
        core = Part(PrimitiveType.Sphere, new Vector3(0, 1.3f, 0.3f), Vector3.one * 0.34f, Fx.Mat(Fx.Past, true), "Core");
        shutter = Part(PrimitiveType.Cube, new Vector3(0, 1.3f, 0.36f), new Vector3(0.46f, 0.46f, 0.12f), iron, "Shutter");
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

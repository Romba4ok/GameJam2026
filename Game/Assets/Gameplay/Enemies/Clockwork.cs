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
        var brass = Fx.Look("Brass", color);
        var iron = Fx.Look("Iron", Fx.Hex("8A8F96"));
        Shapes.Make(visual, "Chest", Shapes.Box(new Vector3(0.95f, 0.82f, 0.62f), 0.13f), brass, new Vector3(0, 1.36f, 0));
        Shapes.Make(visual, "Waist", Shapes.Lathe(14, new Vector2(0.3f, 0.72f), new Vector2(0.24f, 0.86f), new Vector2(0.34f, 0.98f)), iron, Vector3.zero);
        Shapes.Make(visual, "Helmet", Shapes.Lathe(16, new Vector2(0.24f, 1.76f), new Vector2(0.25f, 1.98f), new Vector2(0.18f, 2.13f), new Vector2(0.05f, 2.18f), new Vector2(0, 2.18f)), iron, Vector3.zero);
        Shapes.Make(visual, "Visor", Shapes.Box(new Vector3(0.28f, 0.055f, 0.05f)), Fx.Mat(Fx.Present, true), new Vector3(0, 1.95f, 0.235f));
        foreach (var side in new[] { -1, 1 })
        {
            Part(PrimitiveType.Sphere, new Vector3(side * 0.6f, 1.66f, 0), new Vector3(0.42f, 0.34f, 0.44f), brass);
            Shapes.Make(visual, "Arm", Shapes.Lathe(10, new Vector2(0.15f, 0.62f), new Vector2(0.16f, 1.05f), new Vector2(0.09f, 1.12f), new Vector2(0.11f, 1.62f)), iron, new Vector3(side * 0.66f, 0, 0));
            Shapes.Make(visual, "Fist", Shapes.Box(new Vector3(0.28f, 0.24f, 0.3f), 0.07f), brass, new Vector3(side * 0.66f, 0.56f, 0.02f));
            Shapes.Make(visual, "Leg", Shapes.Lathe(10, new Vector2(0.15f, 0.08f), new Vector2(0.1f, 0.4f), new Vector2(0.15f, 0.46f), new Vector2(0.12f, 0.78f)), iron, new Vector3(side * 0.23f, 0, 0));
            Shapes.Make(visual, "Foot", Shapes.Box(new Vector3(0.28f, 0.13f, 0.42f), 0.05f), brass, new Vector3(side * 0.23f, 0.07f, 0.05f));
            for (var i = 0; i < 4; i++)
                Part(PrimitiveType.Sphere, new Vector3(side * 0.4f, 1.06f + i * 0.2f, 0.3f), Vector3.one * 0.045f, iron);
            Shapes.Make(visual, "Pipe", Shapes.Lathe(8, new Vector2(0.05f, 1.55f), new Vector2(0.05f, 2.05f), new Vector2(0.07f, 2.07f)), iron, new Vector3(side * 0.27f, 0, -0.33f));
        }
        gear = Fx.Pivot(visual, "Gear", new Vector3(0, 1.35f, -0.36f));
        Shapes.Make(gear, "Rim", Shapes.Lathe(18, new Vector2(0.26f, -0.03f), new Vector2(0.3f, -0.03f), new Vector2(0.3f, 0.03f), new Vector2(0.26f, 0.03f)), brass, Vector3.zero, Quaternion.Euler(90, 0, 0));
        for (var i = 0; i < 4; i++)
            Fx.Part(gear, PrimitiveType.Cube, Vector3.zero, new Vector3(0.72f, 0.09f, 0.06f), iron).transform.localRotation = Quaternion.Euler(0, 0, i * 45);
        core = Part(PrimitiveType.Sphere, new Vector3(0, 1.33f, 0.31f), Vector3.one * 0.3f, Fx.Mat(Fx.Past, true), "Core");
        shutter = Part(PrimitiveType.Cube, new Vector3(0, 1.33f, 0.36f), new Vector3(0.44f, 0.44f, 0.1f), iron, "Shutter");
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

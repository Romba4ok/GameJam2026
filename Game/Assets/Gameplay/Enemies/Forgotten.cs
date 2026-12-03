using UnityEngine;

// Забытый: то и дело растворяется. В остановленном времени виден и уязвим.
public class Forgotten : Enemy
{
    public const float Seen = 3f, Gone = 2.5f;
    float cycle;

    public bool Visible => Clock.Frozen || cycle % (Seen + Gone) < Seen;
    protected override bool Vulnerable => Visible;
    protected override string Deflect => "Забытый растворён в воздухе: остановите время (Q).";

    protected override void Configure()
    {
        Title = "Забытый";
        MaxHealth = 70f;
        Speed = 2.8f;
        Damage = 10f;
        color = Fx.Past;
    }

    protected override void Build()
    {
        var mist = Fx.Ghost ? Fx.Ghost : Fx.Mat(Fx.Past);
        Shapes.Make(visual, "Robe", Shapes.Lathe(18, new Vector2(0.02f, 0.12f), new Vector2(0.4f, 0.35f), new Vector2(0.24f, 0.9f), new Vector2(0.33f, 1.55f), new Vector2(0.2f, 1.8f), new Vector2(0, 1.84f)), mist, Vector3.zero);
        Part(PrimitiveType.Sphere, new Vector3(0, 2.02f, 0), new Vector3(0.32f, 0.38f, 0.33f), mist);
        Shapes.Make(visual, "Hood", Shapes.Lathe(16, new Vector2(0.25f, 1.9f), new Vector2(0.22f, 2.15f), new Vector2(0, 2.34f)), mist, new Vector3(0, 0, -0.05f));
        foreach (var side in new[] { -1, 1 })
        {
            Part(PrimitiveType.Sphere, new Vector3(side * 0.08f, 2.05f, 0.155f), Vector3.one * 0.055f, Fx.Mat(Fx.Future, true));
            Shapes.Make(visual, "Arm", Shapes.Lathe(10, new Vector2(0.02f, 0.75f), new Vector2(0.09f, 1.15f), new Vector2(0.05f, 1.65f)), mist, new Vector3(side * 0.4f, 0, 0.08f), Quaternion.Euler(-6, 0, 0));
        }
    }

    protected override void Advance(float own) => cycle += own;

    // Растворившийся не может ударить.
    protected override void Strike(PlayerController player)
    {
        if (Visible) base.Strike(player);
    }

    protected override void Show()
    {
        base.Show();
        visual.gameObject.SetActive(Visible);
        visual.localPosition = Vector3.up * (0.12f + Mathf.Sin(cycle * 2f) * 0.08f);
    }
}

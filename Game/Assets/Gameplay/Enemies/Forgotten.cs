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
        Part(PrimitiveType.Capsule, new Vector3(0, 1.15f, 0), new Vector3(0.65f, 0.75f, 0.5f), mist);
        Part(PrimitiveType.Sphere, new Vector3(0, 2.02f, 0), Vector3.one * 0.38f, mist);
        Part(PrimitiveType.Cylinder, new Vector3(0, 0.35f, 0), new Vector3(0.35f, 0.3f, 0.35f), mist);
        foreach (var side in new[] { -1, 1 })
            Part(PrimitiveType.Sphere, new Vector3(side * 0.09f, 2.06f, 0.17f), Vector3.one * 0.07f, Fx.Mat(Fx.Future, true));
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

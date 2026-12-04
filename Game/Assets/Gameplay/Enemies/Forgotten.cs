using UnityEngine;

// Забытый: то и дело растворяется. В остановленном времени виден и уязвим.
public class Forgotten : Enemy
{
    public const float Seen = 3f, Gone = 2.5f;
    float cycle;
    Transform memories;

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

    protected override void Build() => memories = Fx.Find(Model(GameplayConfig.Current.forgottenModel), "Memories");

    protected override void Advance(float own)
    {
        cycle += own;
        memories.Rotate(0, own * 30f, 0, Space.Self);
    }

    // Растворившийся не может ударить.
    protected override void Strike(PlayerController player)
    {
        if (Visible) base.Strike(player);
    }

    protected override void Show()
    {
        base.Show();
        visual.gameObject.SetActive(Visible);
        visual.localPosition = Vector3.up * (0.22f + Mathf.Sin(cycle * 2f) * 0.08f);
    }
}

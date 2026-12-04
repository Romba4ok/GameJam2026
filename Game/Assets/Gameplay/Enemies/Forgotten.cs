using System.Linq;
using UnityEngine;

// Забытый: то и дело растворяется. В остановленном времени виден и уязвим.
public class Forgotten : Enemy
{
    public const float Seen = 3f, Gone = 2.5f;
    float cycle, shown = 1f;
    Transform memories, armLeft, armRight, cloak;
    Quaternion restLeft, restRight, restCloak;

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
        var model = Model(GameplayConfig.Current.forgottenModel);
        memories = Fx.Find(model, "Memories");
        armLeft = Fx.Find(model, "Arm_L");
        armRight = Fx.Find(model, "Arm_R");
        cloak = Fx.Find(model, "Cloak");
        restLeft = armLeft.localRotation;
        restRight = armRight.localRotation;
        restCloak = cloak.localRotation;
    }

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

    // Позы из tools/blender/forgotten_anim.py (в FBX клипов нет): подъём, выпад, затем пары «наклон, крен»
    // для всего тела, левой руки, правой руки и балахона.
    static readonly float[] Wind = { 0.39f, -0.1f, -12, 0, -145, -28, -145, 28, -6, 0 };
    static readonly float[] Claws = { 0.3f, 0.4f, 24, 0, -55, 12, -55, -12, 18, 0 };

    static float[] Float(float t) => new[]
    {
        0.25f + 0.06f * Mathf.Sin(2 * t), 0, 7 + 1.5f * Mathf.Sin(2 * t), 3 * Mathf.Sin(t),
        -8 - 16 * Mathf.Sin(t), -4 - 2 * Mathf.Cos(t), -8 + 16 * Mathf.Sin(t), 4 + 2 * Mathf.Cos(t),
        8 + 3 * Mathf.Sin(2 * t + 1), -2 * Mathf.Sin(t),
    };

    static float[] Blend(float[] a, float[] b, float t) => a.Select((v, i) => Mathf.Lerp(v, b[i], Mathf.SmoothStep(0, 1, t))).ToArray();

    protected override void Pose(float own, float moved)
    {
        var rest = Float(0);
        // Кадры художника: замах 0–14, выпад 14–19 (удар в конце замаха игры), возврат 19–36.
        var f = Current == State.Attack ? stateTime / Windup * 19f : Current == State.Recover ? 19f + stateTime * 24f : 36f;
        var p = f >= 36f ? Float(cycle * Mathf.PI) : f < 14 ? Blend(rest, Wind, f / 14) : f < 19 ? Blend(Wind, Claws, (f - 14) / 5) : Blend(Claws, rest, (f - 19) / 17);
        visual.localPosition = new Vector3(0, p[0], p[1]);
        visual.localRotation = Quaternion.Euler(p[2], 0, p[3]);
        Turn(armLeft, restLeft, p[4], p[5]);
        Turn(armRight, restRight, p[6], p[7]);
        Turn(cloak, restCloak, p[8], p[9]);
    }

    // Повороты заданы в осях модели, а не самой части.
    void Turn(Transform part, Quaternion rest, float pitch, float roll) =>
        part.localRotation = Quaternion.Inverse(part.parent.rotation) * visual.rotation * Quaternion.Euler(pitch, 0, roll)
            * Quaternion.Inverse(visual.rotation) * part.parent.rotation * rest;

    // Растворяется, вытягиваясь вверх струйкой, и так же проявляется.
    protected override void Show() => Fade(Time.deltaTime * (Clock.Frozen ? 1f : Clock.Scale));

    public void Fade(float dt)
    {
        shown = Mathf.MoveTowards(shown, Visible ? 1f : 0f, dt * 3f);
        visual.gameObject.SetActive(shown > 0.01f);
        var ripple = Mathf.Sin(shown * 22f) * 0.08f * (1f - shown);
        visual.localScale = new Vector3(Mathf.Lerp(0.08f, 1f, shown) + ripple, Mathf.Lerp(1.45f, 1f, shown), Mathf.Lerp(0.08f, 1f, shown) - ripple);
    }

    // Вытягивается вверх и тает, воспоминания разлетаются.
    protected override void Fall(Remains remains)
    {
        var body = remains.Body;
        visual.gameObject.SetActive(true);
        Scatter(remains, 2.4f, "Memory_");
        remains.Life = 2f;
        remains.Pose = age =>
        {
            var k = Mathf.SmoothStep(0, 1, age / 1.2f);
            body.localScale = new Vector3(1f - 0.97f * k, 1f + 0.9f * k, 1f - 0.97f * k);
            body.localPosition = Vector3.up * (0.9f * k);
            body.localRotation = Quaternion.Euler(0, 260f * k, 0);
        };
    }
}

using UnityEngine;

// Часовой: броня, ядро открывается по кругу. Остановленное время держит ядро открытым.
public class Clockwork : Enemy
{
    public const float Closed = 3.2f, Open = 1.8f;
    float cycle;
    Transform shutter, model, gear;
    Vector3 shutterAt, shutterSize;
    float spin, open, tick;
    Light glow;

    public bool CoreOpen => cycle % (Closed + Open) >= Closed;

    // Насколько видно ядро: в первый же кадр окна заслонка щёлкает почти наполовину (под Q так и застывает),
    // а в первый кадр после окна уже закрыта.
    public float Gap
    {
        get
        {
            var inside = cycle % (Closed + Open) - Closed;
            return inside < 0 ? 0 : Mathf.Lerp(0.45f, 1f, Mathf.Min(inside, Open - inside) / 0.2f);
        }
    }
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
        shutter = Fx.Find(model, "Shutter");
        shutterAt = shutter.localPosition;
        shutterSize = shutter.localScale;
        glow = new GameObject("Core light").AddComponent<Light>();
        glow.transform.SetParent(Fx.Find(model, "Light_Magic"), false);
        glow.color = Fx.Past;
        glow.range = 3f;
        Reveal();
    }

    void Reveal()
    {
        // Ядро горит всегда и видно сквозь крест в заслонке; открытое светит заметно ярче.
        glow.intensity = Mathf.Lerp(0.6f, 2.5f, open);
        // Заслонка уезжает вверх и убирается в корпус, а не пропадает.
        shutter.gameObject.SetActive(open < 0.97f);
        shutter.localPosition = shutterAt;
        shutter.position += transform.up * (0.34f * open);
        shutter.localScale = shutterSize * (1f - 0.75f * open);
    }

    protected override void Advance(float own)
    {
        cycle += own;
        var shut = open <= 0;
        open = Gap;
        var near = PlayerController.Current && (PlayerController.Current.transform.position - transform.position).sqrMagnitude < 144f;
        if (shut && open > 0 && near) Sounds.Play(Sfx.Metal); // щелчок заслонки: ядро открылось
        Reveal();
    }

    // Ходьба и замах — из клипов художника, шестерня на спине крутится поверх них.
    protected override void Pose(float own, float moved)
    {
        var c = GameplayConfig.Current;
        Act(model, null, c.clockworkWalk, c.clockworkAttack, 20f / 24f, 1.33f, own, moved);
        gear.localRotation *= Quaternion.Euler(0, 0, spin += own * 90f);
        Reveal();
        // На посту тикает: корпус поворачивается рывками, как секундная стрелка.
        var still = moved <= 0.0001f && Current != State.Attack && Current != State.Recover;
        tick += own;
        var want = still ? ((int)tick % 4 == 1 ? 7f : (int)tick % 4 == 3 ? -7f : 0f) : 0f;
        visual.localRotation = Quaternion.RotateTowards(visual.localRotation, Quaternion.Euler(0, want, 0), own * 120f);
    }

    // Замирает, а потом заваливается набок; руки, шестерня и заслонка разлетаются.
    protected override void Fall(Remains remains)
    {
        var body = remains.Body;
        remains.Life = 3.4f;
        var stood = body.localPosition;
        remains.Pose = age =>
        {
            var sag = Mathf.SmoothStep(0, 1, age / 0.45f); // сначала корпус оседает под своим весом
            var down = Mathf.Pow(Mathf.Clamp01((age - 0.5f) / 0.7f), 2f);
            body.localPosition = stood + Vector3.down * (0.16f * sag * (1f - down));
            body.localRotation = Quaternion.Euler(7f * sag * (1f - down), 0, 82f * down);
        };
        Scatter(remains, 3f, "Arm_", "Gear", "Shutter");
    }

    protected override void Show() { } // наклон в замахе уже есть в клипе
}

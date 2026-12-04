using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Первый Артур. Обычные пули его не берут: он держится вне времени тремя якорями.
// Бой — это якоря по очереди (см. BossAnchor). Между ними он стреляет, замедляет и ставит опасные зоны.
// Разбит последний якорь — машина затихает, бой окончен (победа отправляется один раз).
public class Doppelganger : Enemy
{
    public const float EleanorPeriod = 9f, EleanorHold = 5f;
    public static Doppelganger Active;

    public readonly List<BossAnchor> Anchors = new List<BossAnchor>();
    public int Destroyed => Anchors.Count(a => !a || a.IsDead);
    public int Phase => Mathf.Min(3, Destroyed + 1);
    public bool Shielded => Destroyed < 3;
    public float EleanorWait { get; private set; } = 3f;

    float shot = 2f, pulse = 6f, zone = 2.5f, dodge, strafe = 1f;

    protected override void Configure()
    {
        Active = this;
        Title = "Первый Артур";
        MaxHealth = 400f;
        Speed = 2.6f;
        Sight = 45f;
        Fragments = 0;
        height = 2.2f;
        radius = 0.5f;
        color = Fx.Hex("752E35");
    }

    protected override void Build()
    {
        var gold = Fx.Mat(Fx.Present, true);
        var dark = Fx.Look("Cloth", Fx.Hex("1C1013"));
        var look = new Figure.Look
        {
            coat = Fx.Look("Cloth", Fx.Hex("8A323C")), trousers = dark, leather = Fx.Look("Leather", Fx.Hex("3C2420")),
            skin = Fx.Mat(Fx.Hex("8A7A78")), hair = dark, metal = Fx.Look("Brass", Fx.Hex("E0B870")), hat = true,
        };
        var body = Fx.Pivot(visual, "Body", Vector3.zero);
        body.localScale = Vector3.one * 1.12f;
        Figure.Torso(body, look);
        Figure.Head(body, look);
        foreach (var side in new[] { -1, 1 })
        {
            Figure.Leg(Fx.Pivot(body, "Leg", new Vector3(side * 0.12f, 0.8f, 0)), look);
            var arm = Fx.Pivot(body, "Arm", new Vector3(side * 0.34f, 1.38f, 0));
            arm.localRotation = Quaternion.Euler(side > 0 ? -80 : -6, 0, side * 5);
            Figure.Arm(arm, look);
            if (side > 0) Shapes.Make(arm, "Pistol", Shapes.Box(new Vector3(0.07f, 0.34f, 0.09f), 0.02f), dark, new Vector3(0, -0.74f, 0.03f));
        }
        Shapes.Make(body, "Tail", Shapes.Folds(0.6f, 0.85f, 3, 0.05f), look.coat, new Vector3(0, 0.92f, -0.26f), Quaternion.Euler(16, 0, 5));
        // Шестерни, вросшие в тело
        for (var g = 0; g < 2; g++)
        {
            var gear = Fx.Pivot(visual, "Gear", new Vector3(g == 0 ? -0.38f : 0.1f, g == 0 ? 1.68f : 1.2f, g == 0 ? 0.08f : 0.27f));
            for (var i = 0; i < 4; i++)
                Fx.Part(gear, PrimitiveType.Cube, Vector3.zero, new Vector3(0.34f - g * 0.1f, 0.055f, 0.05f), gold).transform.localRotation = Quaternion.Euler(0, 0, i * 45);
            gear.gameObject.AddComponent<Spinner>().speed = new Vector3(0, 0, g == 0 ? 40 : -70);
        }
        var glow = new GameObject("Rift").AddComponent<Light>();
        glow.transform.SetParent(visual, false);
        glow.transform.localPosition = Vector3.up * 1.4f;
        glow.color = Fx.Rift;
        glow.range = 6;
        glow.intensity = 1.5f;
    }

    // Якоря ставятся при появлении: в точках сцены BossAnchor1..3 или вокруг босса (тестовая арена).
    void PlaceAnchors()
    {
        if (Anchors.Count > 0) return;
        var platform = GameObject.Find("BossPlatform") != null;
        var defaults = new[] { new Vector3(-6, 0, 2), new Vector3(6, 0, 2), new Vector3(0, 0, 6) };
        for (var i = 1; i <= 3; i++)
        {
            var marker = GameObject.Find("BossAnchor" + i);
            var at = marker ? marker.transform.position : Home + defaults[i - 1];
            var anchor = BossAnchor.Spawn(at, i);
            anchor.PlatformMode = i == 2 && platform;
            Anchors.Add(anchor);
        }
        Anchors[0].Active = true;
        GameEvents.AnchorDestroyed += OnAnchor;
    }

    void OnDestroy() => GameEvents.AnchorDestroyed -= OnAnchor;

    void OnAnchor(int index)
    {
        if (index < 1 || index > Anchors.Count || IsDead) return;
        if (index < Anchors.Count && Anchors[index]) Anchors[index].Active = true;
        Fx.Ring(Home + Vector3.up * 0.2f, 9f, Fx.Rift, 1f);
        Sounds.Play(Sfx.Boss);
        if (index == 1) GameEvents.RaiseHint("Первый Артур рушит площадку второго якоря! Перемотайте её (E у обломков).");
        if (index == 2) { EleanorWait = 2f; GameEvents.RaiseHint("Элеонора бросается к заслонке третьего якоря!"); }
        if (index == 3) Defeat();
    }

    void Defeat()
    {
        if (IsDead) return;
        Die();
    }

    protected override void Advance(float own)
    {
        PlaceAnchors();
        dodge -= own;
        // Элеонора держит заслонку: третий якорь открыт на несколько секунд, потом попытка повторяется.
        if (Anchors.Count == 3 && Anchors[2] && Anchors[2].Active && (EleanorWait -= own) <= 0)
        {
            EleanorWait = EleanorPeriod;
            Anchors[2].Expose(EleanorHold);
            GameEvents.RaiseHint("Элеонора держит заслонку! Третий якорь открыт — стреляйте!");
        }
    }

    protected override void Think(float dt, PlayerController player)
    {
        if (!Sees(player)) { MoveTo(player.transform.position, Speed, dt); return; }
        var to = Flat(player.transform.position - transform.position);
        var distance = to.magnitude;
        var side = Vector3.Cross(Vector3.up, to.normalized) * strafe;
        if (distance > 11f) MoveTo(player.transform.position, Speed, dt);
        else if (!MoveTo(transform.position + (distance < 5f ? -to.normalized + side : side), Speed * 0.8f, dt)) strafe = -strafe;
        Face(to);

        if ((shot -= dt) <= 0)
        {
            shot = Phase == 1 ? 1.9f : 2.4f;
            var from = transform.position + Vector3.up * 1.4f;
            Projectile.Spawn(from, (player.transform.position + Vector3.up * 1.1f - from).normalized * 13f, 12f, transform);
            Sounds.Play(Sfx.Shot);
        }
        if (Phase == 1 && (pulse -= dt) <= 0)
        {
            pulse = 9f;
            Fx.Ring(transform.position + Vector3.up * 0.2f, 12f, Fx.Rift, 0.8f);
            Sounds.Play(Sfx.Slow);
            if (distance < 12f) player.ApplySlow(2.5f);
        }
        if (Phase >= 2 && (zone -= dt) <= 0)
        {
            zone = 3.5f;
            DangerZone.Spawn(Flat(player.transform.position) + Vector3.up * transform.position.y, 2.2f, 1.3f, 18f);
        }
    }

    public override bool Hit(float damage, Vector3 point, bool bounced, BulletKind kind)
    {
        if (IsDead) return false;
        if (kind == BulletKind.Slow) Clock.Slow(3f);
        else if (kind == BulletKind.Freeze) Clock.Freeze(1.5f);
        Refuse(point);
        if (!IsDead && dodge <= 0 && !Clock.Frozen)
        {
            // Уклонение: шаг в сторону от следующей пули.
            var step = transform.right * (Random.value < 0.5f ? -1 : 1);
            if (!Blocked(step, 2f))
            {
                Fx.Echo(transform, transform.position, 0.4f);
                transform.position += step * 2f;
                dodge = 2.5f;
            }
        }
        return false;
    }

    protected override string Deflect => "Пули проходят сквозь него: он держится вне времени. Разбейте три временных якоря.";

    protected override void Reward()
    {
        if (PlayerController.Current) PlayerController.Current.RestoreTime(EnergyReward);
        GameEvents.RaiseBossDefeated(Id);
    }
}

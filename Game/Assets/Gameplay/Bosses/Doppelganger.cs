using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Первый Артур. Фаза 1: стреляет, уклоняется, замедляет. Фаза 2: лечится от временных якорей,
// и пока они целы, неуязвим. Якоря бьются только в остановленном времени.
public class Doppelganger : Enemy
{
    public const float AnchorHeal = 5f, HealCap = 0.7f;
    public static Doppelganger Active;

    public int Phase { get; private set; } = 1;
    public readonly List<BossAnchor> Anchors = new List<BossAnchor>();
    public bool Shielded => Anchors.Any(a => a && !a.IsDead);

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

    protected override void Advance(float own)
    {
        dodge -= own;
        var active = Anchors.Count(a => a && a.Working);
        if (active > 0) Health = Mathf.Max(Health, Mathf.Min(MaxHealth * HealCap, Health + AnchorHeal * active * own));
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
            shot = Phase == 1 ? 1.7f : 2.2f;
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
        if (Phase == 2 && (zone -= dt) <= 0)
        {
            zone = 3.5f;
            DangerZone.Spawn(Flat(player.transform.position) + Vector3.up * transform.position.y, 2.2f, 1.3f, 18f);
        }
    }

    public override bool Hit(float damage, Vector3 point, bool bounced, BulletKind kind)
    {
        if (IsDead) return false;
        if (Shielded)
        {
            Refuse(point);
            return false;
        }
        // Одним ударом через фазу не перескочить.
        if (Phase == 1) damage = Mathf.Min(damage, Health - MaxHealth / 2);
        if (!base.Hit(damage, point, bounced, kind)) return false;
        if (Phase == 1 && !IsDead && Health <= MaxHealth / 2) SecondPhase();
        else if (!IsDead && dodge <= 0 && !Clock.Frozen)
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
        return true;
    }

    protected override string Deflect => "Якоря держат его вне времени. Остановите время (Q) и разбейте оба якоря.";

    void SecondPhase()
    {
        Phase = 2;
        var centre = Home; // фиксированные места: якоря не окажутся внутри стен и колонн
        foreach (var x in new[] { -4.5f, 4.5f })
            Anchors.Add(BossAnchor.Spawn(new Vector3(centre.x + x, centre.y, centre.z)));
        Fx.Ring(centre + Vector3.up * 0.2f, 9f, Fx.Rift, 1f);
        Sounds.Play(Sfx.Boss);
        GameEvents.RaiseHint("Первый Артур тянется к временным якорям!");
    }

    protected override void Reward()
    {
        if (PlayerController.Current) PlayerController.Current.RestoreTime(EnergyReward);
        GameEvents.RaiseBossDefeated(Id);
    }
}

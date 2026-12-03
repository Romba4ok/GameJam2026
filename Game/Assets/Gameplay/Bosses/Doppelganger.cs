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
        var coat = Fx.Mat(color);
        var dark = Fx.Mat(Fx.Hex("140A0C"));
        var gold = Fx.Mat(Fx.Present, true);
        Part(PrimitiveType.Capsule, new Vector3(0, 1.15f, 0), new Vector3(0.7f, 0.7f, 0.5f), coat);
        Part(PrimitiveType.Cube, new Vector3(0, 0.62f, -0.22f), new Vector3(0.75f, 0.85f, 0.08f), coat).transform.localRotation = Quaternion.Euler(14, 0, 6);
        Part(PrimitiveType.Sphere, new Vector3(0, 1.95f, 0), Vector3.one * 0.34f, Fx.Mat(Fx.Hex("8A7A78")));
        Part(PrimitiveType.Cylinder, new Vector3(0, 2.1f, 0), new Vector3(0.68f, 0.02f, 0.68f), dark).transform.localRotation = Quaternion.Euler(0, 0, 8);
        Part(PrimitiveType.Cylinder, new Vector3(-0.03f, 2.24f, 0), new Vector3(0.36f, 0.13f, 0.36f), dark).transform.localRotation = Quaternion.Euler(0, 0, 8);
        Part(PrimitiveType.Cube, new Vector3(0.45f, 1.3f, 0.3f), new Vector3(0.1f, 0.12f, 0.45f), dark);
        // Шестерни, вросшие в тело
        for (var g = 0; g < 2; g++)
        {
            var gear = Fx.Pivot(visual, "Gear", new Vector3(g == 0 ? -0.42f : 0.1f, g == 0 ? 1.55f : 1.1f, g == 0 ? 0.05f : 0.28f));
            for (var i = 0; i < 4; i++)
                Fx.Part(gear, PrimitiveType.Cube, Vector3.zero, new Vector3(0.36f - g * 0.1f, 0.07f, 0.06f), gold).transform.localRotation = Quaternion.Euler(0, 0, i * 45);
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

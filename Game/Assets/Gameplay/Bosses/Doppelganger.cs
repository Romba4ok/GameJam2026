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
    public float Ready => Mathf.Clamp01(1f - shot / 0.45f); // последние 0,45 с перед выстрелом: ствол разгорается
    Light muzzle;
    Transform ember;

    const float TurnSpeed = 420f, SlideTime = 0.25f;

    float shot = 2f, pulse = 6f, zone = 2.5f, dodge, strafe = 1f, flip, slide, stride;
    bool closing, backing;
    Vector3 slideStep, walked;
    Transform legLeft, legRight, gunArm, freeArm;
    float breath, recoil, stagger, roll, aim = -80f;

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
        var model = Model(GameplayConfig.Current.bossModel);
        gunArm = Fx.Find(model, "Arm_R");
        freeArm = Fx.Find(model, "Arm_L");
        legLeft = Fx.Find(model, "Leg_L");
        legRight = Fx.Find(model, "Leg_R");
        walked = transform.position;
        gunArm.localRotation = Quaternion.Euler(-80, 0, 5);
        freeArm.localRotation = Quaternion.Euler(-6, 0, -5);
        // Тот же револьвер, что у Артура, в той же кисти.
        var gun = Instantiate(GameplayConfig.Current.revolverModel, gunArm, false).transform;
        gun.localPosition = new Vector3(0, -0.6f, 0.02f);
        gun.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        gun.localScale *= 1.4f;
        muzzle = new GameObject("Muzzle warning").AddComponent<Light>();
        muzzle.transform.SetParent(gunArm, false);
        muzzle.transform.localPosition = new Vector3(0, -0.95f, 0.02f);
        muzzle.color = Fx.Hex("FF7A45");
        muzzle.range = 2.6f;
        muzzle.intensity = 0;
        ember = Fx.Part(muzzle.transform, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Fx.Mat(Fx.Hex("FF8A4A"), true), "Ember").transform;
        // Шестерни, вросшие в тело.
        Fx.Find(model, "Gear_1").gameObject.AddComponent<Spinner>().speed = new Vector3(0, 0, 40);
        Fx.Find(model, "Gear_2").gameObject.AddComponent<Spinner>().speed = new Vector3(0, 0, -70);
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
        stagger = 1f;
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
        breath += own;
        recoil = Mathf.MoveTowards(recoil, 0, own * 4f);
        stagger = Mathf.MoveTowards(stagger, 0, own * 0.8f);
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
        var facing = transform.rotation;
        flip -= dt;
        if (slide > 0)
        {
            // Уклонение: быстрый скользящий шаг вместо мгновенного скачка.
            var part = Mathf.Min(dt, slide);
            slide -= part;
            if (!Blocked(slideStep.normalized, slideStep.magnitude * part / SlideTime + 0.1f)) transform.position += slideStep * (part / SlideTime);
        }
        // Ствол смотрит на героя.
        var sight = player.transform.position - transform.position;
        aim = Mathf.MoveTowards(aim, -90f - Mathf.Clamp(Mathf.Atan2(sight.y - 0.3f, Flat(sight).magnitude) * Mathf.Rad2Deg, -35f, 35f), dt * 90f);
        if (!Sees(player)) { if (slide <= 0) MoveTo(player.transform.position, Speed, dt); return; }
        var to = Flat(player.transform.position - transform.position);
        var distance = to.magnitude;
        // Пороги с запасом: на границе дистанции он не мечется туда-сюда.
        if (distance > 12f) closing = true;
        else if (distance < 9f) closing = false;
        if (distance < 4.5f) backing = true;
        else if (distance > 6.5f) backing = false;
        if (slide <= 0)
        {
            if (closing) MoveTo(player.transform.position, Speed, dt);
            else
            {
                var side = Vector3.Cross(Vector3.up, to.normalized) * strafe;
                var goal = transform.position + (backing ? side * 0.6f - to.normalized : side) * 2f;
                // Упёрся: сторону меняем не чаще раза в секунду, иначе он дрожит на месте.
                // Прижат спиной: отступить некуда, уходит вбок.
                if (!MoveTo(goal, Speed * 0.8f, dt) && !(backing && MoveTo(transform.position + side * 2f, Speed * 0.8f, dt)) && flip <= 0)
                {
                    strafe = -strafe;
                    flip = 1.2f;
                }
            }
        }
        if (to.sqrMagnitude > 0.001f) transform.rotation = Quaternion.RotateTowards(facing, Quaternion.LookRotation(to), TurnSpeed * dt);

        if ((shot -= dt) <= 0)
        {
            shot = Phase == 1 ? 1.9f : 2.4f;
            var from = transform.position + Vector3.up * 1.4f;
            var way = player.transform.position + Vector3.up * 1.1f - from;
            Projectile.Spawn(from, way.normalized * 13f, 12f, transform);
            recoil = 1f;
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
                slideStep = step * 2f;
                slide = SlideTime;
                dodge = 2.5f;
            }
        }
        return false;
    }

    protected override void Show()
    {
        // Дышит, кренится в уклонении, пошатывается, когда разбит якорь.
        muzzle.intensity = 5f * Ready * Ready;
        ember.localScale = Vector3.one * (0.17f * Ready);
        var side = slide > 0 ? -Mathf.Sign(transform.InverseTransformDirection(slideStep).x) : 0f;
        roll = Mathf.MoveTowards(roll, side * 16f, Time.deltaTime * Clock.Scale * 110f);
        var reel = Mathf.Sin(Mathf.PI * Mathf.Min(1f, (1f - stagger) * 2.5f)) * (stagger > 0 ? 1f : 0f);
        var shiver = Mathf.Sin(stagger * 40f) * 3f * stagger;
        visual.localRotation = Quaternion.Euler(Mathf.Sin(breath * 1.6f) * 1.2f - 18f * reel - 5f * recoil, 0, roll + shiver);
        visual.localScale = new Vector3(1f, 1f + Mathf.Sin(breath * 1.6f) * 0.007f, 1f);
        gunArm.localRotation = Quaternion.Euler(Mathf.Lerp(aim, -15f, stagger * 0.8f) - 24f * recoil, 0, 5f);
        freeArm.localRotation = Quaternion.Euler(-6f + Mathf.Sin(breath * 1.6f + 1f) * 3f - 55f * reel, 0, -5f - 30f * reel);
        // Шаг по пройденному пути: на месте ноги замирают.
        var moved = Flat(transform.position - walked).magnitude;
        walked = transform.position;
        stride = moved > 0.0005f ? stride + Mathf.Min(moved, 0.2f) * 4.5f : Mathf.MoveTowards(stride, Mathf.Round(stride / Mathf.PI) * Mathf.PI, Time.deltaTime * 6f);
        var swing = Mathf.Sin(stride) * 24f;
        if (legLeft) legLeft.localRotation = Quaternion.Euler(swing, 0, 0);
        if (legRight) legRight.localRotation = Quaternion.Euler(-swing, 0, 0);
    }

    // Падает на колено, замирает и валится ничком; шестерни выскакивают из тела.
    protected override void Fall(Remains remains)
    {
        var body = remains.Body;
        Transform right = legRight, arm = gunArm;
        if (muzzle) { muzzle.intensity = 0; ember.localScale = Vector3.zero; }
        var from = arm.localRotation;
        Scatter(remains, 3.2f, "Gear_");
        remains.Life = 6f;
        remains.Pose = age =>
        {
            var knee = Mathf.SmoothStep(0, 1, age / 0.7f);
            var down = Mathf.Pow(Mathf.Clamp01((age - 1.8f) / 0.8f), 2f);
            body.localPosition = new Vector3(0, -0.45f * knee + 0.62f * down, 0);
            body.localRotation = Quaternion.Euler(14f * knee + 68f * down, 0, 0);
            if (right) right.localRotation = Quaternion.Euler(-68f * knee * (1f - down), 0, 0);
            if (arm) arm.localRotation = Quaternion.Slerp(from, Quaternion.Euler(-12f, 0, 12f), knee);
        };
    }

    protected override string Deflect => "Пули проходят сквозь него: он держится вне времени. Разбейте три временных якоря.";

    protected override void Reward()
    {
        if (PlayerController.Current) PlayerController.Current.RestoreTime(EnergyReward);
        GameEvents.RaiseBossDefeated(Id);
    }
}

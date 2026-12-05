using System.Linq;
using UnityEngine;

// Главный герой: модель «Артур (II)» из Assets/Art (префаб собирает SceneBuilder.Hero). Её клипы не подключены, кости
// гуманоидного скелета поворачиваются кодом в осях модели относительно позы T.
public class PlayerModel : MonoBehaviour
{
    class Bone
    {
        readonly Transform t;
        readonly Quaternion rest, frame;
        public readonly Vector3 along; // куда кость смотрит в позе T, в осях модели

        public Bone(Transform model, string name, string end)
        {
            t = Fx.Find(model, name);
            rest = t.localRotation;
            frame = Quaternion.Inverse(model.rotation) * t.rotation;
            along = end == "" ? Vector3.up : model.InverseTransformDirection(Fx.Find(model, end).position - t.position).normalized;
        }

        public void Turn(Quaternion delta) => t.localRotation = rest * (Quaternion.Inverse(frame) * delta * frame);
    }

    class Limb
    {
        public Bone upper, lower;
    }

    const float Size = 0.95f; // 1,89 м модели против 1,8 м капсулы

    Transform body;
    Limb legLeft, legRight, armLeft, armRight;
    Bone chest, head;
    float time, run, bank, surge, lastYaw, lastSpeed, flinch, use, cast, reload, swap, fallen;
    Light watch;
    float raise, glow, spin, spinTo, cock, lift;
    Gait gait;
    public Gait Gait => gait;
    Transform cylinder, hammer;
    Quaternion cylinderRest, hammerRest;
    readonly GameObject[] rounds = new GameObject[6];
    public Transform Muzzle { get; private set; }

    public void Build()
    {
        body = Fx.Pivot(transform, "Body", Vector3.zero);
        var model = Instantiate(GameplayConfig.Current.heroModel, body, false).transform;
        model.localScale *= Size;
        var animator = model.GetComponent<Animator>();
        if (animator) animator.enabled = false;
        Limb Make(string side, string upper, string lower, string end) => new Limb
        {
            upper = new Bone(model, side + upper, side + lower),
            lower = new Bone(model, side + lower, side + end),
        };
        legLeft = Make("Left", "UpperLeg", "LowerLeg", "Foot");
        legRight = Make("Right", "UpperLeg", "LowerLeg", "Foot");
        armLeft = Make("Left", "UpperArm", "LowerArm", "Hand");
        armRight = Make("Right", "UpperArm", "LowerArm", "Hand");
        chest = new Bone(model, "Chest", "UpperChest");
        head = new Bone(model, "Head", "");
        BuildGun(model);
        BuildCane(model);
        Arm(armLeft, 0, 0);
        Arm(armRight, 0, 0);
        gait = new Gait(transform, model);
        var clock = Fx.Pivot(Fx.Find(model, "UpperChest"), "Watch", Vector3.zero);
        clock.position = model.TransformPoint(0.08f, 1.22f, 0.2f);
        watch = clock.gameObject.AddComponent<Light>();
        watch.color = Fx.Past;
        watch.range = 1.8f;
        watch.intensity = 0.35f;
    }

    GameObject held, cane;
    float swingShare;

    // Замах за голову, удар приходит вперёд ровно к середине (там игра наносит урон), короткий пронос и возврат.
    public static float CanePitch(float s) => s < 0.33f ? Mathf.Lerp(0, -165f, s / 0.33f)
        : s < 0.5f ? Mathf.Lerp(-165f, -62f, (s - 0.33f) / 0.17f)
        : s < 0.62f ? Mathf.Lerp(-62f, -36f, (s - 0.5f) / 0.12f)
        : Mathf.Lerp(-36f, 0, (s - 0.62f) / 0.38f);

    // share — пройденная доля удара тростью; 0 — не бьёт. held — трость взята в руку вместо револьвера.
    public void Cane(float share, bool held = false)
    {
        swingShare = share;
        if (cane && cane.activeSelf != (held || share > 0)) cane.SetActive(held || share > 0);
    }

    // Трость берётся в правую руку на время удара: древко вдоль руки, рукоять крюком вперёд.
    void BuildCane(Transform model)
    {
        var prefab = GameplayConfig.Current.caneModel;
        if (!prefab) return;
        var hand = Fx.Find(model, "RightHand");
        var along = model.TransformDirection(armRight.lower.along);
        var grip = Fx.Pivot(hand, "Cane", Vector3.zero);
        grip.position = hand.position + along * 0.075f;
        grip.rotation = Quaternion.LookRotation(model.forward, -along);
        grip.localScale = Vector3.one / hand.lossyScale.x;
        Instantiate(prefab, grip, false);
        cane = grip.gameObject;
        cane.SetActive(false);
    }


    // Револьвер вложен в правую кисть в позе T: дулом вдоль руки, верхом вперёд; опущенная рука смотрит им вниз.
    void BuildGun(Transform model)
    {
        var hand = Fx.Find(model, "RightHand");
        var along = model.TransformDirection(armRight.lower.along);
        var gun = Fx.Pivot(hand, "Revolver", Vector3.zero);
        gun.position = hand.position + along * 0.075f - model.up * 0.025f;
        gun.rotation = Quaternion.LookRotation(along, model.forward);
        gun.localScale = Vector3.one * (1.15f / hand.lossyScale.x);
        Muzzle = gun;
        held = gun.gameObject;
        var prefab = GameplayConfig.Current.revolverModel;
        if (!prefab) return;
        var parts = Instantiate(prefab, gun, false).GetComponentsInChildren<Transform>();
        Transform Find(string name) => parts.FirstOrDefault(t => t.name == name);
        Muzzle = Find("Muzzle") ?? gun;
        cylinder = Find("Cylinder");
        hammer = Find("Hammer");
        if (cylinder) cylinderRest = cylinder.localRotation;
        if (hammer) hammerRest = hammer.localRotation;
        for (var i = 0; i < rounds.Length; i++) rounds[i] = Find("Round_" + (i + 1))?.gameObject;
    }

    // pitch: взмах вперёд (минус) и назад; aim 1 — рука выпрямлена и не отведена в сторону; elbow — согнуть локоть.
    static void Arm(Limb arm, float pitch, float aim, float elbow = 0)
    {
        var out_ = Mathf.Sign(arm.upper.along.x) * 0.17f * (1f - aim);
        var lowered = Quaternion.FromToRotation(arm.upper.along, new Vector3(out_, -1f, 0f).normalized);
        arm.upper.Turn(Quaternion.Euler(pitch, 0, 0) * lowered);
        var bend = (16f * (1f - aim) + elbow) * Mathf.Deg2Rad;
        arm.lower.Turn(Quaternion.FromToRotation(arm.lower.along, arm.lower.along * Mathf.Cos(bend) + Vector3.forward * Mathf.Sin(bend)));
    }

    static void Leg(Limb leg, float pitch, float knee)
    {
        leg.upper.Turn(Quaternion.Euler(pitch, 0, 0));
        leg.lower.Turn(Quaternion.Euler(knee, 0, 0));
    }

    Vector3 dashWay;
    float dashShare;

    // way — куда рывок относительно героя, share — пройденная доля.
    public void Dash(Vector3 way, float share)
    {
        dashWay = way;
        dashShare = share;
    }

    public float Reach; // кат-сцены: левая рука тянется вперёд, 0 — опущена

    public void Holding(bool armed)
    {
        if (held.activeSelf != armed) held.SetActive(armed);
    }

    // Патрон выбранного вида всплывает у плеча, чтобы было видно, чем стреляем.
    public void ShowRound(BulletKind kind) =>
        Cartridge(kind, transform.position + transform.right * 0.6f + Vector3.up * 1.45f, 6f, Vector3.up * 0.3f, 0f, 0.9f)?.SetParent(transform, true);

    // Гильзы ссыпаются, когда барабан открыт; отменённая перезарядка их не роняет.
    public int Spilling { get; private set; }
    BulletKind spillKind;

    public void DropRounds(BulletKind kind, int count)
    {
        spillKind = kind;
        Spilling = count;
    }

    void Spill(Revolver gun)
    {
        if (Spilling == 0 || gun.Reloading && gun.ReloadShare < ReloadOpen) return;
        var count = gun.Reloading ? Spilling : 0;
        Spilling = 0;
        for (var i = 0; i < count; i++)
            Cartridge(spillKind, Muzzle.position - Muzzle.forward * 0.2f, 2.5f, Random.insideUnitSphere + Vector3.up, 9f, 0.7f);
    }

    Transform Cartridge(BulletKind kind, Vector3 at, float scale, Vector3 velocity, float gravity, float life)
    {
        var c = GameplayConfig.Current;
        var prefab = kind == BulletKind.Slow ? c.ammoTemporal : kind == BulletKind.Freeze ? c.ammoEcho : c.ammoNormal;
        if (!Application.isPlaying || !prefab) return null;
        var round = Instantiate(prefab, at, Random.rotation);
        if (gravity <= 0) round.transform.rotation = Quaternion.identity;
        round.transform.localScale *= scale;
        var fade = round.AddComponent<FxFade>();
        fade.life = life;
        fade.gravity = gravity;
        fade.velocity = velocity;
        return round.transform;
    }

    public enum Gesture { Stop, Slow, Rewind, Look, Sacrifice }
    Gesture gesture;

    public void WatchFlare(Color color, Gesture kind = Gesture.Stop)
    {
        watch.color = color;
        gesture = kind;
        glow = cast = 1f; // левая рука поднимает часы
        if (kind != Gesture.Sacrifice || !Application.isPlaying) return;
        // Жертва: короткий поток от тела к часам у груди.
        var to = transform.position + transform.up * 1.25f + transform.forward * 0.3f;
        for (var i = 0; i < 9; i++)
        {
            var from = to + Random.onUnitSphere * 0.7f;
            var mote = Fx.Part(null, PrimitiveType.Sphere, from, Vector3.one * 0.045f, Fx.Mat(color, true), "Mote");
            var fade = mote.AddComponent<FxFade>();
            fade.life = 0.4f;
            fade.velocity = (to - from) / 0.4f;
        }
    }

    // Левая рука с часами на доле жеста: насколько поднята, угол плеча и локтя. Начало общее, итог у каждого свой.
    public static (float share, float pitch, float elbow) WatchPose(Gesture kind, float k)
    {
        float Hold(float up, float down) => k < up ? Mathf.SmoothStep(0, 1, k / up) : k > down ? Mathf.SmoothStep(0, 1, (1f - k) / (1f - down)) : 1f;
        return kind switch
        {
            Gesture.Stop => (Hold(0.12f, 0.7f), -58f, 112f), // сжал и замер
            Gesture.Slow => (Hold(0.45f, 0.75f), Mathf.Lerp(-70f, -42f, k), Mathf.Lerp(84f, 116f, k)), // кисть дожимает
            Gesture.Rewind => (Hold(0.08f, 0.4f), Mathf.Lerp(-108f, -48f, k * 1.8f), Mathf.Lerp(40f, 108f, k * 1.8f)), // подтягивает к себе уже на новом месте
            Gesture.Look => (Hold(0.3f, 0.75f), -76f, 96f), // открыл крышку и смотрит
            _ => (Hold(0.2f, 0.6f), -28f, 136f), // жертва: часы к груди
        };
    }

    // Перезарядка 1,4 с: поднести барабан (до 0,25 с), открыть и ссыпать гильзы (до 0,62), трижды за патронами (до 1,12), закрыть.
    public const float ReloadOpen = 0.18f, ReloadFeed = 0.44f, ReloadClose = 0.8f;

    public static (float gun, float pitch, float elbow) ReloadPose(float s)
    {
        if (s < ReloadOpen) return (-30f, -42f, 78f);
        if (s < ReloadFeed)
        {
            var open = Mathf.Sin(Mathf.PI * (s - ReloadOpen) / (ReloadFeed - ReloadOpen)); // ствол вверх: гильзы выпадают
            return (-30f - 26f * open, -42f, 78f - 10f * open);
        }
        if (s < ReloadClose)
        {
            var dip = Mathf.Abs(Mathf.Sin(3f * Mathf.PI * (s - ReloadFeed) / (ReloadClose - ReloadFeed))); // рука к поясу и обратно
            return (-30f, Mathf.Lerp(-42f, -4f, dip), Mathf.Lerp(78f, 48f, dip));
        }
        var shut = Mathf.Sin(Mathf.PI * Mathf.Clamp01((s - ReloadClose) / (1f - ReloadClose)));
        return (-30f + 8f * shut, -42f - 12f * shut, 78f + 16f * shut);
    }

    // Рывок 0,28 с: присел на опорной, толчок, приземление. lean — наклон корпуса и ног, bend — присед.
    public static (float lean, float bend) DashPose(float s)
    {
        if (s < 0.25f) return (0.35f * Mathf.Clamp01(s / 0.25f), Mathf.Sin(Mathf.PI * Mathf.Clamp01(s / 0.25f)));
        if (s < 0.68f) return (Mathf.Lerp(0.35f, 1f, Mathf.SmoothStep(0, 1, (s - 0.25f) / 0.15f)), 0f);
        var land = Mathf.Clamp01((s - 0.68f) / 0.32f);
        return (1f - Mathf.SmoothStep(0, 1, land), Mathf.Sin(Mathf.PI * land));
    }

    // Перенос, загрузка, личная перемотка: шаг начинается с новой точки.
    public void Resettle() => gait?.Reset();

    public void Flinch() => flinch = 1f;
    public void Use() => use = 1f;   // левая рука тянется к предмету
    public void Swap() => swap = 1f; // правая уходит к поясу и возвращается с другим оружием

    // Рука вытянута чуть ниже горизонта: дуло на высоте груди, а не перед лицом.
    const float AimPitch = 80f;

    // rise — вертикаль выстрела (y направления): ствол смотрит туда же, куда летит пуля.
    public void Recoil(float rise = 0f)
    {
        raise = 1.25f;
        swap = 0f; // выстрел сразу получает кисть
        spinTo += 60f;
        cock = 35f;
        lift = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(rise, -1f, 1f)) * Mathf.Rad2Deg, -30f, 35f);
        Arm(armRight, -AimPitch - lift, 1f); // сразу и без отдачи, чтобы трасса шла из дула
    }

    public void Animate(bool aiming, bool dodging, bool dead, Revolver gun, float dt)
    {
        // Барабан проворачивается на камору за выстрел и крутится при перезарядке.
        spinTo = gun.Reloading && gun.ReloadShare > ReloadFeed && gun.ReloadShare < ReloadClose ? spinTo + dt * 540f : Mathf.Round(spinTo / 60f) * 60f;
        spin = Mathf.MoveTowards(spin, spinTo, dt * 720f);
        cock = Mathf.MoveTowards(cock, 0, dt * 220f);
        if (cylinder) cylinder.localRotation = cylinderRest * Quaternion.Euler(0, 0, spin);
        if (hammer) hammer.localRotation = hammerRest * Quaternion.Euler(-cock, 0, 0);
        for (var i = 0; i < rounds.Length; i++)
            if (rounds[i]) rounds[i].SetActive(i < gun.Ammo);

        // Смерть доигрывается, даже если мир уже остановлен экраном «Время истекло».
        fallen = dead ? fallen + (dt > 0 ? dt : Application.isPlaying ? Time.unscaledDeltaTime : 0) : 0;
        time += dt;
        // Скорость берётся из шага: это путь героя после коллизий, а не нажатая клавиша.
        var pace = gait.Speed;
        run = Mathf.MoveTowards(run, Mathf.InverseLerp(4.9f, 6.6f, pace), dt * 4f);
        var stride = Mathf.Min(1f, pace / 4.8f);
        var still = 1f - stride;
        var swing = gait.Swing * (30f + 14f * run); // плюс — левая нога позади; руки идут в противоход
        Leg(legLeft, 0, 0);
        Leg(legRight, 0, 0);

        raise = Mathf.MoveTowards(raise, aiming ? 1f : 0f, dt * 3f);
        var aim = Mathf.Clamp01(raise);
        flinch = Mathf.MoveTowards(flinch, 0, dt * 3.5f);
        use = Mathf.MoveTowards(use, 0, dt * 2.2f);
        cast = Mathf.MoveTowards(cast, 0, dt * 1.5f);
        swap = Mathf.MoveTowards(swap, 0, dt * 2.8f);
        reload = Mathf.MoveTowards(reload, gun.Reloading ? 1f : 0f, dt * 5f);
        var reach = Mathf.Sin(Mathf.PI * (1f - use)) * (use > 0 ? 1 : 0);
        var raised = cast > 0 ? WatchPose(gesture, 1f - cast) : default;
        var peering = gesture == Gesture.Look ? raised.share : 0f;
        var giving = gesture == Gesture.Sacrifice ? raised.share : 0f;
        var holster = Mathf.Sin(Mathf.PI * (1f - swap)) * (swap > 0 ? 1 : 0);

        var elbow = run * stride * 70f;
        var rightPitch = Mathf.Lerp(swing * 0.6f + Mathf.Sin(time * 1.3f) * 2f * still, -AimPitch - lift, aim) - Mathf.Max(0, raise - 1f) * 32f;
        var rightAim = aim;
        var rightElbow = elbow * (1f - aim);
        var hands = ReloadPose(gun.Reloading ? gun.ReloadShare : 1f);
        rightPitch = Mathf.Lerp(rightPitch, hands.gun, reload) + holster * 38f;
        rightAim = Mathf.Lerp(rightAim, 0.3f, reload);
        rightElbow = Mathf.Lerp(rightElbow, 55f, reload) + holster * 60f;
        Arm(armRight, rightPitch, rightAim, rightElbow);

        var leftPitch = -swing * 0.6f - Mathf.Sin(time * 1.3f + 1.7f) * 2f * still;
        var leftElbow = elbow;
        // Вторая рука: поддерживает прицел, вставляет патроны, тянется к вещи, поднимает часы.
        void Left(float share, float pitch, float bent)
        {
            leftPitch = Mathf.Lerp(leftPitch, pitch, share);
            leftElbow = Mathf.Lerp(leftElbow, bent, share);
        }
        Left(aim * 0.8f, -48f - lift * 0.6f, 55f);
        Left(reload, hands.pitch, hands.elbow);
        Left(reach, -72f, 18f);
        Left(raised.share, raised.pitch, raised.elbow);
        Arm(armLeft, Mathf.Lerp(leftPitch, -72f, Reach), Reach, leftElbow * (1f - Reach));

        var turn = 0f;
        if (swingShare > 0)
        {
            var s = swingShare;
            Arm(armRight, CanePitch(s), 0.85f);
            turn = s < 0.33f ? 22f * s / 0.33f : s < 0.5f ? Mathf.Lerp(22f, -20f, (s - 0.33f) / 0.17f) : Mathf.Lerp(-20f, 0, (s - 0.5f) / 0.5f);
        }

        // Дыхание, взгляд по сторонам, плечи в противоход шагу, корпус за стволом.
        var breath = Mathf.Sin(time * 1.9f) * (1.1f + run * 1.4f);
        var glance = (Mathf.PerlinNoise(time * 0.17f, 0.3f) - 0.5f) * 70f * still * (1f - aim);
        chest.Turn(Quaternion.Euler(breath * 0.8f - lift * 0.3f * aim + reload * 8f + giving * 7f - flinch * 6f, -gait.Swing * 7f * (1f - aim), 0));
        head.Turn(Quaternion.Euler(-breath * 0.4f - lift * 0.4f * aim + reload * 16f + peering * 16f + reach * 8f - flinch * 14f, glance + gait.Swing * 4f, 0));

        // Корпус кренится в повороте, подаётся вперёд при разгоне и назад при остановке.
        var yaw = transform.eulerAngles.y;
        if (dt > 0)
        {
            bank = Mathf.Lerp(bank, Mathf.Clamp(-Mathf.DeltaAngle(lastYaw, yaw) / dt * 0.025f, -7f, 7f) * stride, dt * 8f);
            surge = Mathf.Lerp(surge, Mathf.Clamp((pace - lastSpeed) / dt * 0.5f, -6f, 8f), dt * 6f);
            lastYaw = yaw;
            lastSpeed = pace;
        }

        // Рывок: корпус плавно ложится в сторону движения, ноги поджимаются, и всё так же плавно возвращается.
        var rush = dodging && !dead ? DashPose(dashShare) : default;
        var dash = Mathf.Max(rush.lean, rush.bend);
        if (dash > 0)
        {
            Leg(legLeft, -45f * rush.lean - 22f * rush.bend, 70f * rush.lean + 38f * rush.bend);
            Leg(legRight, 30f * rush.lean - 22f * rush.bend, 35f * rush.lean + 38f * rush.bend);
            Arm(armLeft, 55f * rush.lean, 0);
        }
        var lean = run * stride * 12f + surge + reach * 11f - flinch * 9f;
        var pose = Quaternion.AngleAxis(34f * rush.lean, Vector3.Cross(Vector3.up, dashWay)) * Quaternion.Euler(lean * (1f - dash), turn, bank * (1f - dash));
        var rise = dodging ? -0.22f * rush.lean - 0.1f * rush.bend : Mathf.Abs(Mathf.Sin(gait.Phase * Mathf.PI * 2f)) * 0.045f * run * stride; // на бегу — короткий подлёт
        if (dead)
        {
            // Сначала подкашиваются колени, потом тело валится на спину.
            // Падение укладывается в миг, пока экран «Время истекло» ещё не потемнел.
            var buckle = Mathf.SmoothStep(0, 1, fallen / 0.2f);
            var down = Mathf.SmoothStep(0, 1, (fallen - 0.12f) / 0.45f);
            Leg(legLeft, -38f * buckle * (1f - down), 75f * buckle * (1f - down) + 12f * down);
            Leg(legRight, -22f * buckle * (1f - down), 55f * buckle * (1f - down));
            Arm(armLeft, 25f * down, 0, 20f);
            Arm(armRight, 35f * down, 0, 10f);
            head.Turn(Quaternion.Euler(22f * buckle - 30f * down, 0, 0));
            pose = Quaternion.Euler(12f * buckle * (1f - down) - 82f * down, 0, 5f * down);
            rise = Mathf.Lerp(-0.28f * buckle, 0.15f, down);
        }
        body.localRotation = pose;
        body.localPosition = new Vector3(0, rise, 0);
        if (dead) gait.Relax();
        else
        {
            // В середине рывка ноги держит поза рывка, в начале и конце — снова пол.
            if (dodging) gait.Reset();
            else gait.Tick(dt);
            body.localPosition += Vector3.down * (gait.Drop(dt) * (1f - dash));
            gait.Pose(1f - dash);
        }
        Spill(gun);
        glow = Mathf.MoveTowards(glow, 0, dt * 1.2f);
        watch.intensity = 0.35f + glow * 5f;
        watch.range = 1.8f + glow * 4.5f;
    }
}

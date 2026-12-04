using System.Linq;
using UnityEngine;

// Главный герой: модель Reginald Vanderbilt из Assets/Art. Своих анимаций у неё нет, поэтому кости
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
            along = model.InverseTransformDirection(Fx.Find(model, end).position - t.position).normalized;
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
    Light watch;
    float walk, raise, glow, spin, spinTo, cock, lift;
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
        BuildGun(model);
        BuildCane(model);
        Arm(armLeft, 0, 0);
        Arm(armRight, 0, 0);
        var chest = Fx.Pivot(Fx.Find(model, "UpperChest"), "Watch", Vector3.zero);
        chest.position = model.TransformPoint(0.08f, 1.22f, 0.2f);
        watch = chest.gameObject.AddComponent<Light>();
        watch.color = Fx.Past;
        watch.range = 1.8f;
        watch.intensity = 0.35f;
    }

    GameObject held, cane;
    float swingShare;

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

    // pitch: взмах вперёд (минус) и назад; aim 1 — рука выпрямлена и не отведена в сторону.
    static void Arm(Limb arm, float pitch, float aim)
    {
        var out_ = Mathf.Sign(arm.upper.along.x) * 0.17f * (1f - aim);
        var lowered = Quaternion.FromToRotation(arm.upper.along, new Vector3(out_, -1f, 0f).normalized);
        arm.upper.Turn(Quaternion.Euler(pitch, 0, 0) * lowered);
        var bend = 16f * (1f - aim) * Mathf.Deg2Rad;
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

    public void DropRounds(BulletKind kind, int count)
    {
        for (var i = 0; i < count; i++)
            Cartridge(kind, Muzzle.position - Muzzle.forward * 0.2f, 2.5f, Random.insideUnitSphere + Vector3.up, 9f, 0.7f);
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

    public void WatchFlare(Color color)
    {
        watch.color = color;
        glow = 1f;
    }

    // Рука вытянута чуть ниже горизонта: дуло на высоте груди, а не перед лицом.
    const float AimPitch = 80f;

    // rise — вертикаль выстрела (y направления): ствол смотрит туда же, куда летит пуля.
    public void Recoil(float rise = 0f)
    {
        raise = 1.25f;
        spinTo += 60f;
        cock = 35f;
        lift = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(rise, -1f, 1f)) * Mathf.Rad2Deg, -30f, 35f);
        Arm(armRight, -AimPitch - lift, 1f); // сразу и без отдачи, чтобы трасса шла из дула
    }

    public void Animate(float speed, bool aiming, bool dodging, bool dead, Revolver gun, float dt)
    {
        // Барабан проворачивается на камору за выстрел и крутится при перезарядке.
        spinTo = gun.Reloading ? spinTo + dt * 540f : Mathf.Round(spinTo / 60f) * 60f;
        spin = Mathf.MoveTowards(spin, spinTo, dt * 720f);
        cock = Mathf.MoveTowards(cock, 0, dt * 220f);
        if (cylinder) cylinder.localRotation = cylinderRest * Quaternion.Euler(0, 0, spin);
        if (hammer) hammer.localRotation = hammerRest * Quaternion.Euler(-cock, 0, 0);
        for (var i = 0; i < rounds.Length; i++)
            if (rounds[i]) rounds[i].SetActive(i < gun.Ammo);

        walk += dt * speed * 2.1f;
        var stride = Mathf.Min(1f, Mathf.Abs(speed) / 4.8f);
        var swing = Mathf.Sin(walk) * stride * 32f;
        // Колено сгибается у той ноги, что идёт вперёд.
        Leg(legLeft, swing, Mathf.Max(0, -Mathf.Cos(walk)) * stride * 50f);
        Leg(legRight, -swing, Mathf.Max(0, Mathf.Cos(walk)) * stride * 50f);
        raise = Mathf.MoveTowards(raise, aiming ? 1f : 0f, dt * 3f);
        var aim = Mathf.Clamp01(raise);
        Arm(armRight, Mathf.Lerp(swing * 0.6f, -AimPitch - lift, aim) - Mathf.Max(0, raise - 1f) * 32f, aim);
        Arm(armLeft, Mathf.Lerp(-swing * 0.6f, -72f, Reach), Reach);
        var turn = 0f;
        if (swingShare > 0)
        {
            // Замах за голову, резкий удар вперёд и возврат.
            var s = swingShare;
            var pitch = s < 0.35f ? Mathf.Lerp(0, -165f, s / 0.35f) : s < 0.55f ? Mathf.Lerp(-165f, -45f, (s - 0.35f) / 0.2f) : Mathf.Lerp(-45f, 0, (s - 0.55f) / 0.45f);
            Arm(armRight, pitch, 0.85f);
            turn = s < 0.35f ? 22f * s / 0.35f : Mathf.Lerp(-20f, 0, (s - 0.35f) / 0.65f);
        }
        // Рывок: корпус плавно ложится в сторону движения, ноги поджимаются, и всё так же плавно возвращается.
        var dash = dodging && !dead ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(dashShare)) : 0f;
        if (dash > 0)
        {
            Leg(legLeft, -45f * dash, 70f * dash);
            Leg(legRight, 30f * dash, 35f * dash);
            Arm(armLeft, 55f * dash, 0);
        }
        body.localRotation = dead ? Quaternion.Euler(-82f, 0, 0) : Quaternion.AngleAxis(34f * dash, Vector3.Cross(Vector3.up, dashWay)) * Quaternion.Euler(0, turn, 0);
        body.localPosition = new Vector3(0, dead ? 0.15f : dodging ? -0.22f * dash : Mathf.Abs(Mathf.Cos(walk)) * 0.04f * Mathf.Min(1f, Mathf.Abs(speed)), 0);
        glow = Mathf.MoveTowards(glow, 0, dt * 1.2f);
        watch.intensity = 0.35f + glow * 5f;
        watch.range = 1.8f + glow * 4.5f;
    }
}

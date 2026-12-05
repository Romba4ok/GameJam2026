using System.Linq;
using UnityEngine;

// Живой человек: дышит, переминается, поворачивается к герою, жестикулирует в разговоре и шагает.
// Шаг читается по тому, как сдвинулся корень, поэтому одинаково работает для Patrol на улице и фигур в кат-сценах.
public class Lively : MonoBehaviour
{
    public const float Far = 30f, Notice = 3.2f, Turn = 55f, Stride = 5.5f;
    public static Transform Speaker; // с кем сейчас разговаривают

    public string manner = ""; // "nervous" — оглядывается и вздрагивает; "echo" — дёргается, как заевшая запись; "bed" — лежит; "heavy" — патруль с фонарём
    [System.NonSerialized] public bool Calm; // лежащий ученик спасён из петли
    static readonly float[] LoopLeft = { -24f, -14f, -34f }, LoopRight = { -16f, -32f, -12f };
    public float Offer;        // кат-сцена: правая рука вытянута вперёд на столько градусов

    class Part
    {
        public Transform t;
        public Quaternion rest;
        public Vector3 home;
        public void Pose(Vector3 axis, float angle)
        {
            if (!t) return;
            t.localRotation = rest;
            if (angle != 0) t.Rotate(axis, angle, Space.World);
        }
    }

    Part armLeft, armRight, legLeft, legRight, kneeLeft, kneeRight, lantern, reticule;
    Part[] echoes; // призрачные повторы свидетеля: тело и правая рука каждого
    Vector3 rest, last;
    Quaternion turned;
    float time, stride, gait, look, swing, legLong;
    Gait kneed; // у кого есть колени и стопы, тот ставит ногу на пол так же, как Артур
    bool ready;

    public const float WalkCycle = 1.04f; // метров за два шага клипа: 32 кадра при 24 к/с и 0,78 м/с
    AnimationClip clip;       // настоящая ходьба (пока только у Элеоноры)
    Transform figure;
    Transform[] bones;
    Vector3[] homes, posed;
    Quaternion[] rests, turns;
    float walked;

    void Init()
    {
        if (ready) return;
        ready = true;
        Part Make(params string[] names)
        {
            var found = names.Select(n => Fx.Find(transform, n)).FirstOrDefault(t => t);
            return new Part { t = found, rest = found ? found.localRotation : Quaternion.identity, home = found ? found.localPosition : Vector3.zero };
        }
        armLeft = Make("Arm_L", "LeftUpperArm"); // вторые имена — кости гуманоидного скелета
        armRight = Make("Arm_R", "RightUpperArm");
        legLeft = Make("Leg_L", "LeftUpperLeg");
        legRight = Make("Leg_R", "RightUpperLeg");
        kneeLeft = Make("LeftLowerLeg");
        kneeRight = Make("RightLowerLeg");
        lantern = Make("Constable_Lantern");
        reticule = Make("Eleanor_Reticule");
        echoes = new[] { Make("Afterimage_1"), Make("Afterimage_1_Arm_R"), Make("Afterimage_2"), Make("Afterimage_2_Arm_R") };
        if (kneeLeft.t && Fx.Find(transform, "LeftFoot")) kneed = new Gait(transform.parent, transform, 0.62f);
        var walker = reticule.t ? GetComponentInChildren<Animator>(true) : null; // ридикюль есть только у Элеоноры
        clip = walker && GameplayConfig.Current ? GameplayConfig.Current.eleanorWalk : null;
        if (clip)
        {
            figure = walker.transform;
            bones = figure.GetComponentsInChildren<Transform>(true);
            homes = bones.Select(b => b.localPosition).ToArray();
            rests = bones.Select(b => b.localRotation).ToArray();
            posed = new Vector3[bones.Length];
            turns = new Quaternion[bones.Length];
            kneed = null;
        }
        var hip = legLeft.t ? legLeft.t.position.y - transform.parent.position.y : 0;
        legLong = hip > 0.3f ? hip : 0.8f;
        rest = transform.localPosition;
        turned = transform.localRotation;
        last = transform.parent.position;
        time = Mathf.Repeat(last.x * 3.7f + last.z * 1.3f, 20f); // чтобы люди не дышали в такт
    }

    // Фигура снова на отметке: перенос не считается шагом.
    public void Settle()
    {
        Init();
        last = transform.parent.position;
        gait = Offer = walked = 0;
        Rest();
        kneed?.Reset();
    }

    void LateUpdate()
    {
        var eye = Camera.main;
        if (eye && (eye.transform.position - transform.position).sqrMagnitude > Far * Far) return;
        var hero = PlayerController.Current;
        var talking = Speaker && Speaker == transform.root && Main.I && Main.I.UI.Talking;
        if (manner == "bed" && Main.I) Calm = Main.I.State.Has("apprentice_saved");
        Step(Time.deltaTime * Mathf.Max(0, WorldClock.Rate), hero ? hero.transform.position : (Vector3?)null, talking);
    }

    public void Step(float dt, Vector3? hero, bool talking)
    {
        Init();
        if (dt <= 0) return; // время остановлено: поза замирает
        time += dt;
        Rest();
        var at = transform.parent.position;
        var moved = new Vector2(at.x - last.x, at.z - last.z).magnitude;
        last = at;
        if (moved > 1f) moved = 0;
        var walking = moved / dt > 0.15f;
        gait = Mathf.MoveTowards(gait, walking ? 1 : 0, dt * 4f);
        var heavy = manner == "heavy";
        var rigid = legLeft.t && !kneeLeft.t; // нога одной деталью от бедра
        var wide = Mathf.Sin((heavy ? 19f : 22f) * Mathf.Deg2Rad);
        walked += moved;
        stride += moved * (rigid ? Mathf.PI / (2f * legLong * wide) : Stride); // опорная стопа едет под тазом со скоростью хода

        var t = time;
        if (manner == "echo") t = Mathf.Floor(time * 6f) / 6f - (Mathf.Repeat(time, 3.1f) > 2.6f ? 0.45f : 0); // запись заедает и отскакивает назад
        var nervous = manner == "nervous";

        // Поворот к герою; нервный вместо этого косится по сторонам рывками.
        var want = 0f;
        if (!walking && hero.HasValue)
        {
            var way = transform.parent.InverseTransformPoint(hero.Value);
            way = Quaternion.Inverse(turned) * way;
            if (new Vector2(way.x, way.z).magnitude < Notice) want = Mathf.Clamp(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, -Turn, Turn);
            else if (nervous) want = Mathf.Round(Mathf.PerlinNoise(t * 0.55f, rest.x + 3f) * 4f - 2f) * 24f;
        }
        look = Mathf.MoveTowards(look, want, dt * (nervous ? 220f : 90f));

        var breath = Mathf.Sin(t * 1.7f);
        var shift = Mathf.Sin(t * 0.47f);
        var turn = stride / (2f * Mathf.PI);
        var step = rigid ? -Reach(turn, out _) : Mathf.Sin(stride);
        var skirt = !legLeft.t || kneeLeft.t; // платье: шаг читается ещё и по качанию юбки
        var talk = talking ? 1f : 0f;
        if (manner == "bed")
        {
            var side = transform.right;
            if (Calm)
            {
                // Спасён: дышит ровно, пальцы отпущены, руки лежат вдоль тела.
                transform.localScale = new Vector3(1, 1, 1 + Mathf.Sin(time * 1.1f) * 0.012f);
                armLeft.Pose(side, -3f - talk * 20f);
                armRight.Pose(side, -2f - talk * (18f + Mathf.Sin(t * 3.1f) * 8f));
                return;
            }
            // В минутной петле: локти прижаты к груди, три короткие позы идут по кругу.
            transform.localScale = new Vector3(1, 1, 1 + Mathf.Sin(t * 5.2f) * 0.018f);
            var beat = Mathf.Repeat(t / 0.8f, 3f);
            var now = (int)beat;
            var snap = Mathf.Clamp01((beat - now) * 5f);
            float Held(float[] poses) => Mathf.Lerp(poses[(now + 2) % 3], poses[now], snap) - talk * 12f;
            armLeft.Pose(side, Held(LoopLeft));
            armRight.Pose(side, Held(LoopRight));
            if (armLeft.t) armLeft.t.Rotate(transform.forward, 34f, Space.World);
            if (armRight.t) armRight.t.Rotate(transform.forward, -34f, Space.World);
            return;
        }
        var tremble = nervous ? Mathf.Sin(t * 23f) * 0.5f : 0;

        var made = clip ? 0 : gait; // у клипа свой наклон и покачивание
        transform.localRotation = turned * Quaternion.Euler(
            made * (heavy ? 5f : 4f) + talk * Mathf.Sin(t * 4.1f) * 1.4f + breath * 0.35f,
            look + talk * Mathf.Sin(t * 1.3f) * 4f,
            shift * 1.3f * (1 - gait) + step * (skirt ? 3.5f : 1.2f) * made + tremble);
        var under = (1f - 4f * Mathf.Repeat(turn, 0.5f)) * wide; // синус угла опорной ноги: расставил — таз ниже
        transform.localPosition = rest + Vector3.up * (made * (rigid ? -legLong * (1f - Mathf.Sqrt(1f - under * under)) : Mathf.Abs(step) * 0.035f));
        transform.localScale = new Vector3(1, 1 + breath * 0.006f, 1);

        var axis = transform.right;
        if (rigid)
        {
            Swing(legLeft, axis, turn, wide);
            Swing(legRight, axis, turn + 0.5f, wide);
        }
        else if (kneed == null && !clip)
        {
            legLeft.Pose(axis, step * 17f * gait);
            legRight.Pose(axis, -step * 17f * gait);
            kneeLeft.Pose(axis, Mathf.Max(0, -Mathf.Cos(stride)) * 28f * gait);
            kneeRight.Pose(axis, Mathf.Max(0, Mathf.Cos(stride)) * 28f * gait);
        }
        swing = -step * (skirt ? 10f : 16f) * gait;
        var idle = (1 - gait) * 2.5f;
        armLeft.Pose(axis, swing + Mathf.Sin(t * 1.15f) * idle - talk * Mathf.Max(0, Mathf.Sin(t * 1.9f)) * 22f);
        var right = -swing + Mathf.Sin(t * 1.15f + 2f) * idle - talk * (22f + Mathf.Sin(t * 3.1f) * 16f);
        if (nervous) right -= Mathf.Max(0, Mathf.Sin(t * 0.8f) - 0.7f) * 120f; // то и дело поправляет рукав
        if (heavy) right = -16f - swing * 0.15f + Mathf.Sin(t * 1.15f + 2f) * idle * 0.4f - talk * 8f; // плечо и локоть несут фонарь
        armRight.Pose(axis, Offer > 0 ? -Offer : right);

        // Подвешенное качается с запаздыванием и стремится к отвесу.
        lantern.Pose(axis, heavy ? 16f + swing * 0.3f + Mathf.Sin(t * 2.3f) * (1f + gait * 4f) : swing * 0.7f + Mathf.Sin(t * 2.3f) * (3f + gait * 9f));
        reticule.Pose(axis, Mathf.Sin(t * 2.9f - 1f) * (2f + gait * 12f));

        for (var i = 0; i < 2; i++)
        {
            var ghost = echoes[i * 2];
            if (!ghost.t || !ghost.t.gameObject.activeSelf) continue;
            var late = time - 0.35f * (i + 1);
            var jerk = Mathf.PerlinNoise(Mathf.Floor(late * 7f), i * 5f) - 0.5f;
            ghost.t.localRotation = ghost.rest * Quaternion.Euler(0, jerk * 14f, jerk * 5f);
            echoes[i * 2 + 1].Pose(axis, -35f - Mathf.Sin(Mathf.Floor(late * 7f) * 0.9f) * 30f);
        }

        if (clip) Stroll();
        if (kneed == null) return;
        kneed.Tick(dt);
        transform.localPosition = rest + Vector3.down * kneed.Drop(dt);
        kneed.Pose(1f);
    }

    // Кости в позе покоя: клип пишет и те, которых коды поз не касаются.
    void Rest()
    {
        if (!clip) return;
        for (var i = 1; i < bones.Length; i++) { bones[i].localPosition = homes[i]; bones[i].localRotation = rests[i]; }
    }

    // Ходьба из клипа поверх позы: фаза идёт по пройденному пути, поэтому стопы не скользят.
    void Stroll()
    {
        if (gait <= 0) return;
        for (var i = 0; i < bones.Length; i++) { posed[i] = bones[i].localPosition; turns[i] = bones[i].localRotation; }
        clip.SampleAnimation(figure.gameObject, Mathf.Repeat(walked / WalkCycle, 1f) * clip.length);
        bones[0].localPosition = posed[0];
        bones[0].localRotation = turns[0];
        for (var i = 1; i < bones.Length; i++)
        {
            var share = Offer > 0 && armRight.t && bones[i].IsChildOf(armRight.t) ? 0 : gait; // вытянутая рука остаётся вытянутой
            bones[i].localPosition = Vector3.Lerp(posed[i], bones[i].localPosition, share);
            bones[i].localRotation = Quaternion.Slerp(turns[i], bones[i].localRotation, share);
        }
    }

    // Нога без колена: где стопа вдоль хода (1 впереди, -1 сзади). Полцикла опора — ровный проезд назад,
    // полцикла перенос с подъёмом.
    static float Reach(float turn, out float lift)
    {
        var v = Mathf.Repeat(turn, 1f);
        var s = (v - 0.5f) * 2f;
        lift = s > 0 ? Mathf.Sin(Mathf.PI * s) : 0;
        return s > 0 ? Mathf.SmoothStep(-1f, 1f, s) : 1f - v * 4f;
    }

    void Swing(Part leg, Vector3 axis, float turn, float wide)
    {
        if (!leg.t) return;
        var reach = Reach(turn, out var lift);
        leg.Pose(axis, -Mathf.Asin(reach * wide) * Mathf.Rad2Deg * gait);
        leg.t.localPosition = leg.home;
        if (lift * gait > 0) leg.t.position += Vector3.up * (lift * gait * 0.07f);
    }
}

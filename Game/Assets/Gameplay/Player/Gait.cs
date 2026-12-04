using UnityEngine;

// Шаг по фактическому смещению героя: опорная стопа стоит на месте в мире, свободная переносится туда,
// где окажется таз, ноги достаются двухзвенной обратной кинематикой. У стены пути нет — нет и шага.
public class Gait
{
    class Leg
    {
        public Transform upper, lower, foot;
        public Quaternion upperRest, lowerRest, footRest, footFrame;
        public float side;              // -1 левая, +1 правая
        public Vector3 at, from;        // точка опоры под щиколоткой и начало переноса
        public float yaw, lift, pitch;  // разворот стопы, подъём над полом, наклон носка
        public bool swinging;
        public float start, share;      // доля цикла, с которой начался перенос, и пройденная часть переноса
        public float step = -1;         // подшаг на месте: 0..1, -1 — не идёт
    }

    const float StepTime = 0.17f;

    readonly Transform root;
    readonly Leg[] legs = new Leg[2];
    readonly float thigh, shin, ankle, hips, size;
    float phase, drop;
    Vector3 last;
    bool ready;

    public float Speed { get; private set; }        // по земле, после коллизий
    public Vector3 Way { get; private set; }
    public float Swing { get; private set; }        // -1..1: какая нога впереди; ведёт руки и корпус
    public float Phase => phase;
    public bool Walking { get; private set; }

    public Gait(Transform root, Transform model, float size = 1f) // size < 1 — мельче шаг, например в юбке
    {
        this.root = root;
        this.size = size;
        for (var i = 0; i < 2; i++)
        {
            var name = i == 0 ? "Left" : "Right";
            var leg = new Leg
            {
                upper = Fx.Find(model, name + "UpperLeg"), lower = Fx.Find(model, name + "LowerLeg"),
                foot = Fx.Find(model, name + "Foot"), side = i == 0 ? -1 : 1,
            };
            leg.upperRest = leg.upper.localRotation;
            leg.lowerRest = leg.lower.localRotation;
            leg.footRest = leg.foot.localRotation;
            leg.footFrame = Quaternion.Inverse(root.rotation) * leg.foot.rotation;
            legs[i] = leg;
        }
        thigh = Vector3.Distance(legs[0].upper.position, legs[0].lower.position);
        shin = Vector3.Distance(legs[0].lower.position, legs[0].foot.position);
        ankle = legs[0].foot.position.y - root.position.y;
        hips = Mathf.Abs(root.InverseTransformPoint(legs[1].upper.position).x);
        Way = Vector3.forward;
    }

    // Стопа держит свою точку на полу (0 — левая, 1 — правая).
    public bool Planted(int foot) => !legs[foot].swinging && legs[foot].step < 0;

    // Перенос, загрузка, личная перемотка: стопы ставятся заново под тазом.
    public void Reset() => ready = false;

    // Тело падает: стопы возвращаются к позе модели.
    public void Relax()
    {
        ready = false;
        Speed = Swing = 0;
        foreach (var leg in legs) leg.foot.localRotation = leg.footRest;
    }

    Vector3 Hips()
    {
        var middle = (legs[0].upper.position + legs[1].upper.position) / 2;
        middle.y = root.position.y;
        return middle;
    }

    Vector3 Under(Leg leg, float wide) => Hips() + root.right * (leg.side * (hips + wide)) + root.forward * (leg.side < 0 ? 0.07f : -0.05f);

    // Пол под точкой: ступени и пандус, но не дальше локтя от корня героя.
    float Floor(Vector3 at)
    {
        var from = new Vector3(at.x, root.position.y + 0.6f, at.z);
        var best = float.MinValue;
        foreach (var hit in Physics.RaycastAll(from, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore))
            if (!hit.transform.IsChildOf(root) && hit.collider.GetComponentInParent<IDamageable>() == null) best = Mathf.Max(best, hit.point.y);
        return best > float.MinValue && Mathf.Abs(best - root.position.y) < 0.42f ? best : root.position.y;
    }

    void Place()
    {
        ready = true;
        last = root.position;
        Speed = drop = Swing = 0;
        Walking = false;
        phase = 0;
        foreach (var leg in legs)
        {
            leg.at = leg.from = Under(leg, 0.02f);
            leg.yaw = root.eulerAngles.y;
            leg.lift = leg.pitch = 0;
            leg.swinging = false;
            leg.step = -1;
        }
    }

    public void Tick(float dt)
    {
        if (!ready) { Place(); return; }
        if (dt <= 0) return; // время стоит или пауза: стопы там же
        var moved = root.position - last;
        moved.y = 0;
        last = root.position;
        if (moved.magnitude > 1f) { Place(); return; }
        var speed = moved.magnitude / dt;
        Speed = Mathf.Lerp(Speed, speed, 1f - Mathf.Exp(-16f * dt));
        var walking = speed > 0.3f;
        if (walking) Way = Vector3.Slerp(Walking ? Way : moved.normalized, moved.normalized, 1f - Mathf.Exp(-20f * dt)).normalized;

        var local = root.InverseTransformDirection(Way);
        var side = Mathf.Abs(local.x);
        var back = Mathf.Clamp01(-local.z);
        var run = Mathf.InverseLerp(4.9f, 6.6f, Speed);
        // Путь стопы по земле за опору и длина полного цикла (два шага). Вбок и назад шаг короче и чаще.
        var reach = Mathf.Lerp(Mathf.Lerp(0.72f, 0.84f, run), 0.46f, side) * (1f - 0.22f * back) * size;
        var cycle = Mathf.Clamp(1.05f + 0.3f * Speed, 1.35f, 3.1f) * Mathf.Lerp(1f, 0.6f, side) * (1f - 0.2f * back) * size;
        var duty = Mathf.Clamp(reach / cycle, 0.2f, 0.6f);
        var wide = 0.02f + 0.15f * side; // вбок ноги расставлены шире и не перекрещиваются

        if (walking && !Walking)
        {
            // Старт: та стопа, что впереди по ходу, остаётся опорой, другая сразу идёт вперёд.
            var first = Vector3.Dot(legs[0].at - Hips(), Way) >= Vector3.Dot(legs[1].at - Hips(), Way) ? 0 : 1;
            phase = Mathf.Repeat(duty * 0.5f - first * 0.5f, 1f);
            var other = legs[1 - first];
            legs[first].swinging = false;
            legs[first].step = other.step = -1;
            other.swinging = true;
            other.from = other.at;
            other.start = Mathf.Repeat(phase + (1 - first) * 0.5f, 1f);
        }
        Walking = walking;

        if (walking) phase = Mathf.Repeat(phase + moved.magnitude / cycle, 1f);
        for (var i = 0; i < 2; i++)
        {
            var leg = legs[i];
            if (leg.step >= 0)
            {
                // Подшаг: короткая дуга из прежней точки под таз.
                leg.step = Mathf.Min(1f, leg.step + dt / StepTime);
                var k = Mathf.SmoothStep(0, 1, leg.step);
                leg.at = Vector3.Lerp(leg.from, Under(leg, wide), k);
                leg.lift = Mathf.Sin(Mathf.PI * leg.step) * 0.09f;
                leg.pitch = Mathf.Sin(Mathf.PI * 2f * leg.step) * 9f;
                leg.yaw = Mathf.LerpAngle(leg.yaw, root.eulerAngles.y, k);
                if (leg.step >= 1f) leg.step = -1;
                continue;
            }
            if (!walking)
            {
                if (leg.swinging) { Step(leg); continue; }
                var off = leg.at - Under(leg, wide);
                off.y = 0;
                var twisted = Mathf.Abs(Mathf.DeltaAngle(leg.yaw, root.eulerAngles.y));
                if ((off.magnitude > 0.2f || twisted > 40f) && legs[1 - i].step < 0) Step(leg);
                else { leg.lift = Mathf.MoveTowards(leg.lift, 0, dt); leg.pitch = Mathf.MoveTowards(leg.pitch, 0, dt * 120f); }
                continue;
            }
            var p = Mathf.Repeat(phase + i * 0.5f, 1f);
            var target = Hips() + root.right * (leg.side * (hips + wide));
            if (leg.swinging && p < duty)
            {
                // Постановка: пятка встаёт впереди таза, дальше стопа не движется.
                leg.swinging = false;
                leg.at = target + Way * (reach * 0.5f);
                leg.yaw = root.eulerAngles.y;
            }
            else if (!leg.swinging && p >= duty)
            {
                leg.swinging = true;
                leg.from = leg.at;
                leg.start = p;
            }
            if (leg.swinging)
            {
                var s = leg.share = Mathf.InverseLerp(leg.start, 1f, p);
                var land = target + Way * (reach * 0.5f + (1f - p) * cycle);
                leg.at = Vector3.Lerp(leg.from, land, Mathf.SmoothStep(0, 1, s));
                leg.lift = Mathf.Sin(Mathf.PI * Mathf.Pow(s, 0.8f)) * Mathf.Lerp(0.13f, 0.3f, run) * size;
                leg.pitch = Mathf.Sin(Mathf.PI * 2f * s) * Mathf.Lerp(18f, 34f, run) - 8f * s * s;
                leg.yaw = Mathf.LerpAngle(leg.yaw, root.eulerAngles.y, s);
            }
            else
            {
                leg.lift = 0;
                var q = p / duty;
                leg.pitch = q < 0.2f ? Mathf.Lerp(-9f, 0, q / 0.2f) : q > 0.72f ? (q - 0.72f) / 0.28f * 22f : 0; // пятка, вся стопа, толчок носком
                // Резкий поворот или смена направления: стопа не тянется за тазом, а переставляется.
                var far = leg.at - target;
                far.y = 0;
                if (far.magnitude > reach * 0.5f + 0.3f) { leg.swinging = true; leg.from = leg.at; leg.start = p; }
            }
        }
        var ahead = (root.InverseTransformPoint(legs[1].at).z - root.InverseTransformPoint(legs[0].at).z) / 0.75f;
        Swing = Mathf.Lerp(Swing, Mathf.Clamp(ahead, -1f, 1f) * Mathf.Clamp01(Speed / 2.5f), 1f - Mathf.Exp(-14f * dt));
    }

    static void Step(Leg leg)
    {
        leg.swinging = false;
        leg.from = leg.at;
        leg.step = 0;
    }

    Vector3 Ankle(Leg leg)
    {
        // Поднятая на носок стопа поворачивается вокруг щиколотки: приподнимаем её, чтобы носок не ушёл в пол.
        var heel = leg.pitch > 0 ? Mathf.Sin(leg.pitch * Mathf.Deg2Rad) * 0.13f : 0;
        return new Vector3(leg.at.x, Floor(leg.at) + ankle + leg.lift + heel, leg.at.z);
    }

    // Насколько опустить таз, чтобы обе опорные стопы доставались. Вызывать по позе без этого опускания.
    public float Drop(float dt)
    {
        if (!ready) Place();
        var length = (thigh + shin) * 0.996f;
        var need = 0f;
        foreach (var leg in legs)
        {
            var hip = leg.upper.position;
            var foot = Ankle(leg);
            var flat = new Vector2(hip.x - foot.x, hip.z - foot.z).magnitude;
            var tall = Mathf.Sqrt(Mathf.Max(0.04f, length * length - flat * flat));
            var over = hip.y - foot.y - tall;
            // Свободная нога начинает тянуть таз вниз только перед самой постановкой.
            need = Mathf.Max(need, over * (leg.swinging ? leg.share * leg.share * leg.share : 1f));
        }
        need = Mathf.Clamp(need, 0, 0.32f);
        drop = need > drop || dt <= 0 ? need : Mathf.MoveTowards(drop, need, dt * 1.5f); // вниз сразу, обратно — мягко
        return drop;
    }

    // weight 1 — ноги целиком стоят по шагу; меньше — подмешаны к позе, заданной до вызова (рывок).
    public void Pose(float weight)
    {
        foreach (var leg in legs)
        {
            var keptUpper = leg.upper.localRotation;
            var keptLower = leg.lower.localRotation;
            leg.upper.localRotation = leg.upperRest;
            leg.lower.localRotation = leg.lowerRest;
            leg.foot.localRotation = leg.footRest;
            var hip = leg.upper.position;
            var goal = Ankle(leg);
            var to = goal - hip;
            var far = Mathf.Clamp(to.magnitude, Mathf.Abs(thigh - shin) + 0.01f, (thigh + shin) * 0.999f);
            var dir = to.normalized;
            var bend = Vector3.ProjectOnPlane(root.forward, dir).normalized; // колено смотрит вперёд
            var cos = Mathf.Clamp((thigh * thigh + far * far - shin * shin) / (2f * thigh * far), -1f, 1f);
            var knee = hip + dir * (thigh * cos) + bend * (thigh * Mathf.Sqrt(1f - cos * cos));
            leg.upper.rotation = Quaternion.FromToRotation(leg.lower.position - hip, knee - hip) * leg.upper.rotation;
            leg.lower.rotation = Quaternion.FromToRotation(leg.foot.position - leg.lower.position, hip + dir * far - leg.lower.position) * leg.lower.rotation;
            leg.foot.rotation = Quaternion.Euler(0, leg.yaw, 0) * Quaternion.Euler(leg.pitch, 0, 0) * leg.footFrame;
            if (weight >= 1f) continue;
            leg.upper.localRotation = Quaternion.Slerp(keptUpper, leg.upper.localRotation, weight);
            leg.lower.localRotation = Quaternion.Slerp(keptLower, leg.lower.localRotation, weight);
        }
    }
}

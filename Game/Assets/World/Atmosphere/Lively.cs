using System.Linq;
using UnityEngine;

// Живой человек: дышит, переминается, поворачивается к герою, жестикулирует в разговоре и шагает.
// Шаг читается по тому, как сдвинулся корень, поэтому одинаково работает для Patrol на улице и фигур в кат-сценах.
public class Lively : MonoBehaviour
{
    public const float Far = 30f, Notice = 3.2f, Turn = 55f, Stride = 5.5f;
    public static Transform Speaker; // с кем сейчас разговаривают

    public string manner = ""; // "nervous" — оглядывается и вздрагивает; "echo" — дёргается, как заевшая запись; "bed" — лежит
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
    float time, stride, gait, look, swing;
    bool ready;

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
        gait = Offer = 0;
    }

    void LateUpdate()
    {
        var eye = Camera.main;
        if (eye && (eye.transform.position - transform.position).sqrMagnitude > Far * Far) return;
        var hero = PlayerController.Current;
        var talking = Speaker && Speaker == transform.root && Main.I && Main.I.UI.Talking;
        Step(Time.deltaTime * Mathf.Max(0, WorldClock.Rate), hero ? hero.transform.position : (Vector3?)null, talking);
    }

    public void Step(float dt, Vector3? hero, bool talking)
    {
        Init();
        if (dt <= 0) return; // время остановлено: поза замирает
        time += dt;
        var at = transform.parent.position;
        var moved = new Vector2(at.x - last.x, at.z - last.z).magnitude;
        last = at;
        if (moved > 1f) moved = 0;
        var walking = moved / dt > 0.15f;
        gait = Mathf.MoveTowards(gait, walking ? 1 : 0, dt * 4f);
        stride += moved * Stride;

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
        var step = Mathf.Sin(stride);
        var skirt = !legLeft.t || kneeLeft.t; // платье: шаг читается ещё и по качанию юбки
        var talk = talking ? 1f : 0f;
        if (manner == "bed")
        {
            // Лежит: грудь ходит, руки не находят покоя.
            transform.localScale = new Vector3(1, 1, 1 + breath * 0.02f);
            var side = transform.right;
            armLeft.Pose(side, -14f - Mathf.PerlinNoise(t * 0.9f, 0.2f) * 28f - talk * 20f);
            armRight.Pose(side, -10f - Mathf.PerlinNoise(0.7f, t * 1.1f) * 34f - talk * (18f + Mathf.Sin(t * 3.1f) * 12f));
            return;
        }
        var tremble = nervous ? Mathf.Sin(t * 23f) * 0.5f : 0;

        transform.localRotation = turned * Quaternion.Euler(
            gait * 4f + talk * Mathf.Sin(t * 4.1f) * 1.4f + breath * 0.35f,
            look + talk * Mathf.Sin(t * 1.3f) * 4f,
            shift * 1.3f * (1 - gait) + step * (skirt ? 3.5f : 1.2f) * gait + tremble);
        transform.localPosition = rest + Vector3.up * (Mathf.Abs(step) * 0.035f * gait);
        transform.localScale = new Vector3(1, 1 + breath * 0.006f, 1);

        var axis = transform.right;
        var reach = skirt ? 17f : 22f;
        legLeft.Pose(axis, step * reach * gait);
        legRight.Pose(axis, -step * reach * gait);
        kneeLeft.Pose(axis, Mathf.Max(0, -Mathf.Cos(stride)) * 28f * gait);
        kneeRight.Pose(axis, Mathf.Max(0, Mathf.Cos(stride)) * 28f * gait);
        swing = -step * (skirt ? 10f : 16f) * gait;
        var idle = (1 - gait) * 2.5f;
        armLeft.Pose(axis, swing + Mathf.Sin(t * 1.15f) * idle - talk * Mathf.Max(0, Mathf.Sin(t * 1.9f)) * 22f);
        var right = -swing + Mathf.Sin(t * 1.15f + 2f) * idle - talk * (22f + Mathf.Sin(t * 3.1f) * 16f);
        if (nervous) right -= Mathf.Max(0, Mathf.Sin(t * 0.8f) - 0.7f) * 120f; // то и дело поправляет рукав
        armRight.Pose(axis, Offer > 0 ? -Offer : right);

        // Подвешенное качается с запаздыванием и стремится к отвесу.
        lantern.Pose(axis, swing * 0.7f + Mathf.Sin(t * 2.3f) * (3f + gait * 9f));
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
    }
}

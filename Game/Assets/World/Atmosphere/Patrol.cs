using UnityEngine;

// Человек ходит по улице между двумя точками и стоит на концах. Герой рядом — останавливается
// и поворачивается к нему, чтобы с ним можно было поговорить. Остановленное время замораживает.
public class Patrol : MonoBehaviour
{
    public const float Notice = 2.8f, Pause = 2.5f, Turn = 240f, Swing = 22f;

    public Vector3 from, to;
    public float speed = 0.9f;

    Transform legLeft, legRight, armLeft, armRight;
    Quaternion restLeft, restRight, hangLeft, hangRight;
    float wait, stride;
    bool back;

    void Start()
    {
        legLeft = Fx.Find(transform, "Leg_L");
        legRight = Fx.Find(transform, "Leg_R");
        if (legLeft) restLeft = legLeft.localRotation;
        if (legRight) restRight = legRight.localRotation;
        armLeft = Fx.Find(transform, "Arm_L");
        armRight = Fx.Find(transform, "Arm_R");
        if (armLeft) hangLeft = armLeft.localRotation;
        if (armRight) hangRight = armRight.localRotation;
    }

    void Update()
    {
        if (Main.I && Main.I.Frozen) return;
        var hero = PlayerController.Current;
        Step(Time.deltaTime * Mathf.Max(0, WorldClock.Rate), hero ? hero.transform.position : (Vector3?)null);
    }

    public void Step(float dt, Vector3? hero)
    {
        if (dt <= 0) return;
        var near = hero.HasValue && Vector3.Distance(hero.Value, transform.position) < Notice;
        var way = (back ? from : to) - transform.position;
        way.y = 0;
        var walking = false;
        if (!near)
        {
            if (wait > 0)
            {
                if ((wait -= dt) <= 0) back = !back;
            }
            else if (way.magnitude > 0.05f)
            {
                transform.position += way.normalized * Mathf.Min(way.magnitude, speed * dt);
                walking = true;
            }
            else wait = Pause;
        }
        var look = near ? hero.Value - transform.position : walking ? way : Vector3.zero;
        look.y = 0;
        if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), Turn * dt);
        stride = walking ? stride + dt * speed * 5.5f : 0;
        Leg(legLeft, restLeft, Mathf.Sin(stride) * Swing);
        Leg(legRight, restRight, -Mathf.Sin(stride) * Swing);
        Leg(armLeft, hangLeft, -Mathf.Sin(stride) * Swing * 0.6f);
        Leg(armRight, hangRight, Mathf.Sin(stride) * Swing * 0.6f);
    }

    void Leg(Transform leg, Quaternion rest, float angle)
    {
        if (!leg) return;
        leg.localRotation = rest;
        leg.Rotate(transform.right, angle, Space.World);
    }
}

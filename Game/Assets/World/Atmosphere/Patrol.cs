using UnityEngine;

// Человек ходит по улице между двумя точками и стоит на концах. Герой рядом — останавливается
// и поворачивается к нему, чтобы с ним можно было поговорить. Остановленное время замораживает.
public class Patrol : MonoBehaviour
{
    public const float Notice = 2.8f, Pause = 2.5f, Turn = 240f;

    public Vector3 from, to;
    public float speed = 0.9f;

    float wait;
    bool back;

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
        var walking = false; // ноги и руки ведёт Lively по тому, как сдвинулся корень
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
    }
}

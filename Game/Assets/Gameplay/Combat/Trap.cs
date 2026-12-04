using UnityEngine;

// Качающееся лезвие: ранит при касании, останавливается и замедляется временем.
public class Trap : MonoBehaviour
{
    public Vector3 travel = new Vector3(4f, 0, 0);
    public float speed = 2.2f, damage = 15f, reach = 0.8f;
    TimeAffected clock;
    Vector3 home;
    float phase, rest;
    bool ready, held;

    void Update() => Tick(Time.deltaTime, PlayerController.Current);

    public void Tick(float dt, PlayerController player)
    {
        if (!ready)
        {
            ready = true;
            home = transform.position;
            clock = GetComponent<TimeAffected>();
            if (!clock) clock = gameObject.AddComponent<TimeAffected>();
        }
        var own = clock.Step(dt);
        if (own <= 0)
        {
            if (!held) Fx.Sparks(transform.position, Fx.Past, 10, 2f); // время схватило лезвие
            held = true;
            return;
        }
        held = false;
        phase += own * speed;
        rest -= own;
        transform.position = home + travel * Mathf.Sin(phase);
        if (rest > 0 || !player || !player.InPlay) return;
        var away = player.transform.position - transform.position;
        away.y = 0;
        if (away.magnitude > reach || !player.TakeDamage(damage)) return;
        rest = 1f;
    }
}

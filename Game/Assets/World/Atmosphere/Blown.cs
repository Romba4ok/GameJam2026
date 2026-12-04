using UnityEngine;

// Листок на сквозняке: порывами ползёт по полу, подпрыгивает, переворачивается и возвращается с другого края.
public class Blown : MonoBehaviour
{
    public Vector3 travel = new Vector3(3f, 0, 0.6f);
    public float speed = 0.25f, hop = 0.18f;
    Vector3 home;
    Quaternion rest;
    float along, time;

    void Start()
    {
        home = transform.localPosition;
        rest = transform.localRotation;
        time = home.x * 3.1f + home.z * 1.7f;
        along = Mathf.Repeat(time * 0.37f, 1f);
    }

    void Update()
    {
        var dt = Time.deltaTime * Mathf.Max(0, WorldClock.Rate);
        time += dt;
        var gust = Mathf.Max(0, Mathf.Sin(time * 0.9f) + Mathf.Sin(time * 0.37f) * 0.6f - 0.35f);
        along = Mathf.Repeat(along + dt * speed * gust, 1f);
        var lift = Mathf.Abs(Mathf.Sin(time * 5f)) * hop * Mathf.Min(1f, gust);
        // У краёв пути листок мал: перескок в начало не бросается в глаза.
        transform.localScale = Vector3.one * Mathf.Clamp01(Mathf.Min(along, 1f - along) * 8f);
        transform.localPosition = home + travel * (along - 0.5f) + Vector3.up * lift;
        transform.localRotation = rest * Quaternion.Euler(lift * 260f, along * 540f, lift * 120f);
    }
}

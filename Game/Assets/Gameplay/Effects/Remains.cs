using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

// То, что осталось от врага или якоря: логика уже убрана, а вид доигрывает гибель, оседает в пол и исчезает.
// Идёт по времени мира: в остановленном времени гибель замирает на полпути.
public class Remains : MonoBehaviour
{
    public const float Sink = 0.8f, Gravity = 9f;
    public float Life = 2.6f;
    public Action<float> Pose; // поза тела по возрасту в секундах
    public Transform Body { get; private set; }
    public float Age { get; private set; }
    TimeAffected clock;
    float floor;
    readonly List<(Transform t, Vector3 velocity, Vector3 spin)> flying = new List<(Transform, Vector3, Vector3)>();
    (Light light, float bright)[] lights;

    public static Remains Take(GameObject owner, Transform body)
    {
        var go = new GameObject("Remains " + owner.name);
        SceneManager.MoveGameObjectToScene(go, owner.scene);
        go.transform.SetPositionAndRotation(owner.transform.position, owner.transform.rotation);
        body.SetParent(go.transform, true);
        var remains = go.AddComponent<Remains>();
        remains.Body = body;
        remains.floor = go.transform.position.y;
        remains.clock = go.AddComponent<TimeAffected>();
        remains.lights = go.GetComponentsInChildren<Light>().Select(l => (l, l.intensity)).ToArray();
        return remains;
    }

    // Часть отрывается и падает на пол.
    public void Fling(Transform part, Vector3 velocity)
    {
        if (!part) return;
        part.SetParent(transform, true);
        flying.Add((part, velocity, UnityEngine.Random.onUnitSphere * 420f));
    }

    void Update() => Step(Time.deltaTime);

    public void Step(float dt)
    {
        var own = clock.Step(dt);
        if (own <= 0) return;
        Age += own;
        Pose?.Invoke(Age);
        for (var i = flying.Count - 1; i >= 0; i--)
        {
            var (t, velocity, spin) = flying[i];
            velocity.y -= Gravity * own;
            var at = t.position + velocity * own;
            t.Rotate(spin * own, Space.World);
            var landed = velocity.y < 0 && at.y <= floor + 0.08f;
            if (landed) at.y = floor + 0.08f;
            t.position = at;
            if (landed) flying.RemoveAt(i);
            else flying[i] = (t, velocity, spin);
        }
        var gone = Mathf.Clamp01((Age - (Life - Sink)) / Sink);
        var place = transform.position;
        place.y = floor - 1.5f * gone * gone;
        transform.position = place;
        foreach (var (light, bright) in lights)
            if (light) light.intensity = bright * Mathf.Clamp01(1f - Age / (Life - Sink));
        if (Age >= Life) Fx.Remove(gameObject);
    }
}

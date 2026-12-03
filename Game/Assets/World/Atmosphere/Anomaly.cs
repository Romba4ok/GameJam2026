using UnityEngine;

// Временная аномалия: обломки и шестерни неестественно кружат, свет пульсирует.
public class Anomaly : MonoBehaviour
{
    public float lift = 0.18f, turn = 22f;
    Vector3[] rest;
    Light glow;
    float intensity, phase;

    void Start()
    {
        rest = new Vector3[transform.childCount];
        for (var i = 0; i < rest.Length; i++) rest[i] = transform.GetChild(i).localPosition;
        glow = GetComponent<Light>();
        if (glow) intensity = glow.intensity;
        phase = transform.position.z;
    }

    void Update()
    {
        var dt = Time.deltaTime * WorldClock.Rate;
        phase += dt;
        for (var i = 0; i < rest.Length; i++)
        {
            var child = transform.GetChild(i);
            child.localPosition = Quaternion.Euler(0, phase * turn * (i % 2 == 0 ? 1f : -0.6f), 0) * rest[i]
                                  + Vector3.up * Mathf.Sin(phase * 1.3f + i * 2.1f) * lift;
            child.Rotate(new Vector3(17, 31, 11) * dt * (1 + i % 3), Space.Self);
        }
        if (glow) glow.intensity = intensity * (0.75f + 0.25f * Mathf.Sin(phase * 2.4f));
    }
}

using UnityEngine;

// Призраки эха мерцают и чуть всплывают, как остаточное изображение.
public class Shimmer : MonoBehaviour
{
    Vector3 rest;
    Light glow;

    void Start()
    {
        rest = transform.localPosition;
        glow = GetComponent<Light>();
    }

    void Update()
    {
        var wave = Mathf.Sin(Time.time * 2.2f) * 0.5f + Mathf.PerlinNoise(Time.time * 9f, 0.5f) - 0.5f;
        transform.localPosition = rest + new Vector3(wave * 0.012f, Mathf.Sin(Time.time * 1.1f) * 0.04f, 0);
        if (glow) glow.intensity = 1.1f + wave * 0.5f;
    }
}

using UnityEngine;

// Неровное пламя свечи или лампы: меняет яркость света и размер язычка.
public class Flicker : MonoBehaviour
{
    public float amount = 0.18f, speed = 7f;
    Light lamp;
    Vector3 scale;
    float intensity, phase;

    void Start()
    {
        lamp = GetComponent<Light>();
        scale = transform.localScale;
        if (lamp) intensity = lamp.intensity;
        phase = transform.position.x * 3.1f + transform.position.z * 5.3f;
    }

    void Update()
    {
        phase += Time.deltaTime * speed * WorldClock.Rate;
        var wave = (Mathf.PerlinNoise(phase, 0.37f) - 0.5f) * 2f * amount;
        if (lamp) lamp.intensity = intensity * (1f + wave);
        else transform.localScale = new Vector3(scale.x, scale.y * (1f + wave), scale.z);
    }
}

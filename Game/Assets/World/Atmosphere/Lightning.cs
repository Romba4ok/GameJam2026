using UnityEngine;

// Молния за окном: редкая двойная вспышка. Остановленное время держит грозу.
[RequireComponent(typeof(Light))]
public class Lightning : MonoBehaviour
{
    public float peak = 5f;
    Light flash;
    float wait = 5f, since = 1f;

    void Start() => flash = GetComponent<Light>();

    void Update()
    {
        var dt = Time.deltaTime * Mathf.Max(0, WorldClock.Rate);
        since += dt;
        if ((wait -= dt) <= 0)
        {
            wait = Random.Range(7f, 18f);
            since = 0;
        }
        flash.intensity = since < 0.08f || since > 0.18f && since < 0.3f ? peak * (1f - since * 2.5f) : 0f;
    }
}

using UnityEngine;

// Рычаг, защёлка или опора дёргается, когда за неё берутся, и встаёт на место.
public class Nudge : MonoBehaviour
{
    public const float Length = 0.7f;
    Quaternion rest;
    float age;

    public static void Rock(Transform thing)
    {
        if (!thing) return;
        if (!thing.TryGetComponent<Nudge>(out var nudge))
        {
            nudge = thing.gameObject.AddComponent<Nudge>();
            nudge.rest = thing.localRotation;
        }
        nudge.age = 0;
    }

    void Update()
    {
        age += Time.deltaTime;
        var k = Mathf.Clamp01(age / Length);
        transform.localRotation = rest * Quaternion.Euler(Mathf.Sin(k * Mathf.PI * 3f) * 16f * (1f - k), 0, 0);
        if (k >= 1f) Destroy(this);
    }
}

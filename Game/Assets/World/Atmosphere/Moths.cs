using UnityEngine;

// Мотыльки у фонаря: вьются по ломаным кругам и замирают вместе с миром.
public class Moths : MonoBehaviour
{
    float time;

    void Update()
    {
        var eye = Camera.main;
        if (!eye || (eye.transform.position - transform.position).sqrMagnitude > Lively.Far * Lively.Far) return;
        time += Time.deltaTime * Mathf.Max(0, WorldClock.Rate);
        for (var i = 0; i < transform.childCount; i++)
        {
            var moth = transform.GetChild(i);
            var t = time + i * 2.3f + transform.position.z;
            moth.localPosition = new Vector3(Mathf.Sin(t * (2.1f + i * 0.7f)) * 0.55f, Mathf.Sin(t * (3.4f + i)) * 0.24f, Mathf.Cos(t * (1.7f + i * 0.5f)) * 0.55f);
            moth.rotation = eye.transform.rotation * Quaternion.Euler(Mathf.Sin(t * 38f) * 65f, 0, Mathf.Sin(t * 5f) * 40f); // крылышки мелькают
        }
    }
}

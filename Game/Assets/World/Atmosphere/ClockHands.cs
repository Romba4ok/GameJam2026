using UnityEngine;

// Стрелка настенных часов: тикает рывками и подчиняется времени. Остановившиеся часы имеют period = 0.
public class ClockHands : MonoBehaviour
{
    public float period = 60f; // секунд на полный круг
    Quaternion rest;
    float time;

    void Start()
    {
        rest = transform.localRotation;
        time = Mathf.Repeat(transform.position.x * 11f + transform.position.z * 7f, 60f);
    }

    void Update()
    {
        if (period <= 0) return;
        time += Time.deltaTime * WorldClock.Rate;
        transform.localRotation = rest * Quaternion.Euler(0, 0, -Mathf.Floor(time) / period * 360f);
    }
}

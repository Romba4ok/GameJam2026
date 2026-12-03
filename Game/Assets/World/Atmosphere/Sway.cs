using UnityEngine;

// Лёгкое покачивание: шторы, подвесные лампы, маятники.
public class Sway : MonoBehaviour
{
    public Vector3 axis = Vector3.forward;
    public float angle = 2f, speed = 1f;
    Quaternion rest;
    float phase;

    void Start()
    {
        rest = transform.localRotation;
        phase = transform.position.x * 1.7f + transform.position.z * 0.9f;
    }

    void Update()
    {
        phase += Time.deltaTime * speed * WorldClock.Rate;
        transform.localRotation = rest * Quaternion.AngleAxis(Mathf.Sin(phase) * angle, axis);
    }
}

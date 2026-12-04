using UnityEngine;

// Маятник лечебницы: качается на каждый звонок. Движение видно и без звука.
public class Pendulum : MonoBehaviour
{
    public float angle = 28f;
    float target, current;

    public void Swing(int side) => target = side * angle;

    void Update()
    {
        current = Mathf.MoveTowards(current, target, 120f * Time.unscaledDeltaTime);
        if (Mathf.Approximately(current, target)) target = 0;
        transform.localRotation = Quaternion.Euler(0, 0, current);
    }
}

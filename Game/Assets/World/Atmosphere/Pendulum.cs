using UnityEngine;

// Маятник лечебницы: качается на каждый звонок. Движение видно и без звука.
public class Pendulum : MonoBehaviour
{
    public float angle = 28f;
    public Transform[] bells; // левый и правый колокол над маятником
    float target, current, left, right;

    // Эхо звучит и качает маятник, но колокол при нём неподвижен.
    public void Swing(int side, bool echo = false)
    {
        target = side * angle;
        if (echo) return;
        if (side < 0) left = 1f;
        else right = 1f;
    }

    void Rock(int i, ref float force, float dt)
    {
        if (bells == null || i >= bells.Length || !bells[i]) return;
        force = Mathf.MoveTowards(force, 0, dt / 1.4f);
        bells[i].localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.unscaledTime * 17f) * 24f * force * force);
    }

    void Update()
    {
        current = Mathf.MoveTowards(current, target, 120f * Time.unscaledDeltaTime);
        if (Mathf.Approximately(current, target)) target = 0;
        transform.localRotation = Quaternion.Euler(0, 0, current);
        Rock(0, ref left, Time.unscaledDeltaTime);
        Rock(1, ref right, Time.unscaledDeltaTime);
    }
}

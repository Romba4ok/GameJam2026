using UnityEngine;

// Всё, чем управляет время: враги, снаряды, ловушки, механизмы.
public class TimeAffected : MonoBehaviour
{
    public enum TimeState { Normal, Slowed, Frozen }

    float frozen, slowed; // личные эффекты временных пуль

    public TimeState State => TimeController.Stopped || frozen > 0 ? TimeState.Frozen :
        TimeController.Slowed || slowed > 0 ? TimeState.Slowed : TimeState.Normal;
    public bool Frozen => State == TimeState.Frozen;
    public float Scale => State == TimeState.Frozen ? 0f : State == TimeState.Slowed ? GameplayConfig.Current.slowFactor : 1f;

    public void Freeze(float seconds) => frozen = Mathf.Max(frozen, seconds);
    public void Slow(float seconds) => slowed = Mathf.Max(slowed, seconds);

    // Возвращает время, прошедшее для самого объекта.
    public float Step(float dt)
    {
        var own = dt * Scale;
        frozen = Mathf.Max(0, frozen - dt);
        slowed = Mathf.Max(0, slowed - dt);
        return own;
    }
}

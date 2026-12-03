using UnityEngine;

// Центральные часы мира. Игрок, камера и интерфейс им не подчиняются.
public static class TimeController
{
    public static float StopLeft { get; private set; }
    public static float SlowLeft { get; private set; }
    public static bool Stopped => StopLeft > 0;
    public static bool Slowed => SlowLeft > 0;

    public static void Stop(float seconds) => StopLeft = Mathf.Max(StopLeft, seconds);
    public static void Slow(float seconds) => SlowLeft = Mathf.Max(SlowLeft, seconds);

    public static void Tick(float dt)
    {
        StopLeft = Mathf.Max(0, StopLeft - dt);
        SlowLeft = Mathf.Max(0, SlowLeft - dt);
    }

    public static void Clear() => StopLeft = SlowLeft = 0;
}

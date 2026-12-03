// Ход декоративного времени: замирает при остановке, тянется при замедлении, идёт назад сразу после перемотки.
public static class WorldClock
{
    public const float RewindShow = 1.2f;

    public static bool Rewinding => PlayerController.Current && UnityEngine.Time.unscaledTime - PlayerController.Current.LastRewind < RewindShow;
    public static float Rate => Rewinding ? -4f : TimeController.Stopped ? 0f : TimeController.Slowed ? GameplayConfig.Current.slowFactor : 1f;
}

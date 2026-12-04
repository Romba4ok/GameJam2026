using UnityEngine;

public enum ExpiredState { Hidden, Entering, Waiting, Rewinding, Loading }

// Разметка экрана «Время истекло» в пикселях референса image/time_expired.png (1672x941) и порядок его этапов.
public static class ExpiredLayout
{
    // Секунды: мир ещё движется, когда появляется кнопка, сколько идёт перемотка, с какого мига повтор можно пропустить.
    public const float WorldStops = 0.8f, Ready = 2.5f, Rewind = 1.7f, SkipFrom = 0.8f;

    public static readonly Rect Clock = new Rect(540, 150, 600, 540), Line = new Rect(472, 132, 720, 22),
        Button = new Rect(554, 819, 565, 72), ButtonArt = new Rect(534, 798, 605, 113), Pin = new Rect(801, 391, 60, 60);
    public static readonly Vector2 Pivot = new Vector2(831, 421);
    public const float CentreX = 838, TitleY = 72, CycleY = 700, LostY = 759, ButtonY = 853;
    public const float HandWidth = 40, HandHeight = 540, MinuteAngle = 60.4f, HourAngle = 37.8f, EchoAngle = 19.7f;

    // Осколки там, где застыли на макете, и смещение к своему месту на целом циферблате.
    public static readonly (Rect rest, Vector2 home)[] Fragments =
    {
        (new Rect(1016, 200, 88, 96), new Vector2(-36, 28)),
        (new Rect(1090, 308, 36, 44), new Vector2(-44, 12)),
        (new Rect(556, 540, 58, 64), new Vector2(34, -22)),
        (new Rect(622, 602, 20, 22), new Vector2(26, -22)),
        (new Rect(950, 646, 24, 22), new Vector2(-8, -26)),
    };

    public static ExpiredState State(float sinceOpen, float sincePress) =>
        sincePress < 0 ? (sinceOpen < Ready ? ExpiredState.Entering : ExpiredState.Waiting)
        : sincePress < Rewind ? ExpiredState.Rewinding : ExpiredState.Loading;

    // Первый проигрыш досматривают; на повторных вступление пропускается после безопасной паузы.
    public static bool CanSkip(int cycle, float sinceOpen) => cycle > 1 && sinceOpen >= SkipFrom && sinceOpen < Ready;

    public static string Cycle(int number) => "Временной цикл: " + number.ToString("00");
    public static string Lost(int number) => "Потеряно фрагментов: " + number;

    // Вся композиция целиком в кадре без искажений; вокруг неё тот же чёрный цвет.
    public static Rect Frame(float width, float height)
    {
        var scale = Mathf.Min(width / MenuLayout.Width, height / MenuLayout.Height);
        return new Rect((width - MenuLayout.Width * scale) / 2f, (height - MenuLayout.Height * scale) / 2f, MenuLayout.Width * scale, MenuLayout.Height * scale);
    }
}

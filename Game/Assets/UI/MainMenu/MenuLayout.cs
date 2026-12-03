using System.Collections.Generic;
using UnityEngine;

// Разметка меню в пикселях референса image/menu.png (1672x941) и список клавиш для экрана «Управление».
public static class MenuLayout
{
    public const float Width = 1672, Height = 941;

    public static readonly Rect[] Buttons =
    {
        new Rect(66, 368, 492, 71), new Rect(66, 459, 492, 71), new Rect(66, 549, 492, 71), new Rect(66, 640, 492, 72), new Rect(66, 733, 492, 71),
    };
    public static readonly Rect Title = new Rect(56, 138, 928, 112), Line = new Rect(66, 249, 574, 13), Subtitle = new Rect(66, 264, 436, 44);

    // Экран настроек по image/settings.png: панель, строки ползунков, дорожка и ход регулятора.
    public static readonly Rect SettingsPanel = new Rect(235, 152, 1202, 622), SettingsBack = new Rect(294, 654, 290, 80);
    public static readonly float[] SliderRows = { 376, 467, 557 };
    public const float TrackFrom = 735, TrackTo = 1260, KnobFrom = 744, KnobTo = 1244;

    public static float KnobX(float value) => Mathf.Lerp(KnobFrom, KnobTo, value);
    public static float SliderValue(float x) => Mathf.Round(Mathf.InverseLerp(KnobFrom, KnobTo, x) * 100) / 100f;
    public static float Nudge(float value, int percent) => Mathf.Clamp(Mathf.RoundToInt(value * 100) + percent, 0, 100) / 100f;

    // Фон и меню: заполняют экран; на узких экранах прижаты к левому краю, на широких отцентрованы по высоте.
    public static Rect Cover(float width, float height)
    {
        var scale = Mathf.Max(width / Width, height / Height);
        return new Rect(0, width / Width > height / Height ? (height - Height * scale) / 2f : 0, Width * scale, Height * scale);
    }

    // Фон настроек: то же заполнение экрана, но по центру, под панелью.
    public static Rect Centred(float width, float height)
    {
        var rect = Cover(width, height);
        rect.x = (width - rect.width) / 2f;
        return rect;
    }

    // Панели настроек и диалоги: по центру, в масштабе фона, но самая широкая панель всегда помещается в кадр.
    public static Rect Panels(float width, float height)
    {
        var scale = Mathf.Min(Mathf.Max(width / Width, height / Height), width / 1340f, height / Height);
        return new Rect((width - Width * scale) / 2f, (height - Height * scale) / 2f, Width * scale, Height * scale);
    }

    public static readonly (string title, (string keys, string action, string[] used)[] rows)[] Controls =
    {
        ("Передвижение", new[]
        {
            ("W A S D", "Идти", new[] { "move_forward", "move_left", "move_backward", "move_right" }),
            ("Shift", "Бег", new[] { "sprint" }),
            ("Space", "Уклонение", new[] { "dodge" }),
        }),
        ("Взаимодействие", new[]
        {
            ("E", "Осмотреть, взять, открыть", new[] { "interact" }),
            ("T", "Эхо прошлого", new[] { "time_echo" }),
        }),
        ("Боевая система", new[]
        {
            ("ПКМ", "Прицел", new[] { "aim" }),
            ("ЛКМ", "Выстрел", new[] { "attack" }),
            ("R", "Перезарядка", new[] { "reload" }),
        }),
        ("Способности времени", new[]
        {
            ("Q", "Остановка времени", new[] { "time_stop" }),
            ("F", "Перемотка", new[] { "time_rewind" }),
            ("C", "Замедление", new[] { "time_slow" }),
            ("G", "Жертва: здоровье в энергию", new[] { "sacrifice" }),
            ("V", "Временные пули", new[] { "temporal_ammo" }),
            ("X", "Эхо выстрела", new[] { "echo_shot" }),
        }),
        ("Интерфейс", new[]
        {
            ("Tab", "Инвентарь", new[] { "inventory" }),
            ("J", "Журнал", new[] { "journal" }),
            ("K", "Квесты", new[] { "quest_log" }),
            ("Esc", "Пауза", new[] { "pause" }),
        }),
    };

    // Названия клавиш выше должны соответствовать настоящим назначениям: это проверяет тест.
    public static string KeyName(KeyCode key) => KeyNames.TryGetValue(key, out var name) ? name : key.ToString();

    static readonly Dictionary<KeyCode, string> KeyNames = new Dictionary<KeyCode, string>
    {
        [KeyCode.Mouse0] = "ЛКМ", [KeyCode.Mouse1] = "ПКМ", [KeyCode.LeftShift] = "Shift", [KeyCode.Escape] = "Esc",
    };
}

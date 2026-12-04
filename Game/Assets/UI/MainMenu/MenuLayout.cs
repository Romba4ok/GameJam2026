using System;
using System.Collections.Generic;
using UnityEngine;

// Разметка меню в пикселях референсов из image/ (1672x941) и строки экрана «Управление».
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
    public static readonly float[] SliderRows = { 352, 430, 508 };
    public const float ChoiceRow = 586; // строка переключателя под ползунками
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

    // Экран управления по image/controls.png: панель, таблица из шести видимых строк и кнопка «Назад».
    public static readonly Rect ControlsPanel = new Rect(342, 56, 987, 803), ControlsBack = new Rect(635, 744, 402, 70);
    public const float ListTop = 272, ListBottom = 689, FirstRow = 76, RowHeight = 68.2f, KeyColumn = 1042, KeyHeight = 50, KeyGap = 21;
    public const int VisibleRows = 6;

    // Первые шесть строк повторяют макет, остальные действия открываются прокруткой. Без действий — мышь (камера).
    public static readonly (string label, string[] actions)[] ControlRows =
    {
        ("Движение", new[] { "move_forward", "move_left", "move_backward", "move_right" }),
        ("Взаимодействие", new[] { "interact" }),
        ("Инвентарь", new[] { "inventory" }),
        ("Журнал", new[] { "journal" }),
        ("Замедлить время", new[] { "time_slow" }),
        ("Пауза", new[] { "pause" }),
        ("Бег", new[] { "sprint" }),
        ("Уклонение", new[] { "dodge" }),
        ("Камера", new string[0]),
        ("Прицеливание", new[] { "aim" }),
        ("Стрельба", new[] { "attack" }),
        ("Перезарядка", new[] { "reload" }),
        ("Удар тростью", new[] { "melee" }),
        ("Револьвер или трость в руку", new[] { "weapon_gun", "weapon_cane" }),
        ("Сменить оружие", new[] { "swap_weapon" }),
        ("Остановить время", new[] { "time_stop" }),
        ("Перемотать время", new[] { "time_rewind" }),
        ("Эхо прошлого", new[] { "time_echo" }),
        ("Эхо выстрела", new[] { "echo_shot" }),
        ("Временные пули", new[] { "temporal_ammo" }),
        ("Жертва: здоровье в энергию", new[] { "sacrifice" }),
        ("Квесты", new[] { "quest_log" }),
    };

    // Подписи клавиш берутся из настоящих назначений: поменяется Controls.Map — поменяется и экран.
    public static string[] Keys((string label, string[] actions) row) =>
        row.actions.Length == 0 ? new[] { "Мышь" } : Array.ConvertAll(row.actions, a => KeyName(Controls.Map[a]));

    public static float RowTop(int index) => ListTop + (index == 0 ? 0 : FirstRow + (index - 1) * RowHeight);
    public static int LastTopRow => Mathf.Max(0, ControlRows.Length - VisibleRows);
    // Прокрутка всегда ставит строку ровно под заголовки: иначе под ними торчала бы линия предыдущей.
    public static float RowScroll(int topRow) => RowTop(Mathf.Clamp(topRow, 0, LastTopRow)) - ListTop;
    public static float ScrollMax => RowScroll(LastTopRow);

    public static string KeyName(KeyCode key) => KeyNames.TryGetValue(key, out var name) ? name : key.ToString();

    static readonly Dictionary<KeyCode, string> KeyNames = new Dictionary<KeyCode, string>
    {
        [KeyCode.Mouse0] = "ЛКМ", [KeyCode.Mouse1] = "ПКМ", [KeyCode.Alpha1] = "1", [KeyCode.Alpha2] = "2", [KeyCode.LeftShift] = "Shift", [KeyCode.RightShift] = "Shift",
        [KeyCode.LeftControl] = "Ctrl", [KeyCode.RightControl] = "Ctrl", [KeyCode.Escape] = "Esc", [KeyCode.Return] = "Enter",
    };
}

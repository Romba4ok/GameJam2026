using System;
using System.Linq;
using UnityEngine;

// Экран «Управление» точно по image/controls.png: таблица настоящих назначений с прокруткой и латунные клавиши.
public partial class GameUI
{
    static readonly Color Cream = Hex("E4D2B5"), Engraved = Hex("17120C"), RailDim = Hex("3A2C1D"), Rail = Hex("98704A"), RailLight = Hex("DDBB80");

    GUIStyle keycap, sheet;
    float listAt, listGoal, backAt = -9f;
    int topRow;
    bool thumbHeld;

    void ResetControls()
    {
        topRow = 0;
        listAt = listGoal = 0;
        thumbHeld = false;
    }

    // Прокрутка на целые строки: клавишами, колесом и из самопроверки.
    public void ScrollControls(int rows)
    {
        var next = Mathf.Clamp(topRow + rows, 0, MenuLayout.LastTopRow);
        if (next == topRow) return;
        topRow = next;
        listGoal = MenuLayout.RowScroll(topRow);
    }

    // Вверх/вниз — список, Enter — «Назад» (Esc обрабатывается общим кодом панелей).
    void UpdateControls()
    {
        var step = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S) ? 1 : Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) ? -1 : 0;
        if (Input.GetKeyDown(KeyCode.PageDown)) step = MenuLayout.VisibleRows;
        if (Input.GetKeyDown(KeyCode.PageUp)) step = -MenuLayout.VisibleRows;
        if (step != 0) ScrollControls(step);
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            M.Sounds.Press();
            Back();
        }
    }

    void DrawControls(float shown)
    {
        var panel = MenuLayout.ControlsPanel;
        Shadow(panel, shown);
        if (sheet == null)
        {
            sheet = new GUIStyle();
            sheet.normal.background = MenuArt("controls_panel");
        }
        Stamp(sheet, panel, shown);

        var heading = Stage(300, 450);
        Words(new Rect(panel.x, 70, panel.width, 110), "Управление", 88, Cream, heading);
        Picture(MenuArt("controls_divider"), new Rect(535, 174, 600, 24), heading);
        Words(new Rect(430, 202, 300, 70), "Действие", 42, Cream, heading, TextAnchor.MiddleLeft);
        Words(new Rect(866, 201, 300, 70), "Клавиша", 42, Cream, heading);
        Picture(MenuArt("header_line"), new Rect(402, 268, 870, 9), heading);

        var active = Panel == "controls" && !Transitioning;
        ScrollInput(active);
        if (Event.current.type == EventType.Repaint) listAt = Mathf.Lerp(listAt, listGoal, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
        DrawRows();
        DrawRail(heading);
        // Щелчок по пустому месту вокруг таблицы закрывает экран.
        var e = Event.current;
        if (active && e.type == EventType.MouseDown && e.button == 0 && !MenuLayout.ControlsPanel.Contains(e.mousePosition))
        {
            e.Use();
            M.Sounds.Press();
            Back();
        }
    }

    void DrawRows()
    {
        // Окно списка: от линии под заголовками до нижней линии шестой строки, ниже уже начинается клавиша седьмой.
        var view = new Rect(402, 275, 870, MenuLayout.ListBottom + 1 - 275);
        GUI.BeginGroup(view);
        for (var i = 0; i < MenuLayout.ControlRows.Length; i++)
        {
            var top = MenuLayout.RowTop(i) - listAt - view.y;
            var height = MenuLayout.RowTop(i + 1) - MenuLayout.RowTop(i);
            if (top > view.height || top + height < -5) continue;
            // Строки проявляются по очереди сверху вниз.
            var order = Mathf.Clamp(i - topRow, 0, MenuLayout.VisibleRows - 1);
            var alpha = Stage(450 + order * 25, 575 + order * 25);
            var middle = top + height / 2f;
            var row = MenuLayout.ControlRows[i];
            Words(new Rect(437 - view.x, middle - 38.5f, 440, 70), row.label, 41, Cream, alpha, TextAnchor.MiddleLeft);
            DrawKeys(MenuLayout.Keys(row), MenuLayout.KeyColumn - view.x, middle, alpha);
            Picture(MenuArt("row_line"), new Rect(402 - view.x, top + height - 4, 870, 9), alpha);
        }
        GUI.EndGroup();
    }

    // Группа клавиш по центру столбца «Клавиша».
    void DrawKeys(string[] keys, float centre, float middle, float alpha)
    {
        var style = Serif(37, TextAnchor.MiddleCenter);
        // Одиночные символы — одинаковые клавиши, как на макете; длинные названия растягивают свою.
        var widths = keys.Select(k => k.Length == 1 ? 58f : Mathf.Max(80f, style.CalcSize(new GUIContent(k)).x + 30f)).ToArray();
        var x = centre - (widths.Sum() + MenuLayout.KeyGap * (keys.Length - 1)) / 2f;
        for (var i = 0; i < keys.Length; i++)
        {
            DrawKeycap(new Rect(x, middle - MenuLayout.KeyHeight / 2f, widths[i], MenuLayout.KeyHeight), keys[i], alpha);
            x += widths[i] + MenuLayout.KeyGap;
        }
    }

    // Латунная клавиша: одна текстура на все, ширина тянется серединой, символ — настоящим текстом.
    void DrawKeycap(Rect rect, string key, float alpha)
    {
        if (keycap == null)
        {
            keycap = new GUIStyle { border = new RectOffset(20, 20, 0, 0) };
            keycap.normal.background = MenuArt("keycap");
        }
        var hovered = rect.Contains(Event.current.mousePosition) && Panel == "controls";
        var whole = new Rect(rect.x - 6, rect.y - 6, rect.width + 12, rect.height + 12);
        Stamp(keycap, whole, alpha);
        if (hovered) Picture(MenuArt("glow"), whole, alpha * 0.28f);
        // Гравировка: светлая кромка под тёмным символом.
        Engrave(new Rect(rect.x, rect.y - 0.2f, rect.width, rect.height), key, 37, RailLight, alpha * 0.45f);
        // Дважды со сдвигом: штрихи на макете жирнее, чем у обычного начертания шрифта.
        Engrave(new Rect(rect.x - 0.4f, rect.y - 1.7f, rect.width, rect.height), key, 37, Engraved, alpha);
        Engrave(new Rect(rect.x + 0.4f, rect.y - 1.7f, rect.width, rect.height), key, 37, Engraved, alpha);
    }

    // Текст без тени: на латуни она размазывала бы символ.
    void Engrave(Rect rect, string content, int size, Color color, float alpha)
    {
        if (Event.current.type != EventType.Repaint) return;
        var style = Serif(size, TextAnchor.MiddleCenter);
        var old = GUI.color;
        var kept = style.normal.textColor;
        style.normal.textColor = QualitySettings.activeColorSpace == ColorSpace.Linear ? color.gamma : color;
        GUI.color = new Color(1, 1, 1, alpha * old.a);
        GUI.Label(rect, content, style);
        style.normal.textColor = kept;
        GUI.color = old;
    }

    static void Stamp(GUIStyle style, Rect rect, float alpha)
    {
        if (alpha <= 0 || Event.current.type != EventType.Repaint) return;
        var old = GUI.color;
        GUI.color = new Color(1, 1, 1, alpha * old.a);
        style.Draw(rect, false, false, false, false);
        GUI.color = old;
    }

    // Колесо мыши и ползунок тонкой бронзовой полосы справа от таблицы.
    static readonly Rect RailRect = new Rect(1287, 284, 4, 398);

    float ThumbHeight => Mathf.Max(48f, RailRect.height * MenuLayout.VisibleRows / MenuLayout.ControlRows.Length);

    void ScrollInput(bool active)
    {
        if (MenuLayout.ScrollMax <= 0) return;
        var e = Event.current;
        var id = GUIUtility.GetControlID(FocusType.Passive);
        switch (e.GetTypeForControl(id))
        {
            case EventType.ScrollWheel when active && MenuLayout.ControlsPanel.Contains(e.mousePosition) && e.delta.y != 0:
                ScrollControls(Math.Sign(e.delta.y));
                e.Use();
                break;
            case EventType.MouseDown when active && e.button == 0 && new Rect(RailRect.x - 10, RailRect.y, 24, RailRect.height).Contains(e.mousePosition):
                GUIUtility.hotControl = id;
                thumbHeld = true;
                DragThumb(e.mousePosition.y);
                e.Use();
                break;
            case EventType.MouseDrag when GUIUtility.hotControl == id:
                DragThumb(e.mousePosition.y);
                e.Use();
                break;
            case EventType.MouseUp when GUIUtility.hotControl == id:
                GUIUtility.hotControl = 0;
                thumbHeld = false;
                ScrollTo(topRow);
                e.Use();
                break;
        }
    }

    void DragThumb(float mouseY)
    {
        var share = Mathf.InverseLerp(RailRect.y + ThumbHeight / 2f, RailRect.yMax - ThumbHeight / 2f, mouseY);
        topRow = Mathf.RoundToInt(share * MenuLayout.LastTopRow);
        listAt = listGoal = share * MenuLayout.ScrollMax;
    }

    // Отпущенный ползунок доезжает до целой строки.
    void ScrollTo(int row) => listGoal = MenuLayout.RowScroll(row);

    void DrawRail(float alpha)
    {
        if (MenuLayout.ScrollMax <= 0) return;
        Fill(new Rect(RailRect.x + 1, RailRect.y, 2, RailRect.height), Alpha(RailDim, alpha));
        var height = ThumbHeight;
        var thumb = new Rect(RailRect.x, RailRect.y + (RailRect.height - height) * Mathf.Clamp01(listAt / MenuLayout.ScrollMax), RailRect.width, height);
        Fill(thumb, Alpha(thumbHeld ? RailLight : Rail, alpha));
        Fill(new Rect(thumb.x, thumb.y, 1, thumb.height), Alpha(RailLight, alpha * 0.8f));
    }

    // «Назад»: в покое как на макете; при наведении ярче рамка и свечение; после нажатия короткая вспышка.
    void DrawControlsBack(Widget widget, bool focused, bool active)
    {
        var rect = widget.rect;
        var alpha = Stage(550, 700);
        var whole = new Rect(rect.x - 14, rect.y - 14, rect.width + 28, rect.height + 28);
        Picture(MenuArt("controls_back"), whole, alpha);
        var flash = Mathf.Clamp01(1f - (Time.unscaledTime - backAt) / 0.25f);
        var lit = Mathf.Max(focused ? 0.45f : 0f, flash * 0.8f);
        if (lit > 0)
        {
            Picture(MenuArt("glow"), new Rect(rect.x - 20, rect.y - 40, rect.width + 40, rect.height + 80), alpha * lit);
            Border(rect, RailLight, alpha * Mathf.Min(1f, lit * 2f));
        }
        Words(new Rect(rect.x, rect.y - 2, rect.width, rect.height), widget.label, 47, focused ? Color.Lerp(Cream, Color.white, 0.6f) : Cream, alpha);
        GUI.enabled = active;
        if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
        {
            M.Sounds.Press();
            widget.press();
        }
        GUI.enabled = true;
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

// Настройки (точно по image/settings.png), подтверждения и общие элементы панелей. Открываются из меню и из паузы.
public partial class GameUI
{
    class Widget
    {
        public string label;
        public Rect rect;
        public Action press;          // кнопка
        public Func<float> get;       // ползунок громкости 0..1
        public Action<float> set;
        public Func<string> choice;   // переключатель: что выбрано; press меняет
    }

    static readonly Color Ink = Hex("EAD9BD"), Faded = Hex("C5A98A"), Amber = Hex("E9B969");
    readonly Dictionary<int, GUIStyle> serif = new Dictionary<int, GUIStyle>();
    readonly float[] shine = new float[3]; // плавное свечение регуляторов
    GUIStyle track, trackFill, glass;
    Font tinos;
    int focus = -1, dragging = -1;
    bool nudged;
    float repeatAt;

    void OptionsOpened(string panel)
    {
        // На настройках до первого движения ничего не подсвечено: так выглядит референс.
        focus = panel == "confirm" ? 1 : -1;
        nudged = false;
        if (panel == "controls") ResetControls();
    }

    public void Back()
    {
        if (Panel == "confirm")
        {
            Confirm(false);
            return;
        }
        if (Transitioning) return;
        if (Panel == "controls") backAt = Time.unscaledTime;
        PlayerPrefs.Save();
        Open(returnTo);
    }

    List<Widget> Widgets(string panel)
    {
        var list = new List<Widget>();
        if (panel == "confirm")
        {
            list.Add(new Widget { label = askYes, rect = new Rect(536, 540, 288, 76), press = () => Confirm(true) });
            list.Add(new Widget { label = "Отмена", rect = new Rect(848, 540, 288, 76), press = () => Confirm(false) });
            return list;
        }
        if (panel == "controls")
        {
            list.Add(new Widget { label = "Назад", rect = MenuLayout.ControlsBack, press = Back });
            return list;
        }
        var sounds = M.Sounds;
        list.Add(new Widget { label = "Общая громкость", get = () => sounds.Master, set = v => sounds.Master = v });
        list.Add(new Widget { label = "Музыка", get = () => sounds.Music, set = v => sounds.Music = v });
        list.Add(new Widget { label = "Эффекты", get = () => sounds.Effects, set = v => sounds.Effects = v });
        for (var i = 0; i < list.Count; i++) list[i].rect = new Rect(296, MenuLayout.SliderRows[i] - 36, 1100, 72);
        list.Add(new Widget
        {
            label = "Графика", rect = new Rect(296, MenuLayout.ChoiceRow - 36, 1100, 72), choice = () => Atmosphere.LowQuality ? "простая" : "полная",
            press = () => { Atmosphere.LowQuality = !Atmosphere.LowQuality; PlayerPrefs.Save(); },
        });
        list.Add(new Widget { label = "Назад", rect = MenuLayout.SettingsBack, press = Back });
        return list;
    }

    // Клавиатура: вверх/вниз — выбор, влево/вправо — по 1% (с повтором при удержании), Enter — кнопка, Esc — назад.
    void UpdateOptions()
    {
        if (Controls.Down("pause"))
        {
            M.Sounds.Press();
            Back();
            return;
        }
        if (Panel == "controls")
        {
            UpdateControls();
            return;
        }
        var list = Widgets(Panel);
        focus = Mathf.Min(focus, list.Count - 1);
        var vertical = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S) ? 1 : Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) ? -1 : 0;
        var down = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) ? 1 : Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A) ? -1 : 0;
        var held = Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D) ? 1 : Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A) ? -1 : 0;
        var slider = focus >= 0 && list[focus].set != null;
        if (slider && held != 0)
        {
            if (down == 0 && Time.unscaledTime < repeatAt) return;
            repeatAt = Time.unscaledTime + (down != 0 ? 0.35f : 0.035f);
            list[focus].set(MenuLayout.Nudge(list[focus].get(), held));
            nudged = true;
            return;
        }
        if (nudged) // клавишу отпустили: один щелчок и сохранение
        {
            nudged = false;
            M.Sounds.Hover();
            PlayerPrefs.Save();
        }
        var choice = focus >= 0 && list[focus].choice != null;
        var move = vertical != 0 ? vertical : slider || choice ? 0 : down;
        if (choice && down != 0)
        {
            M.Sounds.Press();
            list[focus].press();
        }
        else if (move != 0)
        {
            focus = focus < 0 ? 0 : (focus + move + list.Count) % list.Count;
            M.Sounds.Hover();
        }
        else if (focus >= 0 && list[focus].press != null && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
        {
            M.Sounds.Press();
            list[focus].press();
        }
    }

    // Если панель закрыли посреди перетаскивания, отпускаем мышь, иначе остальные кнопки перестанут нажиматься.
    void ReleaseSlider()
    {
        if ((dragging < 0 && !thumbHeld) || Input.GetMouseButton(0) || Event.current.type != EventType.Layout) return;
        dragging = -1;
        thumbHeld = false;
        GUIUtility.hotControl = 0;
        PlayerPrefs.Save();
    }

    GUIStyle Serif(int size, TextAnchor anchor, bool wrap = false)
    {
        var key = size * 100 + (int)anchor * 2 + (wrap ? 1 : 0);
        if (serif.TryGetValue(key, out var style)) return style;
        if (!tinos) tinos = Resources.Load<Font>("Menu/Tinos-Regular");
        return serif[key] = new GUIStyle { font = tinos, fontSize = size, alignment = anchor, wordWrap = wrap, clipping = TextClipping.Overflow };
    }

    void Words(Rect rect, string content, int size, Color color, float alpha, TextAnchor anchor = TextAnchor.MiddleCenter, bool wrap = false)
    {
        // Цвет текста IMGUI в линейном проекте темнеет, поэтому передаём его заранее осветлённым.
        Text(rect, content, Serif(size, anchor, wrap), alpha, QualitySettings.activeColorSpace == ColorSpace.Linear ? color.gamma : color);
    }

    static void Border(Rect r, Color color, float alpha, float width = 2f)
    {
        color.a *= alpha;
        Fill(new Rect(r.x, r.y, r.width, width), color);
        Fill(new Rect(r.x, r.yMax - width, r.width, width), color);
        Fill(new Rect(r.x, r.y + width, width, r.height - width * 2), color);
        Fill(new Rect(r.xMax - width, r.y + width, width, r.height - width * 2), color);
    }

    // Мягкая тень, отделяющая панель от фона.
    static void Shadow(Rect rect, float alpha)
    {
        for (var k = 4; k > 0; k--) Fill(new Rect(rect.x - k * 5, rect.y - k * 3, rect.width + k * 10, rect.height + k * 9), new Color(0, 0, 0, 0.06f * alpha));
    }

    // Панель из референса: фактура, бронзовая рамка и блик; под ней мягкая тень.
    void Glass(Rect rect, float alpha)
    {
        Shadow(rect, alpha);
        if (glass == null)
        {
            glass = new GUIStyle { border = new RectOffset(40, 40, 40, 40) };
            glass.normal.background = MenuArt("panel");
        }
        if (Event.current.type != EventType.Repaint) return;
        var old = GUI.color;
        GUI.color = new Color(1, 1, 1, alpha);
        glass.Draw(rect, false, false, false, false);
        GUI.color = old;
    }

    // shown — панель и фон, content — надписи и элементы (проявляются чуть позже; у экрана управления по этапам).
    void DrawOptions(string panel, float shown, float content)
    {
        if (shown <= 0) return;
        if (panel == "controls") DrawControls(shown);
        else if (panel == "confirm")
        {
            Fill(new Rect(-1672, -941, 1672 * 3, 941 * 3), new Color(0, 0, 0, 0.66f)); // главное меню остаётся позади
            Glass(new Rect(486, 290, 700, 366), shown);
            Words(new Rect(506, 306, 660, 82), askTitle, 58, Ink, content);
            Picture(MenuArt("divider"), new Rect(516, 390, 640, 20), content);
            Words(new Rect(546, 420, 580, 96), askBody, 32, Faded, content, TextAnchor.MiddleCenter, true);
        }
        else
        {
            Glass(MenuLayout.SettingsPanel, shown);
            Words(new Rect(235, 168, 1202, 108), "Настройки", 90, Ink, content);
            Picture(MenuArt("divider"), new Rect(296, 272, 1088, 32), content);
        }

        var list = Widgets(panel);
        var active = panel == Panel && !Transitioning;
        var e = Event.current;
        if (active && e.type == EventType.Repaint && (Input.GetAxisRaw("Mouse X") != 0 || Input.GetAxisRaw("Mouse Y") != 0))
        {
            var over = list.FindIndex(w => w.rect.Contains(e.mousePosition));
            if (over != focus && (over >= 0 || panel != "confirm"))
            {
                focus = over;
                if (over >= 0) M.Sounds.Hover();
            }
        }
        for (var i = 0; i < list.Count; i++)
        {
            if (panel == "controls") DrawControlsBack(list[i], active && focus == i, active);
            else if (list[i].choice != null) DrawChoice(list[i], active && focus == i, content, active);
            else if (list[i].press != null) DrawPush(list[i], active && focus == i, content, active);
            else DrawSlider(list[i], i, active && (focus == i || dragging == i), content, active);
        }
    }

    void DrawPush(Widget widget, bool focused, float alpha, bool active)
    {
        var rect = widget.rect;
        Picture(MenuArt("back"), rect, alpha);
        if (focused)
        {
            // Спрайт сделан под кнопку меню 492x71 с полем 14: поля растягиваются вместе с ней, чтобы рамки совпали.
            float side = 14f * rect.width / 492f, top = 14f * rect.height / 71f;
            Picture(MenuArt("button_active"), new Rect(rect.x - side, rect.y - top, rect.width + side * 2, rect.height + top * 2), alpha * 0.6f);
            Border(rect, Amber, alpha);
        }
        Words(new Rect(rect.x, rect.y - 3, rect.width, rect.height), widget.label, 52, focused ? Color.Lerp(Ink, Color.white, 0.5f) : Ink, alpha);
        GUI.enabled = active;
        if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
        {
            M.Sounds.Press();
            widget.press();
        }
        GUI.enabled = true;
    }

    void DrawChoice(Widget widget, bool lit, float alpha, bool active)
    {
        var y = widget.rect.center.y;
        Words(new Rect(302, y - 38, 420, 72), widget.label, 50, lit ? Color.Lerp(Ink, Color.white, 0.5f) : Ink, alpha, TextAnchor.MiddleLeft);
        var box = new Rect(MenuLayout.TrackFrom, y - 30, MenuLayout.TrackTo - MenuLayout.TrackFrom, 60);
        Picture(MenuArt("back"), box, alpha);
        if (lit) Border(box, Amber, alpha);
        Words(new Rect(box.x, box.y - 3, box.width, box.height), "‹   " + widget.choice() + "   ›", 42, lit ? Color.white : Ink, alpha);
        GUI.enabled = active;
        if (GUI.Button(widget.rect, GUIContent.none, GUIStyle.none))
        {
            M.Sounds.Press();
            widget.press();
        }
        GUI.enabled = true;
    }

    void DrawSlider(Widget widget, int index, bool lit, float alpha, bool active)
    {
        var y = MenuLayout.SliderRows[index];
        var e = Event.current;
        var id = GUIUtility.GetControlID(FocusType.Passive);
        switch (e.GetTypeForControl(id))
        {
            case EventType.MouseDown when active && e.button == 0 && new Rect(MenuLayout.TrackFrom - 20, y - 28, MenuLayout.TrackTo - MenuLayout.TrackFrom + 40, 56).Contains(e.mousePosition):
                GUIUtility.hotControl = id;
                dragging = index;
                widget.set(MenuLayout.SliderValue(e.mousePosition.x));
                e.Use();
                break;
            case EventType.MouseDrag when GUIUtility.hotControl == id:
                widget.set(MenuLayout.SliderValue(e.mousePosition.x));
                e.Use();
                break;
            case EventType.MouseUp when GUIUtility.hotControl == id:
                GUIUtility.hotControl = 0;
                dragging = -1;
                M.Sounds.Hover(); // один щелчок после перетаскивания, а не на каждый процент
                PlayerPrefs.Save();
                e.Use();
                break;
        }
        if (e.type != EventType.Repaint) return;
        shine[index] = Mathf.MoveTowards(shine[index], lit ? 1f : 0f, Time.unscaledDeltaTime * 7f);
        var value = widget.get();
        var knob = MenuLayout.KnobX(value);
        Words(new Rect(302, y - 38, 420, 72), widget.label, 50, Color.Lerp(Ink, Color.white, shine[index] * 0.5f), alpha, TextAnchor.MiddleLeft);

        if (track == null)
        {
            track = new GUIStyle { border = new RectOffset(13, 13, 0, 0) };
            track.normal.background = MenuArt("track_empty");
            trackFill = new GUIStyle { border = new RectOffset(13, 13, 0, 0) };
            trackFill.normal.background = MenuArt("track_fill");
        }
        var old = GUI.color;
        GUI.color = new Color(1, 1, 1, alpha);
        track.Draw(new Rect(MenuLayout.TrackFrom, y - 10, MenuLayout.TrackTo - MenuLayout.TrackFrom, 20), false, false, false, false);
        if (value > 0) trackFill.Draw(new Rect(MenuLayout.TrackFrom, y - 10, Mathf.Max(26, knob + 6 - MenuLayout.TrackFrom), 20), false, false, false, false);
        GUI.color = old;
        Picture(MenuArt("glow"), new Rect(knob - 46, y - 46, 92, 92), alpha * shine[index] * 0.6f);
        Picture(MenuArt("knob"), new Rect(knob - 23, y - 23, 46, 46), alpha);
        Picture(MenuArt("glow"), new Rect(knob - 22, y - 22, 44, 44), alpha * shine[index] * 0.35f);
        // Проценты выровнены по левому краю: «5%» и «100%» начинаются в одном месте и ничего не сдвигают.
        Words(new Rect(1297, y - 38, 130, 72), Mathf.RoundToInt(value * 100) + "%", 48, Ink, alpha, TextAnchor.MiddleLeft);
    }
}

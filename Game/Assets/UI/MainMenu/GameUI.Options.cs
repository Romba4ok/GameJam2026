using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Настройки, управление и подтверждения в стиле image/settings.png. Открываются из меню и из паузы.
public partial class GameUI
{
    class Widget
    {
        public string label;
        public Rect rect;
        public Action press;          // кнопка
        public Action<int> step;      // строка настройки
        public Func<float> get;       // ползунок 0..1
        public Action<float> set;
        public Func<string> text;     // значение справа или между стрелками
        public bool chosen;           // активная вкладка, непримененное значение
    }

    static readonly string[] Tabs = { "Звук", "Графика", "Игра" };
    static readonly Color Ink = Hex("EAD9BD"), Faded = Hex("C5A98A"), Bronze = Hex("B08457"), Amber = Hex("E9B969");
    readonly Dictionary<int, GUIStyle> serif = new Dictionary<int, GUIStyle>();
    GUIStyle track, trackFill;
    Font tinos;
    int page, focus, resolution;
    bool fullScreen;
    List<Vector2Int> resolutions = new List<Vector2Int>();

    void OptionsOpened(string panel)
    {
        focus = panel == "confirm" ? 1 : 0;
        if (panel != "settings") return;
        page = 0;
        ReadScreen();
    }

    void ReadScreen()
    {
        var current = new Vector2Int(Screen.width, Screen.height);
        resolutions = GameSettings.Resolutions(Display.main.systemWidth, Display.main.systemHeight, Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)));
        if (!resolutions.Contains(current)) resolutions.Insert(0, current); // окно растянули вручную
        resolution = resolutions.IndexOf(current);
        fullScreen = Screen.fullScreen;
    }

    public void SettingsTab(int index)
    {
        if (page == index) return;
        page = index;
        focus = 0;
    }

    public void Back()
    {
        if (Panel == "confirm")
        {
            Confirm(false);
            return;
        }
        PlayerPrefs.Save();
        Open(returnTo);
    }

    void ApplySettings()
    {
        var wanted = resolutions[resolution];
        if (wanted.x != Screen.width || wanted.y != Screen.height || fullScreen != Screen.fullScreen) GameSettings.ApplyScreen(wanted.x, wanted.y, fullScreen);
        PlayerPrefs.Save();
        Notify("Настройки применены и сохранены.");
    }

    void DefaultSettings()
    {
        var sounds = M.Sounds;
        sounds.Master = 0.8f;
        sounds.Music = 0.5f;
        sounds.Effects = 0.8f;
        sounds.Ambience = 0.8f;
        Atmosphere.LowQuality = false;
        GameSettings.ReducedAtmosphere = false;
        GameSettings.VSync = false;
        GameSettings.FpsLimit = 0;
        GameSettings.Sensitivity = 1f;
        GameSettings.CameraBob = 1f;
        GameSettings.EffectIntensity = 1f;
        GameSettings.ApplyFrameRate();
        ReadScreen();
        PlayerPrefs.Save();
    }

    static Widget Volume(string label, Func<float> get, Action<float> set, float min = 0f, float max = 1f) => new Widget
    {
        label = label,
        get = () => Mathf.InverseLerp(min, max, get()),
        set = v => set(Mathf.Lerp(min, max, Mathf.Round(v * 100) / 100f)),
        step = d => set(Mathf.Clamp(Mathf.Round(get() * 20 + d) / 20f, min, max)),
        text = () => Mathf.RoundToInt(get() * 100) + "%",
    };

    static Widget Choice(string label, Func<string> text, Action<int> step) => new Widget { label = label, text = text, step = step };
    static Widget Push(string label, Rect rect, Action press, bool chosen = false) => new Widget { label = label, rect = rect, press = press, chosen = chosen };

    List<Widget> Widgets()
    {
        var list = new List<Widget>();
        if (Panel == "confirm")
        {
            list.Add(Push(askYes, new Rect(536, 540, 288, 76), () => Confirm(true)));
            list.Add(Push("Отмена", new Rect(848, 540, 288, 76), () => Confirm(false)));
            return list;
        }
        if (Panel == "controls")
        {
            list.Add(Push("Назад", new Rect(240, 778, 288, 76), Back));
            return list;
        }
        var sounds = M.Sounds;
        var rows = new[] { 358f, 434f, 510f, 586f };
        if (page == 0)
        {
            list.Add(Volume("Общая громкость", () => sounds.Master, v => sounds.Master = v));
            list.Add(Volume("Музыка", () => sounds.Music, v => sounds.Music = v));
            list.Add(Volume("Эффекты", () => sounds.Effects, v => sounds.Effects = v));
            list.Add(Volume("Окружение", () => sounds.Ambience, v => sounds.Ambience = v));
        }
        else if (page == 1)
        {
            rows = new[] { 336f, 390f, 444f, 498f, 552f, 606f };
            var size = resolutions[resolution];
            var screen = Choice("Разрешение экрана", () => $"{resolutions[resolution].x} × {resolutions[resolution].y}",
                d => resolution = (resolution + d + resolutions.Count) % resolutions.Count);
            screen.chosen = size.x != Screen.width || size.y != Screen.height;
            var window = Choice("Полноэкранный режим", () => fullScreen ? "Включён" : "Выключен", d => fullScreen = !fullScreen);
            window.chosen = fullScreen != Screen.fullScreen;
            list.Add(screen);
            list.Add(window);
            list.Add(Choice("Качество графики", () => Atmosphere.LowQuality ? "Простое" : "Полное", d => Atmosphere.LowQuality = !Atmosphere.LowQuality));
            list.Add(Choice("Атмосферные эффекты", () => GameSettings.ReducedAtmosphere ? "Сниженные" : "Полные", d => GameSettings.ReducedAtmosphere = !GameSettings.ReducedAtmosphere));
            list.Add(Choice("Верт. синхронизация", () => GameSettings.VSync ? "Включена" : "Выключена", d => { GameSettings.VSync = !GameSettings.VSync; GameSettings.ApplyFrameRate(); }));
            list.Add(Choice("Ограничение FPS", () => GameSettings.FpsLimit == 0 ? "Без ограничения" : GameSettings.FpsLimit.ToString(), d =>
            {
                var limits = GameSettings.FpsLimits;
                GameSettings.FpsLimit = limits[(Mathf.Max(0, Array.IndexOf(limits, GameSettings.FpsLimit)) + d + limits.Length) % limits.Length];
                GameSettings.ApplyFrameRate();
            }));
        }
        else
        {
            rows = new[] { 376f, 467f, 556f };
            list.Add(Volume("Чувствительность мыши", () => GameSettings.Sensitivity, v => GameSettings.Sensitivity = v, 0.2f, 2f));
            list.Add(Volume("Покачивание камеры", () => GameSettings.CameraBob, v => GameSettings.CameraBob = v));
            list.Add(Volume("Сила эффектов", () => GameSettings.EffectIntensity, v => GameSettings.EffectIntensity = v));
        }
        var height = page == 1 ? 52f : 68f;
        for (var i = 0; i < list.Count; i++) list[i].rect = new Rect(290, rows[i] - height / 2, 1100, height);

        list.Add(Push("Назад", new Rect(295, 655, 288, 78), Back));
        list.Add(Push("По умолчанию", new Rect(748, 655, 340, 78), DefaultSettings));
        list.Add(Push("Применить", new Rect(1110, 655, 272, 78), ApplySettings));
        for (var i = 0; i < Tabs.Length; i++)
        {
            var index = i;
            list.Add(Push(Tabs[i], new Rect(442 + i * 268, 796, 252, 64), () => { SettingsTab(index); focus = Widgets().Count - Tabs.Length + index; }, page == i));
        }
        return list;
    }

    void UpdateOptions()
    {
        if (Controls.Down("pause"))
        {
            Back();
            return;
        }
        var list = Widgets();
        focus = Mathf.Clamp(focus, 0, list.Count - 1);
        var widget = list[focus];
        var vertical = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S) ? 1 : Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) ? -1 : 0;
        var horizontal = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) ? 1 : Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A) ? -1 : 0;
        if (horizontal != 0 && widget.step != null)
        {
            widget.step(horizontal);
            M.Sounds.Hover();
        }
        else if (vertical + horizontal != 0)
        {
            focus = (focus + (vertical != 0 ? vertical : horizontal) + list.Count) % list.Count;
            M.Sounds.Hover();
        }
        else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            M.Sounds.Press();
            if (widget.press != null) widget.press();
            else widget.step(1);
        }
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
        var style = Serif(size, anchor, wrap);
        // Длинную надпись уменьшаем, а не обрезаем.
        if (!wrap)
        {
            var needed = style.CalcSize(new GUIContent(content)).x;
            if (needed > rect.width) style = Serif(Mathf.FloorToInt(size * rect.width / needed), anchor);
        }
        // Цвет текста IMGUI в линейном проекте темнеет, поэтому передаём его заранее осветлённым.
        Text(rect, content, style, alpha, QualitySettings.activeColorSpace == ColorSpace.Linear ? color.gamma : color);
    }

    static void Border(Rect r, Color color, float alpha, float width = 2f)
    {
        color.a *= alpha;
        Fill(new Rect(r.x, r.y, r.width, width), Color.Lerp(color, new Color(1, 0.86f, 0.62f, color.a), 0.28f));
        Fill(new Rect(r.x, r.yMax - width, r.width, width), color);
        Fill(new Rect(r.x, r.y + width, width, r.height - width * 2), color);
        Fill(new Rect(r.xMax - width, r.y + width, width, r.height - width * 2), color);
    }

    void Glass(Rect rect, float alpha)
    {
        for (var k = 5; k > 0; k--) Fill(new Rect(rect.x - k * 6, rect.y - k * 4, rect.width + k * 12, rect.height + k * 12), new Color(0, 0, 0, 0.075f * alpha));
        if (Event.current.type == EventType.Repaint)
        {
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, 0.97f * alpha);
            GUI.DrawTextureWithTexCoords(rect, MenuArt("panel_fill"), new Rect(0, 0, rect.width / 512f, rect.height / 64f));
            GUI.color = old;
        }
        Border(rect, Bronze, alpha, 3f);
    }

    void DrawOptions(float alpha)
    {
        if (alpha <= 0) return;
        if (Panel == "controls") DrawControls(alpha);
        else if (Panel == "confirm")
        {
            Fill(new Rect(-1672, -941, 1672 * 3, 941 * 3), new Color(0, 0, 0, 0.66f)); // главное меню остаётся позади
            Glass(new Rect(486, 290, 700, 366), alpha);
            Words(new Rect(506, 306, 660, 82), askTitle, 58, Ink, alpha);
            Picture(MenuArt("divider"), new Rect(516, 390, 640, 20), alpha);
            Words(new Rect(546, 420, 580, 96), askBody, 32, Faded, alpha, TextAnchor.MiddleCenter, true);
        }
        else
        {
            Glass(new Rect(237, 153, 1199, 619), alpha);
            Words(new Rect(237, 168, 1199, 108), "Настройки", 90, Ink, alpha);
            Picture(MenuArt("divider"), new Rect(296, 272, 1088, 32), alpha);
        }
        var list = Widgets();
        var moved = Event.current.type == EventType.MouseMove || Event.current.type == EventType.Repaint && (Input.GetAxisRaw("Mouse X") != 0 || Input.GetAxisRaw("Mouse Y") != 0);
        for (var i = 0; i < list.Count; i++)
        {
            var widget = list[i];
            if (moved && widget.rect.Contains(Event.current.mousePosition) && focus != i)
            {
                focus = i;
                M.Sounds.Hover();
            }
            if (widget.press != null) DrawPush(widget, focus == i, alpha);
            else DrawRow(widget, focus == i, alpha);
        }
    }

    void DrawPush(Widget widget, bool focused, float alpha)
    {
        var rect = widget.rect;
        Fill(rect, new Color(0, 0, 0, 0.22f * alpha));
        if (focused || widget.chosen)
        {
            var pad = 14f * rect.height / 71f;
            Picture(MenuArt("button_active"), new Rect(rect.x - pad, rect.y - pad, rect.width + pad * 2, rect.height + pad * 2), alpha * (focused ? 1f : 0.75f));
        }
        else Border(rect, Bronze, alpha);
        Words(new Rect(rect.x + 14, rect.y, rect.width - 28, rect.height - 3), widget.label, rect.height > 70 ? 50 : 40, Ink, alpha);
        if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
        {
            M.Sounds.Press();
            widget.press();
        }
    }

    void DrawRow(Widget widget, bool focused, float alpha)
    {
        var y = widget.rect.center.y;
        var size = page == 0 ? 50 : 38;
        if (focused) Fill(widget.rect, new Color(0.87f, 0.64f, 0.34f, 0.07f * alpha));
        Words(new Rect(302, y - 36, 415, 68), widget.label, size, focused ? Color.Lerp(Ink, Color.white, 0.45f) : Ink, alpha, TextAnchor.MiddleLeft);
        if (widget.get == null)
        {
            var arrows = focused ? Amber : Faded;
            var left = new Rect(735, y - 28, 64, 56);
            var right = new Rect(1196, y - 28, 64, 56);
            Words(left, "‹", 52, arrows, alpha);
            Words(right, "›", 52, arrows, alpha);
            Words(new Rect(806, y - 32, 384, 60), widget.text(), size, widget.chosen ? Amber : Ink, alpha);
            if (GUI.Button(left, GUIContent.none, GUIStyle.none)) Turn(widget, -1);
            if (GUI.Button(new Rect(800, y - 28, 460, 56), GUIContent.none, GUIStyle.none)) Turn(widget, 1);
            return;
        }
        if (track == null)
        {
            track = new GUIStyle { border = new RectOffset(13, 13, 0, 0) };
            track.normal.background = MenuArt("track_empty");
            trackFill = new GUIStyle { border = new RectOffset(13, 13, 0, 0) };
            trackFill.normal.background = MenuArt("track_fill");
        }
        const float from = 735f, length = 525f;
        var value = widget.get();
        var id = GUIUtility.GetControlID(FocusType.Passive);
        var e = Event.current;
        switch (e.GetTypeForControl(id))
        {
            case EventType.MouseDown when new Rect(from - 24, y - 26, length + 48, 52).Contains(e.mousePosition):
                GUIUtility.hotControl = id;
                widget.set(Mathf.Clamp01((e.mousePosition.x - from) / length));
                e.Use();
                break;
            case EventType.MouseDrag when GUIUtility.hotControl == id:
                widget.set(Mathf.Clamp01((e.mousePosition.x - from) / length));
                e.Use();
                break;
            case EventType.MouseUp when GUIUtility.hotControl == id:
                GUIUtility.hotControl = 0;
                e.Use();
                break;
            case EventType.Repaint:
                var old = GUI.color;
                GUI.color = new Color(1, 1, 1, alpha);
                track.Draw(new Rect(from, y - 10, length, 20), false, false, false, false);
                trackFill.Draw(new Rect(from, y - 10, Mathf.Max(26, length * value + 8), 20), false, false, false, false);
                GUI.color = old;
                break;
        }
        var knob = (focused ? 50f : 46f);
        Picture(MenuArt("knob"), new Rect(from + length * value - knob / 2, y - knob / 2, knob, knob), alpha, focused ? 1.15f : 1f);
        var percent = widget.text();
        Words(new Rect(1286, y - 36, 98, 68), percent, percent.Length > 3 ? 36 : size - 3, Ink, alpha, TextAnchor.MiddleRight);
    }

    void Turn(Widget widget, int direction)
    {
        M.Sounds.Press();
        widget.step(direction);
    }

    void DrawControls(float alpha)
    {
        Glass(new Rect(180, 92, 1312, 790), alpha);
        Words(new Rect(180, 100, 1312, 100), "Управление", 78, Ink, alpha);
        Picture(MenuArt("divider"), new Rect(296, 200, 1088, 28), alpha);
        float x = 240, y = 244;
        for (var c = 0; c < MenuLayout.Controls.Length; c++)
        {
            if (c == 3) { x = 856; y = 244; }
            var (title, rows) = MenuLayout.Controls[c];
            Words(new Rect(x, y, 540, 40), title, 34, Amber, alpha, TextAnchor.MiddleLeft);
            y += 46;
            foreach (var row in rows) Key(x, ref y, row.keys, row.action, alpha);
            if (c == 0) Key(x, ref y, "Мышь", "Камера", alpha);
        }
    }

    void Key(float x, ref float y, string keys, string action, float alpha)
    {
        var width = Mathf.Max(52, Serif(26, TextAnchor.MiddleCenter).CalcSize(new GUIContent(keys)).x + 24);
        var cap = new Rect(x, y + 2, width, 34);
        Fill(cap, new Color(0.075f, 0.07f, 0.062f, alpha));
        Fill(new Rect(cap.x + 2, cap.y + 2, cap.width - 4, 13), new Color(0.6f, 0.46f, 0.3f, 0.14f * alpha));
        Border(cap, Bronze, alpha);
        Words(new Rect(cap.x, cap.y, cap.width, cap.height - 2), keys, 26, Ink, alpha);
        Words(new Rect(x + 168, y, 420, 38), action, 28, Faded, alpha, TextAnchor.MiddleLeft);
        y += 40;
    }
}

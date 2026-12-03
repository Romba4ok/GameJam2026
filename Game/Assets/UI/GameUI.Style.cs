using System.Collections.Generic;
using UnityEngine;

// Оформление интерфейса: шрифт, латунные рамки и тёмное стекло из временных ресурсов.
public partial class GameUI
{
    static readonly Color Blood = Hex("A3303C"), Violet = Hex("A98BE0");
    static readonly Dictionary<string, Texture2D> sprites = new Dictionary<string, Texture2D>();
    GUIStyle heading, tiny, tinyRight, micro, microCentre, number, huge, keyStyle, panelStyle, windowStyle, sliderStyle, thumbStyle;

    static Texture2D Image(string name)
    {
        if (!sprites.TryGetValue(name, out var t) || !t) sprites[name] = t = Resources.Load<Texture2D>("UI/" + name);
        return t;
    }

    static void Sprite(string name, Rect rect, Color color)
    {
        var texture = Image(name);
        if (!texture || Event.current.type != EventType.Repaint) return;
        var old = GUI.color;
        GUI.color = color * new Color(1, 1, 1, old.a);
        GUI.DrawTexture(rect, texture);
        GUI.color = old;
    }

    void Panel9(Rect rect, float alpha)
    {
        var old = GUI.color;
        GUI.color = new Color(1, 1, 1, alpha);
        GUI.Box(rect, GUIContent.none, panelStyle);
        GUI.color = old;
    }

    void Text(Rect rect, string content, GUIStyle style, float alpha, Color? tint = null)
    {
        var old = GUI.color;
        GUI.color = new Color(0, 0, 0, alpha * 0.75f);
        var shadow = style.normal.textColor;
        style.normal.textColor = Color.white;
        GUI.Label(new Rect(rect.x + 1, rect.y + 1.5f, rect.width, rect.height), content, style);
        style.normal.textColor = tint ?? shadow;
        GUI.color = new Color(1, 1, 1, alpha);
        GUI.Label(rect, content, style);
        style.normal.textColor = shadow;
        GUI.color = old;
    }

    void KeyCap(Rect rect, string key, float alpha)
    {
        var old = GUI.color;
        GUI.color = new Color(1, 1, 1, alpha);
        GUI.Box(rect, key, keyStyle);
        GUI.color = old;
    }

    static GUIStyle Sliced(GUIStyle style, string normal, string hover, int border)
    {
        // Стиль передают пустым: картинки высокого разрешения от стандартной темы иначе перекрыли бы наши.
        style.border = new RectOffset(border, border, border, border);
        style.normal.background = style.focused.background = Image(normal);
        style.hover.background = style.active.background = Image(hover);
        style.onNormal.background = style.onHover.background = style.onActive.background = style.onFocused.background = Image(hover);
        return style;
    }

    void Styles()
    {
        if (label != null) return;
        var regular = Resources.Load<Font>("Fonts/OldStandard-Regular");
        var bold = Resources.Load<Font>("Fonts/OldStandard-Bold");
        GUIStyle Words(int size, Font font, Color color, TextAnchor anchor = TextAnchor.UpperLeft, bool wrap = true)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, font = font, alignment = anchor, wordWrap = wrap, richText = true };
            style.normal.textColor = style.hover.textColor = color;
            return style;
        }
        label = Words(18, regular, Paper);
        small = Words(15, regular, Paper);
        tiny = Words(15, regular, Paper);
        tinyRight = Words(15, bold, Paper, TextAnchor.UpperRight, false);
        micro = Words(12, regular, Paper, TextAnchor.UpperLeft, false);
        microCentre = Words(12, regular, Paper, TextAnchor.UpperCenter, false);
        heading = Words(18, bold, Gold, TextAnchor.UpperLeft, false);
        number = Words(22, bold, Paper, TextAnchor.MiddleCenter, false);
        title = Words(30, bold, Gold, TextAnchor.MiddleCenter);
        huge = Words(44, bold, Gold, TextAnchor.MiddleLeft, false);

        button = Sliced(new GUIStyle
        {
            alignment = TextAnchor.MiddleCenter, stretchWidth = true,
            fontSize = 17, font = regular, wordWrap = true, padding = new RectOffset(14, 14, 8, 8), margin = new RectOffset(4, 4, 3, 3),
        }, "button", "button_hover", 14);
        button.normal.textColor = Paper;
        button.hover.textColor = button.active.textColor = Color.white;
        button.onNormal.textColor = button.onHover.textColor = Color.white;
        keyStyle = Sliced(new GUIStyle { fontSize = 13, font = bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow }, "key", "key", 6);
        keyStyle.normal.textColor = Hex("241A0E");
        panelStyle = Sliced(new GUIStyle(), "panel", "panel", 16);
        windowStyle = Sliced(new GUIStyle(), "window", "window", 18);
        sliderStyle = Sliced(new GUIStyle { stretchWidth = true, fixedHeight = 12, margin = new RectOffset(6, 6, 4, 12) }, "button_off", "button_off", 5);
        thumbStyle = Sliced(new GUIStyle { fixedWidth = 18, fixedHeight = 22 }, "key", "button_hover", 7);
    }

    static void Fill(Rect rect, Color color)
    {
        var old = GUI.color;
        GUI.color = color * new Color(1, 1, 1, old.a);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }

    static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

    // Окно меню: затемнение, латунная рамка, заголовок с разделителем. Tint подкрашивает стекло.
    void Window(string headingText, Color tint, float w, float h, System.Action content)
    {
        Fill(new Rect(0, 0, width, 720), new Color(0.02f, 0.025f, 0.035f, 0.62f));
        var rect = new Rect(width / 2 - w / 2, 360 - h / 2, w, h);
        Frame(rect, tint);
        GUI.Label(new Rect(rect.x, rect.y + 10, rect.width, 40), headingText, title);
        Sprite("rule", new Rect(rect.x + 40, rect.y + 50, rect.width - 80, 10), Color.white);
        GUILayout.BeginArea(new Rect(rect.x + 26, rect.y + 68, rect.width - 52, rect.height - 86));
        content();
        GUILayout.EndArea();
    }

    void Frame(Rect rect, Color tint)
    {
        var old = GUI.color;
        // Базовое стекло тёмно-синее; «кожаные» окна слегка теплее.
        GUI.color = tint.r > tint.b ? new Color(1.45f, 1.05f, 0.75f, 1) : Color.white;
        GUI.Box(rect, GUIContent.none, windowStyle);
        GUI.color = old;
        Turned("gear", new Rect(rect.x - 17, rect.y - 17, 44, 44), Time.unscaledTime * 10f, Color.white);
        Turned("gear", new Rect(rect.xMax - 27, rect.yMax - 27, 44, 44), -Time.unscaledTime * 10f, Color.white);
    }

    bool Button(string text) => GUILayout.Button(text, button);

    void Slider(ref float value)
    {
        value = GUILayout.HorizontalSlider(value, 0, 1, sliderStyle, thumbStyle);
    }

    void DrawNotices()
    {
        notices.RemoveAll(n => n.until < Time.unscaledTime);
        var y = 112f;
        foreach (var (text, until) in notices)
        {
            var age = 5f - (until - Time.unscaledTime);
            var alpha = Mathf.Clamp01(age / 0.25f) * Mathf.Clamp01((until - Time.unscaledTime) / 0.6f);
            var height = Mathf.Max(40, tiny.CalcHeight(new GUIContent(text), 296) + 18);
            var x = width - 336 + (1 - Mathf.Clamp01(age / 0.3f)) * 40f;
            Panel9(new Rect(x, y, 320, height), alpha * 0.95f);
            Text(new Rect(x + 14, y + 9, 296, height - 12), text, tiny, alpha);
            y += height + 6;
        }
    }
}

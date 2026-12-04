using System;
using System.Collections.Generic;
using UnityEngine;

// Окна и разговоры по макетам (tools/menu/prepare_windows.py): рамка с шестернями, картинка по теме,
// диалог снизу с портретом, часовой замок и экран концовки. Разметка в координатах макета 1672x941.
public partial class GameUI
{
    static readonly Vector2 WindowSpace = new Vector2(1672, 941);
    static readonly Rect WindowBounds = new Rect(300, 58, 1066, 786);

    string look = "";  // картинка в окне: watch, news, memory, witness, eleanor, missing, hale
    int picked;        // выбранный ответ, когда их несколько
    bool autoTalk;

    public bool Talking => talking;

    static string LookFor(string heading) =>
        heading.StartsWith("Эхо: карточка") ? "missing" : heading.StartsWith("Эхо") ? "watch"
        : heading == "Редкое воспоминание" ? "memory" : heading.Contains("газет") || heading.StartsWith("Убийство") ? "news" : "";

    // Крупнейший кегль печатного шрифта, при котором надпись помещается в строку.
    int Line(string content, float width, int largest)
    {
        var size = largest;
        while (size > 14 && Serif(size, TextAnchor.MiddleCenter).CalcSize(new GUIContent(content)).x > width) size--;
        return size;
    }

    // Размер текста окна; длинному не по карману пустые строки между абзацами.
    int Packed(ref string content, Rect area, int largest)
    {
        var size = Sized(content, area, largest);
        if (size >= 27) return size;
        content = content.Replace("\n\n", "\n");
        return Sized(content, area, largest);
    }

    void WindowTitle(string heading) =>
        Typeset(new Rect(400, 136, 876, 86), heading, Line(heading, 780, 54), PaperGold, 1, true);

    // Кнопка из макета: под мышью и выбранная светится.
    bool Plate(string art, Rect rect, string content, bool chosen, int size = 34)
    {
        var over = rect.Contains(Event.current.mousePosition);
        var lit = chosen || over;
        Art(lit && art == "ui_button" ? "ui_button_on" : art, rect, 1);
        if (lit && art == "ui_small") Fill(new Rect(rect.x + 6, rect.y + 6, rect.width - 12, rect.height - 12), new Color(1f, 0.75f, 0.35f, 0.16f));
        if (chosen) Picture(HudArt("ornament_diamond"), new Rect(rect.x + 4, rect.center.y - 18, 36, 36), 1);
        Typeset(new Rect(rect.x + 40, rect.y, rect.width - 80, rect.height), content, Line(content, rect.width - (art == "ui_small" ? 24 : 90), size), lit ? Color.white : PaperCream, 1);
        if (!Hit(rect, true)) return false;
        M.Sounds.Press();
        return true;
    }

    static void Art(string name, Rect rect, float alpha)
    {
        var t = PaperArt(name);
        if (t) Picture(t, rect, alpha);
    }

    void DrawModal()
    {
        var old = GUI.matrix;
        Fill(new Rect(0, 0, width, 720), new Color(0.02f, 0.025f, 0.035f, 0.62f));
        GUI.matrix = Centred(WindowSpace);
        Art("ui_window", 300, 58, 1);
        WindowTitle(modalTitle);
        Art("ui_rule", 430, 216, 1);

        var many = Choices.Count > 1;
        var step = Choices.Count > 3 ? 64f : 74f;
        var first = 692f - (Choices.Count - 1) * step;
        var floor = first - 14;
        var left = look == "watch" ? 540f : look == "hale" ? 640f : 418f;
        var below = look == "witness" || look == "memory" || look == "eleanor" || look == "news" || look == "missing";
        var words = modalBody;
        var body = new Rect(left, 262, 1258 - left, Mathf.Max(110, floor - 262));
        // Под картинку остаётся место, если текст от этого не мельчает; под короткий она встаёт крупнее.
        var above = new Rect(body.x, body.y, body.width, body.height - 180);
        if (below && above.height > 100 && Sized(words, above, 32) >= 26) body = above;
        var size = Packed(ref words, body, 32);
        var used = 262 + Serif(size, TextAnchor.UpperLeft, true).CalcHeight(new GUIContent(words), body.width);
        switch (look)
        {
            case "watch": Art("ui_watch", 322, 160, 1); break;
            case "hale": Art("ui_portrait_hale", 390, 262, 1); break;
            case "witness": Beneath("ui_witness", 352, used, floor); break;
            case "memory": Beneath("ui_memory", 362, used, floor); break;
            case "eleanor":
                Beneath("ui_eleanor", 350, used, floor);
                Art("ui_seal", 1216, 116, 1);
                break;
            case "news": Beneath("ui_news", 390, used, floor); break;
            case "missing":
                Art("ui_photos", 276, 86, 1);
                Beneath("ui_ink", 850, used, floor);
                break;
        }
        Typeset(body, words, size, PaperCream, 1, false, TextAnchor.UpperLeft, true);

        for (var i = 0; i < Choices.Count; i++)
        {
            var rect = new Rect(466, first + i * step, 742, many ? Mathf.Min(76, step + 4) : 76);
            if (many && rect.Contains(Event.current.mousePosition)) picked = i;
            if (!Plate("ui_button", rect, Choices[i].label, many && picked == i)) continue;
            GUI.matrix = old;
            Choose(i);
            return;
        }
        // Окно с одной кнопкой «Закрыть» закрывается и щелчком мимо.
        if (Choices.Count == 1 && Choices[0].label == "Закрыть" && ClickedOutside(WindowBounds, modalAt)) Close();
        GUI.matrix = old;
    }

    // Картинка в нижней части окна, под текстом.
    void Beneath(string name, float x, float from, float floor)
    {
        var t = PaperArt(name);
        if (!t) return;
        var scale = Mathf.Min(1.05f, (floor - from + 8) / t.height);
        if (scale < 0.45f) return; // под несколькими кнопками картинке не остаётся места
        Art(name, new Rect(x, floor - t.height * scale + 4, t.width * scale, t.height * scale), 1);
    }

    // ---------- разговор ----------

    void UpdateModal()
    {
        var enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
        if (Choices.Count == 1)
        {
            if (talking && Input.GetKeyDown(KeyCode.A)) autoTalk = !autoTalk;
            var read = talking && autoTalk && Time.unscaledTime - modalAt > Mathf.Max(3f, modalBody.Length * 0.06f);
            if (enter && Time.unscaledTime - modalAt > 0.15f || read) Choose(0);
            return;
        }
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) picked = (picked + Choices.Count - 1) % Choices.Count;
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) picked = (picked + 1) % Choices.Count;
        if (enter && Time.unscaledTime - modalAt > 0.15f)
        {
            Choose(picked);
            return;
        }
        for (var i = 0; i < Choices.Count && i < 9; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i))
            {
                Choose(i);
                return;
            }
    }

    static string PortraitOf(string speaker) =>
        speaker.StartsWith("Элеонора") ? "ui_talk_eleanor" : speaker == "Первый Артур" || speaker == "Артур" ? "ui_talk_arthur"
        : speaker.StartsWith("Констебль") ? "ui_portrait_hale" : "";

    // Разговор: полоса внизу экрана, мир виден. Е или Enter продолжают, цифры выбирают ответ.
    void DrawTalk()
    {
        var old = GUI.matrix;
        GUI.matrix = Centred(WindowSpace);
        Art("ui_talk", 116, 590, 1);
        var portrait = PortraitOf(modalTitle);
        var text = portrait != "" ? 368f : 200f;
        var plate = portrait != "" ? 318f : 188f;
        Art("ui_plate", plate, 564, 1);
        if (modalTitle.StartsWith("Голос")) Art("ui_wave", plate + 18, 580, 1);
        else Picture(HudArt("ornament_diamond"), new Rect(plate + 24, 585, 36, 36), 1);
        Typeset(new Rect(plate + 80, 574, 430, 56), modalTitle, Line(modalTitle, 420, 33), PaperGold, 1);
        if (portrait == "ui_talk_eleanor") Art(portrait, 126, 656, 1);
        else if (portrait == "ui_talk_arthur") Art(portrait, new Rect(142, 650, 176, 244), 1);
        else if (portrait != "") Art(portrait, new Rect(150, 640, 150, 248), 1);

        var body = new Rect(text, 652, 1420 - text, 196);
        var words = modalBody;
        var size = Packed(ref words, body, 31);
        Typeset(body, words, size, PaperCream, 1, false, TextAnchor.UpperLeft, true);

        if (Choices.Count > 1)
        {
            var step = 66f;
            for (var i = 0; i < Choices.Count; i++)
            {
                var rect = new Rect(722, 556 - (Choices.Count - i) * step, 820, 70);
                if (rect.Contains(Event.current.mousePosition)) picked = i;
                if (!Plate("ui_button", rect, $"{i + 1}. {Choices[i].label}", picked == i, 30)) continue;
                GUI.matrix = old;
                Choose(i);
                return;
            }
        }
        else
        {
            var blink = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);
            Typeset(new Rect(1360, 786, 90, 64), "»", 60, PaperGold, blink, true);
            var label = Choices[0].label == "Закрыть" ? "Закрыть" : Choices[0].label;
            System.Action next = () => Choose(0);
            Action pressed = null;
            KeyButton(new Vector2(1160, 915), "E", label, 1, () => pressed = next, 25);
            KeyButton(new Vector2(1410, 915), "A", autoTalk ? "Авто: вкл" : "Авто", 1, () => autoTalk = !autoTalk, 25);
            if (pressed == null && Hit(new Rect(116, 590, 1442, 302), true)) pressed = next;
            GUI.matrix = old;
            pressed?.Invoke();
            return;
        }
        GUI.matrix = old;
    }

    // ---------- часовой замок ----------

    void ClockPanel()
    {
        var old = GUI.matrix;
        Fill(new Rect(0, 0, width, 720), new Color(0.02f, 0.025f, 0.035f, 0.62f));
        GUI.matrix = Centred(WindowSpace);
        Art("ui_window", 300, 58, 1);
        WindowTitle("Часовой замок");
        Art("ui_watch", new Rect(292, 168, 175, 396), 1);
        Art("ui_timebox", 540, 232, 1);
        Typeset(new Rect(705, 236, 266, 84), $"{hours:00}:{minutes:00}", 70, PaperGold, 1, true);
        if (Plate("ui_small", new Rect(452, 362, 182, 62), "Часы −", false, 28)) hours = (hours + 22) % 12 + 1;
        if (Plate("ui_small", new Rect(648, 362, 182, 62), "Часы +", false, 28)) hours = hours % 12 + 1;
        if (Plate("ui_small", new Rect(846, 362, 182, 62), "Минуты −", false, 28)) minutes = (minutes + 45) % 60;
        if (Plate("ui_small", new Rect(1044, 362, 182, 62), "Минуты +", false, 28)) minutes = (minutes + 15) % 60;
        var turn = Plate("ui_button_on", new Rect(470, 480, 738, 74), "Повернуть механизм", false);
        var leave = Plate("ui_button", new Rect(468, 574, 742, 76), "Отойти", false);
        GUI.matrix = old;
        if (turn && !TryClock(hours, minutes)) Notify("Стрелки вернулись назад. Где-то здесь есть подсказка.");
        if (leave) Close();
    }

    // ---------- концовка ----------

    void EndingScreen()
    {
        var old = GUI.matrix;
        Fill(new Rect(0, 0, width, 720), new Color(0.015f, 0.012f, 0.014f, 1));
        GUI.matrix = Centred(WindowSpace);
        Art("ui_ending", 0, 0, 1);
        var ending = Endings.All.GetValueOrDefault(S.Ending) ?? new[] { "Конец", "" };
        var again = S.Ending == "midnight";
        Typeset(new Rect(350, 148, 972, 88), ending[0], 58, PaperGold, 1, true);
        var body = new Rect(366, 282, 944, again ? 170 : 340);
        var words = Endings.Epilogue(S.Ending, S.Flags, S.Inventory);
        Typeset(body, words, Sized(words, body, 32), PaperCream, 1, false, TextAnchor.UpperCenter, true);
        if (again) Art("ui_infinity", 600, 458, 1);
        var button = new Rect(596, 646, 482, 76);
        if (button.Contains(Event.current.mousePosition)) Fill(new Rect(626, 656, 422, 56), new Color(1f, 0.75f, 0.35f, 0.16f));
        Typeset(button, again ? "Проснуться" : "В главное меню", 34, PaperCream, 1);
        var done = Hit(button, true);
        GUI.matrix = old;
        if (!done) return;
        M.Sounds.Press();
        if (again) M.NewCycle();
        else
        {
            M.Playing = false;
            SaveSystem.Erase();
            Open("menu");
        }
    }
}

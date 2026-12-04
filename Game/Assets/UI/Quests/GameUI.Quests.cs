using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Журнал заданий по image/quests.new.png: ночной Лондон, список дел слева и пергамент выбранного дела.
public partial class GameUI
{
    const float JournalLeaves = 0.3f, PageTurn = 0.26f, Glinting = 1.3f;

    // Фонари на фоне журнала: окно слева, фонари кареты и циферблат Биг-Бена.
    static readonly Vector4[] QuestLamps =
    {
        new Vector4(40, 458, 36, 0.8f), new Vector4(36, 430, 90, 0.4f), new Vector4(1553, 591, 30, 0.85f), new Vector4(1665, 592, 20, 0.6f),
        new Vector4(1543, 243, 52, 0.45f), new Vector4(1570, 800, 40, 0.3f), Vector4.zero, Vector4.zero, Vector4.zero, Vector4.zero,
    };

    readonly Dictionary<string, float> caseLit = new Dictionary<string, float>(), caseWarm = new Dictionary<string, float>();
    readonly Dictionary<string, float> freshCases = new Dictionary<string, float>(); // только что выполненные: когда игрок увидел (-1 — ещё нет)
    string questPick = "", questFrom = "", questHover = "";
    float questOpened = -9f, questLeaving = -1f, questPicked = -9f, doneScroll, pageScroll, pageHeight;

    public string QuestSelected => questPick;
    public bool QuestsSettled => Panel == "quests" && questLeaving < 0 && Time.unscaledTime - questOpened >= 0.65f;
    bool QuestsLive => Panel == "quests" && questLeaving < 0;

    static Texture2D QuestArt(string name)
    {
        var key = "quests/" + name;
        if (!sprites.TryGetValue(key, out var t) || !t) sprites[key] = t = Resources.Load<Texture2D>("Quests/" + name);
        return t;
    }

    void QuestsOpened()
    {
        questOpened = Time.unscaledTime;
        questLeaving = -1f;
        questPicked = -9f;
        questHover = "";
        pageScroll = 0;
        questPick = QuestLog.Pick(S.Quests, "");
        caseLit.Clear();
        caseWarm.Clear();
        caseLit[questPick] = 1;
        // Список открывается сначала; если есть ещё не виденное выполненное дело, прокручивается к нему.
        doneScroll = 0;
        ShowDone(QuestLog.Closed(S.Quests).FindLastIndex(q => freshCases.ContainsKey(q.id)));
        Sounds.Play(Sfx.Paper);
    }

    // Дело выполнено (событие GameState): звук сейчас, золотой блик — когда игрок увидит его в журнале.
    public void QuestClosed(Quest quest)
    {
        freshCases[quest.id] = -1f;
        Sounds.Play(Sfx.CaseClosed);
    }

    public void QuestPick(string id)
    {
        if (!QuestsLive || id == questPick || QuestLog.Pick(S.Quests, id) != id) return;
        questFrom = questPick;
        questPick = id;
        questPicked = Time.unscaledTime;
        pageScroll = 0;
        ShowDone(QuestLog.Closed(S.Quests).FindIndex(q => q.id == id));
        M.Sounds.Press();
        Sounds.Play(Sfx.Paper);
    }

    public void QuestsBack()
    {
        if (!QuestsLive) return;
        questLeaving = Time.unscaledTime;
        Sounds.Play(Sfx.BookClose);
    }

    void UpdateQuests()
    {
        if (questLeaving >= 0)
        {
            if (Time.unscaledTime - questLeaving >= JournalLeaves) Close(); // пока журнал гаснет, управление ещё у него
            return;
        }
        if (Controls.Down("pause") || Controls.Down("quest_log"))
        {
            QuestsBack();
            return;
        }
        var step = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S) ? 1 : Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) ? -1 : 0;
        if (step != 0)
        {
            var list = QuestLog.Listed(S.Quests);
            if (list.Count == 0) return;
            var next = Mathf.Clamp(list.FindIndex(q => q.id == questPick) + step, 0, list.Count - 1);
            QuestPick(list[next].id);
        }
        if (Input.GetKeyDown(KeyCode.PageDown)) pageScroll += 200;
        if (Input.GetKeyDown(KeyCode.PageUp)) pageScroll -= 200;
    }

    // Прокрутка списка выполненных дел так, чтобы строка оказалась в окне.
    void ShowDone(int index)
    {
        if (index < 0) return;
        var row = QuestLog.DoneRow(index);
        doneScroll = Mathf.Clamp(doneScroll, row.yMax + QuestLog.RowTop - QuestLog.Done.height, row.y - QuestLog.RowTop);
        doneScroll = Mathf.Max(0, doneScroll);
    }

    void DrawQuests()
    {
        var now = Time.unscaledTime;
        var since = now - questOpened;
        var stay = questLeaving < 0 ? 1f : 1f - Mathf.Clamp01((now - questLeaving) / JournalLeaves);
        float Ease(float from, float to) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from / 1000f, to / 1000f, since));
        float At(float from, float to) => Ease(from, to) * stay;
        var live = questLeaving < 0 && since >= 0.45f;
        questPick = QuestLog.Pick(S.Quests, questPick);
        var old = GUI.matrix;

        GUI.matrix = Matrix4x4.identity;
        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.043f, 0.063f, 0.067f, 0.94f * At(0, 100)));
        if (Event.current.type == EventType.Repaint) DrawStreet(At(100, 250));

        var frame = Fit(QuestLog.Frame(Screen.width, Screen.height));
        GUI.matrix = frame;
        var head = At(100, 250);
        // Капитель: первая буква крупнее, строка чуть растянута — как на макете.
        for (var k = 0; k < 2; k++) // второй проход со сдвигом: штрихи названия на макете толще
            Written(67 + k * 0.7f, 137, 84, "<size=84>Т</size><size=64>РИНАДЦАТЫЙ ЧАС</size>", 64, Cream, head, 1.115f);
        Picture(QuestArt("rule_game"), new Rect(82, 151, 818, 20), head);
        Written(92, 208, 52, "Задания", 52, Cream, head, 1.11f);

        GUI.matrix = frame * Matrix4x4.Translate(new Vector3((Ease(250, 400) - 1f) * 70f, 0));
        DrawCases(At(250, 400), At(500, 650), live);

        GUI.matrix = frame * Matrix4x4.Translate(new Vector3(0, (1f - Ease(300, 500)) * 30f));
        Picture(QuestArt("paper"), QuestLog.Paper, At(300, 500));
        DrawPage(At(500, 650), live);

        GUI.matrix = frame;
        DrawBack(At(500, 650), live);
        GUI.matrix = old;
    }

    // Тот же живой фон, что в меню (дождь, туман, фонари, мокрая брусчатка), и медленная шестерня за циферблатом.
    void DrawStreet(float alpha)
    {
        if (alpha <= 0) return;
        if (!SceneReady())
        {
            Tinted(QuestArt("background"), MenuLayout.Centred(Screen.width, Screen.height), new Color(1, 1, 1, alpha));
            return;
        }
        Pass(QuestArt("background"), QuestLamps, false, alpha, new Vector4(251, 62, Time.unscaledTime % 3600f * 0.045f, 1), new Vector3(85, 137, 156), true);
    }

    // Строка по базовой линии макета; widen растягивает буквы по горизонтали под шрифт референса.
    void Written(float x, float baseline, int tallest, string content, int size, Color color, float alpha, float widen = 1f)
    {
        var old = GUI.matrix;
        // Матрицу трогаем только ради растяжения: внутри вложенных групп сдвиг через неё уводит текст за обрезку.
        if (widen != 1f) GUI.matrix = old * Matrix4x4.TRS(new Vector3(x * (1f - widen), 0), Quaternion.identity, new Vector3(widen, 1, 1));
        Words(new Rect(x, baseline - tallest * 0.892f, 1200, tallest * 1.25f), content, size, color, alpha, TextAnchor.UpperLeft);
        GUI.matrix = old;
    }

    float TextWidth(string content, int size) => Serif(size, TextAnchor.UpperLeft).CalcSize(new GUIContent(content)).x;

    // Название ужимается до smallest; не помогло — переносится на вторую строку.
    int Squeezed(string content, int size, int smallest, float width)
    {
        var wide = TextWidth(content, size);
        return wide <= width ? size : Mathf.Max(smallest, Mathf.FloorToInt(size * width / wide));
    }

    void DrawCases(float alpha, float glow, bool live)
    {
        Shadow(QuestLog.Panel, alpha);
        Picture(QuestArt("panel"), QuestLog.Panel, alpha);
        Written(133, 302, 46, "Текущее дело", 46, Cream, alpha, 1.02f);
        Picture(QuestArt("rule_head"), new Rect(133, 312, 457, 19), alpha);
        Written(133, 485, 47, "Выполнено", 47, Cream, alpha, 1.02f);
        Picture(QuestArt("rule_head"), new Rect(133, 496, 457, 19), alpha);

        var hover = "";
        var current = S.Quests.Current();
        if (current != null) CaseRow(current, QuestLog.Current, false, alpha, glow, live, ref hover);
        else Words(QuestLog.Current, "Нет активных дел", 34, Faded, alpha);

        var closed = QuestLog.Closed(S.Quests);
        if (closed.Count == 0) Words(new Rect(115, 530, 482, 60), "Завершённых дел пока нет", 32, Faded, alpha);
        else
        {
            var view = QuestLog.Done;
            var height = QuestLog.DoneHeight(closed.Count);
            doneScroll = Scrolled(view, height, doneScroll, new Rect(view.xMax - 6, view.y + 8, 4, view.height - 16), Rail, alpha, live);
            GUI.BeginGroup(view);
            var inside = live && Event.current.mousePosition.y >= 0 && Event.current.mousePosition.y <= view.height;
            for (var i = 0; i < closed.Count; i++)
            {
                var row = QuestLog.DoneRow(i);
                row.y -= doneScroll;
                if (row.yMax > -12 && row.y < view.height + 12) CaseRow(closed[i], row, true, alpha, glow, inside, ref hover);
            }
            GUI.EndGroup();
        }

        if (live && QuestLog.Back.Contains(Event.current.mousePosition)) hover = "back";
        if (Event.current.type != EventType.Repaint || hover == questHover) return;
        questHover = hover;
        if (hover != "") M.Sounds.Hover(); // один щелчок при заходе на строку или «Назад»
    }

    static float Glide(Dictionary<string, float> values, string id, bool on)
    {
        values.TryGetValue(id, out var value);
        if (Event.current.type == EventType.Repaint) values[id] = value = Mathf.MoveTowards(value, on ? 1 : 0, Time.unscaledDeltaTime / 0.2f);
        return value;
    }

    // Картинка с неискажаемой рамкой (9-slice); light подсвечивает.
    void Framed(string name, Rect rect, int border, float alpha, float light = 1f)
    {
        if (alpha <= 0 || Event.current.type != EventType.Repaint) return;
        var key = "quests/" + name;
        if (!sliced.TryGetValue(key, out var style)) style = sliced[key] = new GUIStyle { border = new RectOffset(border, border, border, border) };
        if (!style.normal.background) style.normal.background = QuestArt(name);
        var old = GUI.color;
        GUI.color = new Color(light, light, light, alpha * old.a);
        style.Draw(rect, false, false, false, false);
        GUI.color = old;
    }

    static Rect Grown(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + by * 2, r.height + by * 2);

    void CaseRow(Quest quest, Rect rect, bool done, float alpha, float glow, bool live, ref string hover)
    {
        var picked = quest.id == questPick;
        var over = live && rect.Contains(Event.current.mousePosition);
        if (over) hover = quest.id;
        var lit = Glide(caseLit, quest.id, picked);
        var warm = Glide(caseWarm, quest.id, over && !picked);
        Framed("row", rect, 8, alpha);
        if (warm > 0)
        {
            Framed("row_on", Grown(rect, 10), 18, alpha * warm * 0.28f);
            Border(rect, RailLight, alpha * warm * 0.75f, 1.5f);
        }
        if (lit > 0) Framed("row_on", Grown(rect, 10), 18, alpha * glow * lit);
        var flash = 1f - (Time.unscaledTime - questPicked) / 0.22f;
        if (picked && flash > 0) Framed("row_on", Grown(rect, 10), 18, alpha * flash, 1.45f);

        var left = done ? 82f : 28f;
        var size = done ? 40 : 46;
        var width = rect.width - left - 12;
        var color = Color.Lerp(Cream, Color.white, Mathf.Max(warm * 0.5f, lit * 0.25f));
        var fitted = Squeezed(quest.name, size, 30, width);
        if (TextWidth(quest.name, fitted) <= width + 1)
            Written(rect.x + left, rect.y + (done ? 40 : 45) - (size - fitted) * 0.3f, fitted, quest.name, fitted, color, alpha);
        else Words(new Rect(rect.x + left, rect.y, width, rect.height), quest.name, 27, color, alpha, TextAnchor.MiddleLeft, true);

        if (done) Check(quest.id, new Rect(rect.x + 24, rect.y + 11, 41, 36), alpha);
        if (Hit(rect, live)) QuestPick(quest.id);
    }

    // Золотая отметка; у только что выполненного дела она «ставится» с коротким бликом.
    void Check(string id, Rect rect, float alpha)
    {
        if (!freshCases.TryGetValue(id, out var seen))
        {
            Picture(QuestArt("check"), rect, alpha);
            return;
        }
        if (seen < 0 && alpha > 0.9f) freshCases[id] = seen = Time.unscaledTime;
        var t = seen < 0 ? 0 : Mathf.Clamp01((Time.unscaledTime - seen) / Glinting);
        Tinted(MenuArt("glow"), Grown(rect, 34), new Color(1f, 0.78f, 0.38f, alpha * Mathf.Sin(Mathf.PI * t) * 0.9f));
        Picture(QuestArt("check"), Grown(rect, (1f - Mathf.SmoothStep(0, 1, t * 3f)) * 12f), alpha * Mathf.Clamp01(t * 4f));
        if (t >= 1 && Event.current.type == EventType.Repaint) freshCases.Remove(id);
    }

    void DrawPage(float alpha, bool live)
    {
        var change = Mathf.Clamp01((Time.unscaledTime - questPicked) / PageTurn);
        if (change >= 1f)
        {
            DrawCase(questPick, alpha, live);
            return;
        }
        // Старые записи гаснут, по бумаге проходит тень листа, проступают новые. Сам пергамент неподвижен.
        if (change < 0.5f) DrawCase(questFrom, alpha * (1f - change * 2f), false);
        else DrawCase(questPick, alpha * (change * 2f - 1f), false);
        var x = Mathf.Lerp(1380, 660, Mathf.SmoothStep(0, 1, change));
        GUI.BeginGroup(new Rect(642, 222, 804, 658)); // от пятна берётся только середина: получается ровная полоса по листу
        Tinted(MenuArt("glow"), new Rect(x - 762, -620, 240, 1900), new Color(0.12f, 0.07f, 0.02f, Mathf.Sin(Mathf.PI * change) * 0.4f * alpha));
        GUI.EndGroup();
    }

    void DrawCase(string id, float alpha, bool live)
    {
        var quest = System.Array.Find(Quests.All, q => q.id == id);
        if (quest == null)
        {
            Typeset(new Rect(720, 480, 640, 120), "Выберите дело для просмотра", 40, Soft, alpha, true, TextAnchor.MiddleCenter, true);
            return;
        }
        var completed = S.Quests.Completed.Contains(id);
        var view = QuestLog.Page;
        var scroll = id == questPick ? pageScroll : 0;
        scroll = Scrolled(view, pageHeight, scroll, new Rect(1414, 392, 4, 440), Rail, alpha, live);
        if (id == questPick) pageScroll = scroll;

        // Две вложенные группы: первая обрезает по листу, вторая возвращает координаты макета со сдвигом прокрутки.
        GUI.BeginGroup(view);
        GUI.BeginGroup(new Rect(-view.x, -view.y - scroll, 2400, 2400));
        var x = QuestLog.TextLeft;
        float Paragraph(float top, float left, float width, string content, int size, Color color, bool heavy = false)
        {
            var height = TextHeight(content, size, width);
            Typeset(new Rect(left, top, width, height), content, size, color, alpha, heavy, TextAnchor.UpperLeft, true);
            return top + height;
        }

        var shift = 0f;
        var big = Squeezed(quest.name, 76, 48, QuestLog.TitleWidth);
        if (TextWidth(quest.name, big) <= QuestLog.TitleWidth + 1)
            Typeset(new Rect(706, 330 - big * 0.892f, 800, big * 1.25f), quest.name, big, Print, alpha, true, TextAnchor.UpperLeft);
        else
        {
            var height = TextHeight(quest.name, 54, QuestLog.TitleWidth);
            Typeset(new Rect(706, 272, QuestLog.TitleWidth, height), quest.name, 54, Print, alpha, true, TextAnchor.UpperLeft, true);
            shift = Mathf.Max(0, 272 + height - 345);
        }
        Picture(QuestArt("rule_title"), new Rect(700, 352 + shift, 680, 22), alpha);

        Plate("Цель", 410 + shift, 177, 447 + shift, 42, new Rect(858, 428 + shift, 505, 13), alpha);
        var y = Paragraph(470 + shift, x, QuestLog.TextWidth, completed ? quest.description : S.Quests.Objective(S.Flags), 41, Print, true);
        if (!completed) y = Paragraph(y + 2, x, QuestLog.TextWidth, quest.description, 27, Soft);

        var reward = Mathf.Max(588 + shift, y + 14);
        Plate("Награда", reward, 217, reward + 37, 43, new Rect(897, reward + 19, 450, 13), alpha);
        y = reward + 68;
        var rewards = QuestLog.Rewards(quest);
        foreach (var line in rewards)
        {
            Picture(QuestArt("hourglass"), new Rect(701, y, 68, 69), alpha);
            var size = Squeezed(line, 43, 30, 520);
            Typeset(new Rect(787, y + 42 - size * 0.892f, 600, size * 1.25f), line, size, Print, alpha, true, TextAnchor.UpperLeft);
            y += 72;
        }
        if (rewards.Count == 0) y = Paragraph(y, x, QuestLog.TextWidth, "Без награды", 36, Soft) + 8;
        else if (completed) y = Paragraph(y - 2, x, QuestLog.TextWidth, "Награда получена", 26, Soft, true) + 2;

        // Этапы идут ниже награды: она остаётся на месте макета, а длинная история прокручивается.
        y += 6;
        foreach (var step in QuestLog.Passed(quest, S.Flags, completed))
        {
            Tinted(QuestArt("check"), new Rect(x + 2, y + 5, 22, 19), new Color(0.5f, 0.38f, 0.24f, alpha));
            y = Paragraph(y, x + 34, QuestLog.TextWidth - 60, step, 25, Soft) + 3;
        }
        if (id == questPick) pageHeight = y + 8 - view.y;
        GUI.EndGroup();
        GUI.EndGroup();
    }

    // Тёмная табличка с бронзовой рамкой и тонкая линия вправо от неё.
    void Plate(string label, float top, float width, float baseline, int size, Rect rule, float alpha)
    {
        Picture(QuestArt("rule_plate"), rule, alpha);
        Framed("plate", new Rect(685, top - 3, width, 59), 24, alpha);
        Written(716, baseline, size, label, size, Cream, alpha);
    }

    // Своя прокрутка с узкой бронзовой полосой: колесо и перетаскивание. Возвращает новый сдвиг.
    float Scrolled(Rect view, float height, float at, Rect rail, Color color, float alpha, bool live)
    {
        var control = GUIUtility.GetControlID(FocusType.Passive);
        var e = Event.current;
        if (GUIUtility.hotControl == control && (!live || !Input.GetMouseButton(0) && e.type == EventType.Layout)) GUIUtility.hotControl = 0;
        var max = height - view.height;
        if (max <= 0) return 0;
        var thumb = Mathf.Max(40, rail.height * view.height / height);
        if (live)
        {
            if (e.type == EventType.ScrollWheel && view.Contains(e.mousePosition))
            {
                at += e.delta.y * 18f;
                e.Use();
            }
            var grab = e.type == EventType.MouseDown && e.button == 0 && new Rect(rail.x - 10, rail.y, 24, rail.height).Contains(e.mousePosition);
            if (grab) GUIUtility.hotControl = control;
            if (GUIUtility.hotControl == control && (grab || e.type == EventType.MouseDrag))
            {
                at = Mathf.InverseLerp(rail.y + thumb / 2f, rail.yMax - thumb / 2f, e.mousePosition.y) * max;
                e.Use();
            }
            else if (GUIUtility.hotControl == control && e.type == EventType.MouseUp)
            {
                GUIUtility.hotControl = 0;
                e.Use();
            }
        }
        at = Mathf.Clamp(at, 0, max);
        Fill(new Rect(rail.x + 1, rail.y, 2, rail.height), Alpha(color, alpha * 0.35f));
        Fill(new Rect(rail.x, rail.y + (rail.height - thumb) * at / max, rail.width, thumb), Alpha(color, alpha * 0.9f));
        return at;
    }

    void DrawBack(float alpha, bool live)
    {
        var rect = QuestLog.Back;
        var over = live && rect.Contains(Event.current.mousePosition);
        var warm = Glide(caseWarm, "back", over);
        Picture(QuestArt("back"), Grown(rect, 8), alpha, 1f + warm * 0.25f);
        if (warm > 0) Border(rect, RailLight, alpha * warm * 0.8f, 1.5f);
        Words(new Rect(rect.x, 860 - 52 * 0.892f, rect.width, 66), "Назад", 52, Color.Lerp(Cream, Color.white, warm * 0.6f), alpha, TextAnchor.UpperCenter);
        if (Hit(rect, live))
        {
            M.Sounds.Press();
            QuestsBack();
        }
    }
}

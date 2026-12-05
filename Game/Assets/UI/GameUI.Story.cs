using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Окна расследования нового сюжета: синхронизация эхо, выводы, дешифровка, звонки лечебницы.
public partial class GameUI
{
    static readonly Dictionary<string, AlibiQuestion> QuestionIds = new Dictionary<string, AlibiQuestion>
    {
        ["alibi"] = Timeline.Alibi, ["order"] = Timeline.Order, ["newspapers"] = Timeline.Newspapers,
    };

    string syncId = "", questionId = "", questionMessage = "", cipherMessage = "";
    float syncShift;
    readonly string[] cipherInput = new string[4];
    bool bellsPlaying;

    public void OpenSync(string id)
    {
        syncId = id;
        syncShift = 0;
        Open("sync");
    }

    public void OpenQuestion(string id)
    {
        questionId = id;
        questionMessage = "";
        Open("question");
    }

    // Окно расследования в общей рамке: заголовок, черта, остальное в координатах макета.
    Matrix4x4 Sheet(string heading)
    {
        var old = GUI.matrix;
        Fill(new Rect(0, 0, width, 720), new Color(0.02f, 0.025f, 0.035f, 0.72f));
        GUI.matrix = Centred(WindowSpace);
        Art("ui_window", 300, 58, 1);
        WindowTitle(heading);
        Art("ui_rule", 430, 216, 1);
        return old;
    }

    void Block(Rect area, string content, int largest, Color color, TextAnchor anchor = TextAnchor.UpperLeft) =>
        Typeset(area, content, Sized(content, area, largest), color, 1, false, anchor, true);

    // ---------- синхронизация эхо ----------

    void UpdateSync()
    {
        var p = Timeline.Find(syncId);
        if (p == null || S.Has(p.flag)) return;
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Shift(p, -1);
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Shift(p, 1);
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) TryAlign(p);
    }

    void Shift(EchoPuzzle p, int side)
    {
        syncShift = Mathf.Clamp(syncShift + side * p.step, -p.range, p.range);
        M.Sounds.Hover();
    }

    void TryAlign(EchoPuzzle p)
    {
        if (!S.TrySync(p.id, syncShift))
        {
            Notify("Дорожки не сходятся: совпали разные звуки.");
            return;
        }
        Sounds.Bell(0.6f);
        Action next = null;
        if (p.id == "street") next = () => OpenQuestion("alibi");
        Show("Эхо совпали", p.reveal, (p.id == "street" ? "Сделать вывод об алиби" : "Закрыть", next));
    }

    void SyncPanel()
    {
        var p = Timeline.Find(syncId);
        if (p == null) { Close(); return; }
        var solved = S.Has(p.flag);
        var old = Sheet("Синхронизация эхо");
        Block(new Rect(418, 230, 840, 72), solved ? "Дорожки совмещены." : $"Двигайте нижнюю дорожку (A / D), пока оба значка <b>«{p.anchorName}»</b> не встанут друг под другом. Потом «Совместить» (Enter).", 27, PaperCream, TextAnchor.MiddleCenter);
        var shift = solved ? p.Solution : syncShift;
        var anchor = p.a.events.First(e => e.kind == p.anchorKind);
        // Черта от общего звука верхней дорожки: под неё и надо подвести такой же звук нижней.
        for (var y = 366f; y < 530f; y += 14f) Fill(new Rect(TrackX(anchor.t) - 1, y, 2, 8), new Color(PaperGold.r, PaperGold.g, PaperGold.b, 0.7f));
        DrawTrack(p, p.a, 352, 0);
        DrawTrack(p, p.b, 524, shift);
        if (!solved)
        {
            if (Plate("ui_small", new Rect(452, 628, 230, 60), "◄ раньше", false, 28)) Shift(p, -1);
            Block(new Rect(690, 628, 296, 60), $"сдвиг {syncShift:+0.0;-0.0;0.0} с", 30, PaperGold, TextAnchor.MiddleCenter);
            if (Plate("ui_small", new Rect(994, 628, 230, 60), "позже ►", false, 28)) Shift(p, 1);
            if (Plate("ui_button_on", new Rect(430, 706, 410, 68), "Совместить", false, 30)) TryAlign(p);
        }
        else if (p.id == "street" && !S.Has("alibi_reconstructed") && Plate("ui_button_on", new Rect(430, 706, 410, 68), "Вывод об алиби", false, 30)) OpenQuestion("alibi");
        if (Plate("ui_button", new Rect(856, 706, 410, 68), "Закрыть", false, 30)) Close();
        GUI.matrix = old;
    }

    const float TrackLeft = 440, TrackSecond = 56;
    static float TrackX(float t) => TrackLeft + (t + 4f) * TrackSecond;

    void DrawTrack(EchoPuzzle p, EchoTrack track, float y, float offset)
    {
        Block(new Rect(418, y - 40, 840, 28), track.title, 22, PaperGold);
        Fill(new Rect(TrackLeft - 12, y, 14 * TrackSecond + 24, 2), PaperDim);
        for (var s = -4; s <= 10; s++) Fill(new Rect(TrackX(s), y - 4, 1, 10), PaperDim);
        var row = 0;
        foreach (var e in track.events)
        {
            var x = TrackX(e.t + offset);
            var low = row++ % 2;
            if (x < TrackLeft - 24 || x > TrackX(10) + 24) continue;
            var common = e.kind == p.anchorKind;
            var size = common ? 40 : 22;
            Picture(HudArt("ornament_diamond"), new Rect(x - size / 2f, y - size / 2f + 1, size, size), 1, common ? 1.7f : 1f);
            Block(new Rect(Mathf.Clamp(x - 90, 404, 1090), y + 18 + low * 42, 180, 42), e.label, common ? 20 : 17, common ? PaperGold : PaperCream, TextAnchor.UpperCenter);
        }
    }

    // ---------- выводы ----------

    void QuestionPanel()
    {
        if (!QuestionIds.TryGetValue(questionId, out var q)) { Close(); return; }
        var old = Sheet("Вывод");
        Block(new Rect(418, 240, 840, 130), q.question, 29, PaperCream, TextAnchor.MiddleCenter);
        var solved = S.Has(q.flag);
        Block(new Rect(418, 372, 840, 34), solved ? "Верно." : questionMessage != "" ? questionMessage : "Выберите ответ:", 23, PaperGold, TextAnchor.MiddleCenter);
        if (solved) Block(new Rect(466, 430, 742, 200), q.answers[q.correct], 32, Color.white, TextAnchor.MiddleCenter);
        else
            for (var i = 0; i < q.answers.Length; i++)
            {
                var rect = new Rect(430, 414 + i * 78, 816, 72);
                var over = rect.Contains(Event.current.mousePosition);
                Art(over ? "ui_button_on" : "ui_button", rect, 1);
                Block(new Rect(rect.x + 56, rect.y + 6, rect.width - 112, rect.height - 12), q.answers[i], 27, over ? Color.white : PaperCream, TextAnchor.MiddleCenter);
                if (!Hit(rect, true)) continue;
                M.Sounds.Press();
                if (S.Answer(q, i)) { questionMessage = "Верно."; Sounds.Play(Sfx.CaseClosed); }
                else questionMessage = "Факты с этим не сходятся. Перечитайте хронологию в журнале (J).";
            }
        var low = !solved && q.answers.Length >= 4;
        if (Plate("ui_button", new Rect(586, low ? 728 : 690, 504, low ? 56 : 70), "Закрыть", false, 28)) Close();
        GUI.matrix = old;
    }

    // ---------- дешифровка ----------

    void CipherPanel()
    {
        var known = S.Has("archive_cipher_complete");
        var old = Sheet("Аварийный протокол");
        Block(new Rect(418, 240, 840, 150), "Привод показывал на четырёх ударах: КЛЮЧ, ЛУНА, (пусто), КОЛОКОЛ. Протокол читается в обратном порядке.\n" +
            (known ? "Недостающий символ вы видели в отражении шкафа в лечебнице." : "Третьего символа вы не знаете: его копия у ученика часовщика в лечебнице."), 28, PaperCream, TextAnchor.MiddleCenter);
        var symbols = Cipher.Symbols.Where(x => known || x != "Песочные часы").ToArray();
        for (var i = 0; i < 4; i++)
        {
            var x = 424 + i * 210;
            Block(new Rect(x, 404, 196, 32), (i + 1) + "-й удар", 22, PaperDim, TextAnchor.MiddleCenter);
            if (!Plate("ui_small", new Rect(x, 440, 196, 92), cipherInput[i] ?? "—", false, 27)) continue;
            var at = Array.IndexOf(symbols, cipherInput[i]);
            cipherInput[i] = symbols[(at + 1) % symbols.Length];
        }
        Block(new Rect(418, 544, 840, 40), cipherMessage != "" ? cipherMessage : "Щелчок по пластине меняет символ.", 23, PaperGold, TextAnchor.MiddleCenter);
        if (Plate("ui_button_on", new Rect(466, 600, 742, 76), "Повернуть механизм", false))
        {
            if (S.EnterCipher(cipherInput))
            {
                cipherMessage = "";
                Sounds.Bell(0.8f);
                Read("doc_first_launch", "Запись первого запуска", ItemDb.Items["doc_first_launch"].description + "\n\nПисьма в кабинете вы оставляли себе сами — перед каждым сбросом.");
            }
            else cipherMessage = known ? "Шестерни провернулись и встали. Код не тот." : "Без третьего символа механизм не двигается.";
        }
        if (Plate("ui_button", new Rect(466, 690, 742, 76), "Отойти", false)) Close();
        GUI.matrix = old;
    }

    // ---------- ложный звонок ----------

    public void PlayBells(Interactable it)
    {
        if (bellsPlaying) return;
        StartCoroutine(Bells(it));
    }

    IEnumerator Bells(Interactable it)
    {
        bellsPlaying = true;
        var pendulum = FindFirstObjectByType<Pendulum>();
        var rings = new[] { (-1, 1f, "Звонок 1. Маятник качнулся влево."), (1, 1f, "Звонок 2. Маятник качнулся вправо."), (1, 0.45f, "Звонок 3. Маятник… снова вправо. Точно то же движение.") };
        foreach (var (side, volume, text) in rings)
        {
            Sounds.Bell(volume);
            if (pendulum) pendulum.Swing(side, volume < 1f);
            Notify(text);
            EchoFlash();
            yield return new WaitForSecondsRealtime(2.2f);
        }
        S.SetFlag("asylum_bells_heard");
        bellsPlaying = false;
        Show(it.title, it.text);
    }

    // ---------- хронология ----------

    List<string> Chronology()
    {
        var lines = new List<string> { "<b>Ночь " + (S.Cycles + 1) + "</b>" + (S.Inherited != "" ? " · записка прошлого Артура: " + Inheritance.Text(S.Inherited) : "") };
        foreach (var p in Timeline.Puzzles)
        {
            if (!p.needs.Any(S.Has)) continue;
            lines.Add($"<b>{p.title}</b>: " + (S.Has(p.flag) ? "совмещено" : p.needs.All(S.Has) ? "оба эхо найдены, можно совмещать" : "найдено одно эхо из двух"));
            if (S.Has(p.flag))
                foreach (var e in p.Merge(p.Solution)) lines.Add($"      {e.t:0.0} с — {e.label}");
        }
        foreach (var q in Timeline.Questions.Where(q => S.Has(q.flag))) lines.Add("Вывод: " + q.answers[q.correct]);
        lines.AddRange(Overheard());
        if (S.Has("asylum_bells_heard")) lines.Add("Звонки лечебницы: влево, вправо, снова вправо — третий повторил второй." + (S.Has("asylum_bell_puzzle_solved") ? " Настоящих звонков два: открыто южное крыло." : ""));
        if (S.Has("archive_cipher_partial")) lines.Add("Протокол: КЛЮЧ, ЛУНА, " + (S.Has("archive_cipher_complete") ? "ПЕСОЧНЫЕ ЧАСЫ" : "?") + ", КОЛОКОЛ (читать с конца)");
        foreach (var q in Quests.All.Where(q => S.Quests.Completed.Contains(q.id))) lines.Add("• Глава пройдена: " + q.name);
        if (S.Deaths.Count > 0)
        {
            lines.Add("<b>Гибели</b>: " + S.Deaths.Count);
            lines.AddRange(Enumerable.Reverse(S.Deaths).Take(20));
        }
        return lines;
    }

    void ChronologyButtons()
    {
        GUILayout.BeginHorizontal();
        foreach (var p in Timeline.Puzzles.Where(p => S.CanSync(p) && !S.Has(p.flag)))
            if (Button("Совместить: " + p.title.Replace("Синхронизация эхо: ", ""))) OpenSync(p.id);
        if (S.Has("street_echo_synchronized") && !S.Has("alibi_reconstructed") && Button("Вывод об алиби")) OpenQuestion("alibi");
        GUILayout.EndHorizontal();
    }
}

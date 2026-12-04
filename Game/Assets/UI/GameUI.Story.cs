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

    // ---------- синхронизация эхо ----------

    void SyncPanel()
    {
        var p = Timeline.Find(syncId);
        if (p == null) { Close(); return; }
        Window(p.title, Navy, 1000, 600, () =>
        {
            var solved = S.Has(p.flag);
            GUILayout.Label(solved ? "Дорожки совмещены." : $"Сдвигайте нижнюю дорожку, пока одинаковое событие не совпадёт: <b>{p.anchorName}</b>. Неверное совмещение ничего не открывает: пробуйте сколько угодно.", label);
            var area = GUILayoutUtility.GetRect(940, 300);
            DrawTracks(p, area, solved ? p.Solution : syncShift);
            GUILayout.BeginHorizontal();
            if (!solved)
            {
                if (Button("◀ Раньше")) syncShift = Mathf.Max(-p.range, syncShift - p.step);
                GUILayout.Label($"сдвиг {syncShift:+0.0;-0.0;0.0} с", title, GUILayout.Width(220));
                if (Button("Позже ▶")) syncShift = Mathf.Min(p.range, syncShift + p.step);
                if (Button("Совместить"))
                {
                    if (S.TrySync(p.id, syncShift))
                    {
                        Sounds.Bell(0.6f);
                        Action next = null;
                        if (p.id == "street") next = () => OpenQuestion("alibi");
                        Show("Эхо совпали", p.reveal, (p.id == "street" ? "Сделать вывод об алиби" : "Закрыть", next));
                    }
                    else Notify("Дорожки не сходятся: совпали разные звуки.");
                }
            }
            else if (p.id == "street" && !S.Has("alibi_reconstructed") && Button("Сделать вывод об алиби")) OpenQuestion("alibi");
            if (Button("Закрыть")) Close();
            GUILayout.EndHorizontal();
        });
    }

    void DrawTracks(EchoPuzzle p, Rect area, float shift)
    {
        var scale = (area.width - 160) / 14f;
        var left = area.x + 140;
        void Track(EchoTrack track, float y, float offset)
        {
            GUI.Label(new Rect(area.x, y - 12, 136, 40), track.title, small);
            Fill(new Rect(left, y, area.width - 150, 3), Grey);
            var row = 0;
            foreach (var e in track.events)
            {
                var x = left + (e.t + offset + 4f) * scale;
                var c = e.kind == p.anchorKind ? Gold : e.kind == "shot" || e.kind == "mech" ? Wine : Blue;
                Fill(new Rect(x - 3, y - 14, 6, 30), c);
                GUI.Label(new Rect(x - 60, y + (row++ % 2 == 0 ? 20 : 50), 140, 40), e.label, small);
            }
        }
        Track(p.a, area.y + 30, 0);
        Track(p.b, area.y + 170, shift);
        // Шкала ударов: отметки секунд, чтобы совмещать без звука.
        for (var s = -4; s <= 10; s++) Fill(new Rect(left + (s + 4f) * scale, area.y + 140, 1, 10), Grey);
    }

    // ---------- выводы ----------

    void QuestionPanel()
    {
        if (!QuestionIds.TryGetValue(questionId, out var q)) { Close(); return; }
        Window("Вывод", Hex("4A3524"), 860, 520, () =>
        {
            GUILayout.Label(q.question, label);
            GUILayout.Space(10);
            if (S.Has(q.flag)) GUILayout.Label("✔ " + q.answers[q.correct], label);
            else
                for (var i = 0; i < q.answers.Length; i++)
                    if (Button(q.answers[i]))
                    {
                        if (S.Answer(q, i)) { questionMessage = "Верно."; Sounds.Play(Sfx.CaseClosed); }
                        else questionMessage = "Факты с этим не сходятся. Перечитайте хронологию в журнале (J).";
                    }
            GUILayout.Label(questionMessage, label);
            GUILayout.FlexibleSpace();
            if (Button("Закрыть")) Close();
        });
    }

    // ---------- дешифровка ----------

    void CipherPanel()
    {
        Window("Аварийный протокол", Navy, 900, 520, () =>
        {
            var known = S.Has("archive_cipher_complete");
            GUILayout.Label("Привод показывал на четырёх ударах: КЛЮЧ, ЛУНА, (пусто), КОЛОКОЛ. Протокол читается в обратном порядке.\n" +
                (known ? "Недостающий символ вы видели в отражении шкафа в лечебнице." : "Третьего символа вы не знаете: его копия у ученика часовщика в лечебнице."), label);
            GUILayout.BeginHorizontal();
            var symbols = Cipher.Symbols.Where(x => known || x != "Песочные часы").ToArray();
            for (var i = 0; i < 4; i++)
            {
                var current = cipherInput[i] ?? "—";
                if (Button($"{i + 1}: {current}"))
                {
                    var at = Array.IndexOf(symbols, cipherInput[i]);
                    cipherInput[i] = symbols[(at + 1) % symbols.Length];
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.Label(cipherMessage, label);
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (Button("Повернуть механизм"))
            {
                if (S.EnterCipher(cipherInput))
                {
                    cipherMessage = "";
                    Sounds.Bell(0.8f);
                    Show("Запись первого запуска", ItemDb.Items["doc_first_launch"].description + "\n\nПисьма в кабинете вы оставляли себе сами — перед каждым сбросом.");
                }
                else cipherMessage = known ? "Шестерни провернулись и встали. Код не тот." : "Без третьего символа механизм не двигается.";
            }
            if (Button("Отойти")) Close();
            GUILayout.EndHorizontal();
        });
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
            if (pendulum) pendulum.Swing(side);
            Notify(text);
            EchoFlash();
            yield return new WaitForSecondsRealtime(2.2f);
        }
        S.SetFlag("asylum_bells_heard");
        bellsPlaying = false;
        Show(it.title, it.text);
    }

    // ---------- хронология ----------

    void Chronology()
    {
        GUILayout.Label("<b>Ночь " + (S.Cycles + 1) + "</b>" + (S.Inherited != "" ? " · записка прошлого Артура: " + Inheritance.Text(S.Inherited) : ""), label);
        foreach (var p in Timeline.Puzzles)
        {
            if (!p.needs.Any(S.Has)) continue;
            GUILayout.Label($"<b>{p.title}</b>: " + (S.Has(p.flag) ? "совмещено" : p.needs.All(S.Has) ? "оба эхо найдены, можно совмещать" : "найдено одно эхо из двух"), label);
            if (S.Has(p.flag))
                foreach (var e in p.Merge(p.Solution)) GUILayout.Label($"   {e.t:0.0} с — {e.label}", small);
        }
        foreach (var q in Timeline.Questions.Where(q => S.Has(q.flag))) GUILayout.Label("Вывод: " + q.answers[q.correct], label);
        if (S.Has("asylum_bells_heard")) GUILayout.Label("Звонки лечебницы: влево, вправо, снова вправо — третий повторил второй." + (S.Has("asylum_bell_puzzle_solved") ? " Настоящих звонков два: открыто южное крыло." : ""), label);
        if (S.Has("archive_cipher_partial")) GUILayout.Label("Протокол: КЛЮЧ, ЛУНА, " + (S.Has("archive_cipher_complete") ? "ПЕСОЧНЫЕ ЧАСЫ" : "?") + ", КОЛОКОЛ (читать с конца)", label);
        foreach (var q in Quests.All.Where(q => S.Quests.Completed.Contains(q.id))) GUILayout.Label("✔ " + q.name, small);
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

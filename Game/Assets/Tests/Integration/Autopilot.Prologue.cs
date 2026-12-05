#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

// "-prologue": пролог от новой игры до улицы настоящими действиями. Считает окна, которые останавливают игрока,
// пишет кадры с отметками времени (из них собирается запись пролога), следит за передачей письма
// и пропускает сцену визита в разные моменты.
//   TheThirteenthHour.exe -selftest <папка> -prologue
public partial class Autopilot
{
    readonly List<string> stops = new List<string>();
    int stopChars;

    static object Hidden(object from, string field) =>
        from.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(from);

    IEnumerator Film(List<string> frames)
    {
        var folder = Path.Combine(shots, "film");
        Directory.CreateDirectory(folder);
        for (var i = 0; ; i++)
        {
            yield return new WaitForEndOfFrame();
            var picture = ScreenCapture.CaptureScreenshotAsTexture();
            var name = $"f{i:00000}.jpg";
            File.WriteAllBytes(Path.Combine(folder, name), picture.EncodeToJPG(80));
            Destroy(picture);
            frames.Add($"{name};{Time.realtimeSinceStartup:0.000}");
            yield return Wait(0.15f);
        }
    }

    // Записать открытое окно: заголовок и сколько в нём букв.
    void Note()
    {
        var panel = M.UI.Panel;
        string head, body;
        if (panel == "doc")
        {
            var leaf = Hidden(M.UI, "leaf");
            string Of(string f) => (string)leaf.GetType().GetField(f).GetValue(leaf) ?? "";
            head = M.UI.DocumentTitle;
            body = Of("body") + Of("fresh") + Of("note");
        }
        else
        {
            head = (string)Hidden(M.UI, "modalTitle");
            body = (string)Hidden(M.UI, "modalBody");
        }
        stopChars += body.Length;
        stops.Add($"{stops.Count + 1}. {panel}: «{head}», {body.Length} знаков");
        Debug.Log("PROLOGUE окно " + stops.Last() + " | " + body.Replace("\n", " / "));
    }

    // Дождаться конца сцен, читая каждое окно и закрывая по одному, пока управление не вернётся.
    IEnumerator Pass()
    {
        var quiet = 0;
        var said = "";
        var remarked = "";
        var until = Time.realtimeSinceStartup + 120f;
        while (quiet < 3 && Time.realtimeSinceStartup < until)
        {
            yield return Wait(0.25f);
            if (M.UI.Remarking && M.UI.RemarkText != remarked) Debug.Log("PROLOGUE строка: " + (remarked = M.UI.RemarkText));
            if (M.Busy) { quiet = 0; continue; }
            if (M.UI.CutsceneId != "")
            {
                quiet = 0;
                if (M.UI.Subtitle != said) Debug.Log($"PROLOGUE сцена {M.UI.CutsceneId}: {said = M.UI.Subtitle}");
                continue;
            }
            var panel = M.UI.Panel;
            if (panel == "modal" || panel == "doc")
            {
                quiet = 0;
                yield return Wait(4.5f); // читаем
                Note();
                yield return Shot($"stop_{stops.Count:00}");
                if (panel == "modal") M.UI.Choose(0);
                else M.UI.CloseDocument();
            }
            else if (panel == "desk") M.UI.Close();
            else quiet++;
        }
        if (quiet < 3) Fail("пролог не вернул управление: панель " + M.UI.Panel + ", сцена " + M.UI.CutsceneId);
    }

    IEnumerator Act(string title)
    {
        yield return Use(title, keepOpen: true);
        yield return Pass();
    }

    // Одно открытие стола: взять всё названное по очереди.
    IEnumerator Take(params string[] things)
    {
        yield return Use("Стол", keepOpen: true);
        stops.Add($"{stops.Count + 1}. desk: выбор вещи на столе ({string.Join(", ", things)})");
        Debug.Log("PROLOGUE окно " + stops.Last());
        foreach (var thing in things)
        {
            if (!M.UI.DeskTake(thing)) { Fail("нет на столе: " + thing); break; }
            if (M.UI.Panel == "desk") yield return Wait(3f);
        }
        yield return Pass();
    }

    // Конверт и обе кисти в сцене «Стук в дверь»: контакт в миг передачи и никакого прыжка при смене руки.
    IEnumerator Handoff()
    {
        Transform envelope = null, holder = null;
        var last = Vector3.zero;
        var passed = false;
        var worst = 0f;
        var shot = 0;
        for (var t = Time.realtimeSinceStartup + 60f; Time.realtimeSinceStartup < t;)
        {
            yield return new WaitForEndOfFrame();
            if (M.UI.CutsceneId == "wake") continue;
            if (M.UI.CutsceneId != "visit") { if (envelope || passed) break; continue; }
            envelope = M.UI.CutEnvelope;
            if (!envelope || !envelope.gameObject.activeInHierarchy) continue;
            var parent = envelope.parent;
            if (holder && parent && parent != holder && M.UI.TakerHand && parent == M.UI.TakerHand.hand)
            {
                passed = true;
                var jump = Vector3.Distance(envelope.position, last);
                float Edge(Vector3 palm) => Mathf.Min(Vector3.Distance(palm, envelope.TransformPoint(0.135f, -0.019f, 0)), Vector3.Distance(palm, envelope.TransformPoint(-0.135f, -0.019f, 0)));
                var give = Edge(M.UI.GiverHand.Palm);
                var take = Edge(M.UI.TakerHand.Palm);
                var apart = Vector3.Distance(M.UI.GiverHand.Palm, M.UI.TakerHand.Palm);
                Debug.Log($"PROLOGUE передача: прыжок {jump * 100:0.0} см, ладонь Элеоноры от края {give * 100:0.0} см, ладонь Артура {take * 100:0.0} см, между ладонями {apart * 100:0} см");
                Check(jump < 0.03f, "конверт не прыгает при смене руки");
                Check(give < 0.09f && take < 0.09f && apart > 0.15f, "в миг передачи обе ладони держат разные края конверта");
                ScreenCapture.CaptureScreenshot(Path.Combine(shots, "handoff.png"));
            }
            if (passed && parent == M.UI.TakerHand.hand) worst = Mathf.Max(worst, Vector3.Distance(envelope.position, M.UI.TakerHand.hand.position));
            holder = parent;
            last = envelope.position;
            if (M.UI.Subtitle == "" && Time.frameCount % 20 == 0 && shot < 40) ScreenCapture.CaptureScreenshot(Path.Combine(shots, $"visit_{shot++:00}.png"));
        }
        Check(passed, "письмо перешло из кисти Элеоноры в кисть Артура");
        Check(worst < 0.35f, "после передачи конверт остаётся в кисти Артура: " + worst);
    }

    // Состояние после визита одинаково, когда бы его ни пропустили.
    void Settled(string when)
    {
        var letter = Interactable.All.FirstOrDefault(i => i.title == "Стол");
        var real = letter ? letter.transform.Find("Письмо/Object") : null;
        var temp = FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(x => x.name == "Envelope");
        Check(M.UI.CutsceneId == "" && M.UI.Panel == "" && P.View.enabled && P.ControlsEnabled && P.GetComponent<CharacterController>().enabled,
            when + ": камера и управление вернулись");
        Check(real && real.GetComponentsInChildren<Renderer>().All(x => x.enabled) && temp == 0 && FindObjectsByType<HandReach>(FindObjectsSortMode.None).Length == 0,
            $"{when}: одно письмо на столе, временного конверта и поз нет (конвертов {temp})");
        Check(Vector3.Distance(At, GameUI.DeskStand) < 0.3f && !S.Has("letter_read") && S.Quests.Objective(S.Flags) == "Осмотрите письмо на столе",
            when + ": Артур у стола, цель «Осмотрите письмо»");
    }

    IEnumerator Skips()
    {
        foreach (var (wait, when) in new[] { (0.3f, "пропуск в начале"), (6f, "пропуск на входе"), (10.5f, "пропуск у передачи"), (13.5f, "пропуск после передачи"), (29f, "пропуск у стола") })
        {
            M.NewGame();
            yield return Wait(0.5f);
            while (M.Busy) yield return null;
            for (var t = Time.realtimeSinceStartup + 10f; M.UI.CutsceneId != "wake" && Time.realtimeSinceStartup < t;) yield return null;
            M.UI.SkipCutscene();
            Check(M.UI.CutsceneId == "visit", "после пробуждения стучит Элеонора");
            yield return Wait(wait);
            M.UI.SkipCutscene();
            yield return Wait(0.6f);
            Settled(when);
        }
        // Повтор из F10 посреди прохождения возвращает всё на место.
        var stood = At;
        M.UI.PlayCutscene("visit");
        yield return Wait(11f);
        M.UI.SkipCutscene();
        yield return Wait(0.4f);
        Check(Vector3.Distance(At, stood) < 0.3f && FindObjectsByType<HandReach>(FindObjectsSortMode.None).Length == 0, "повтор сцены не двигает героя и не оставляет позы");
    }

    IEnumerator PrologueProbe()
    {
        var frames = new List<string>();
        yield return Wait(1f);
        yield return Skips();
        Walls.Watching = true;
        var film = StartCoroutine(Film(frames));
        var began = Time.realtimeSinceStartup;
        M.NewGame();
        yield return Handoff();
        yield return Pass();
        Settled("досмотренная сцена");
        yield return Shot("room");
        yield return Take("Письмо");
        yield return Act("Дверь");
        yield return Act("Завтрашняя газета");
        yield return Act("Дверь");
        yield return Take("Карманные часы", "Револьвер");
        yield return Act("Эхо: отпечаток ладони");
        yield return Shot("palm_echo");
        foreach (var bump in Walls.Bumps) Debug.Log("ПУТЬ ЗАДЕВАЕТ " + bump);
        Check(Walls.Bumps.Count == 0, "в сценах пролога никто не идёт сквозь вещи: задето " + Walls.Bumps.Count);
        Walls.Watching = false;
        yield return Walk(3.7f, 4f); // от стекла дверь рядом: обычный обход через всю комнату тут не нужен
        yield return Use("Дверь на улицу", keepOpen: true, direct: true);
        yield return Ready();
        Check(M.LoadedLocation == "London", "пролог пройден настоящими действиями до улицы");
        yield return Wait(2f);
        StopCoroutine(film);
        File.WriteAllLines(Path.Combine(shots, "film.csv"), frames);
        File.WriteAllLines(Path.Combine(shots, "stops.txt"), stops);
        Debug.Log($"PROLOGUE итог: обязательных текстовых окон {stops.Count(s => !s.Contains(" desk:"))}, выборов за столом {stops.Count(s => s.Contains(" desk:"))}, знаков {stopChars}, время {Time.realtimeSinceStartup - began:0} с");
        Debug.Log($"AUTOTEST DONE: {checks} проверок пройдено");
        SaveSystem.Erase();
        Application.Quit(0);
    }
}
#endif

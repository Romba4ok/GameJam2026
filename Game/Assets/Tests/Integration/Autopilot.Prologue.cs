#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

// "-prologue": пролог от новой игры до улицы настоящими действиями. Считает окна, которые останавливают игрока,
// и пишет кадры с отметками времени (из них собирается запись пролога).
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
        var until = Time.realtimeSinceStartup + 120f;
        while (quiet < 3 && Time.realtimeSinceStartup < until)
        {
            yield return Wait(0.25f);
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
                yield return Wait(1.2f);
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

    IEnumerator Take(string thing)
    {
        yield return Use("Стол", keepOpen: true);
        if (M.UI.Panel == "desk")
        {
            stops.Add($"{stops.Count + 1}. desk: выбор вещи на столе («{thing}»)");
            Debug.Log("PROLOGUE окно " + stops.Last());
            if (!M.UI.DeskTake(thing)) Fail("нет на столе: " + thing);
        }
        yield return Pass();
    }

    IEnumerator PrologueProbe()
    {
        var frames = new List<string>();
        yield return Wait(1f);
        var film = StartCoroutine(Film(frames));
        var began = Time.realtimeSinceStartup;
        M.NewGame();
        yield return Pass();
        yield return Shot("room");
        yield return Take("Письмо");
        yield return Act("Дверь");
        yield return Act("Завтрашняя газета");
        yield return Act("Элеонора Уорд");
        yield return Act("Дверь");
        yield return Act("Эхо: отпечаток ладони");
        yield return Take("Карманные часы");
        yield return Take("Револьвер");
        yield return Use("Дверь на улицу", keepOpen: true);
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

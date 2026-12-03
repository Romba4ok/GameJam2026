using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

// Проходит игру в собранном приложении: ходит ногами, открывает двери, решает загадки.
// Запуск: TheThirteenthHour.exe -selftest <папка для снимков>
public class Autopilot : MonoBehaviour
{
    public string shots;
    int checks;
    float deadline;

    static Main M => Main.I;
    static GameState S => Main.I.State;
    static StubPlayer P => Main.I.PlayerObject.GetComponent<StubPlayer>();
    static Vector3 At => Main.I.PlayerObject.transform.position;

    void OnEnable() => Application.logMessageReceived += OnLog;
    void OnDisable() => Application.logMessageReceived -= OnLog;

    void OnLog(string message, string trace, LogType type)
    {
        if (type == LogType.Exception) Fail("исключение: " + message + "\n" + trace);
    }

    void Update()
    {
        if (deadline > 0 && Time.realtimeSinceStartup > deadline) Fail("превышено время прохождения");
    }

    void Fail(string why)
    {
        deadline = 0;
        Debug.Log("AUTOTEST FAIL: " + why + (M != null && M.PlayerObject ? $" [локация {M.LoadedLocation}, позиция {At}]" : ""));
        StopAllCoroutines();
        Application.Quit(1);
    }

    bool Check(bool condition, string title)
    {
        if (!condition)
        {
            Fail(title);
            return false;
        }
        checks++;
        Debug.Log("AUTOTEST PASS: " + title);
        return true;
    }

    static IEnumerator Wait(float seconds) => new WaitForSecondsRealtime(seconds);

    IEnumerator Ready()
    {
        yield return Wait(0.2f);
        while (M.Busy) yield return null;
        yield return Wait(0.2f);
    }

    IEnumerator Shot(string name)
    {
        yield return Wait(0.6f);
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, name + ".png"));
        yield return Wait(0.4f);
    }

    void CloseDialogs()
    {
        for (var i = 0; i < 20 && M.UI.Panel == "modal"; i++) M.UI.Choose(0);
    }

    IEnumerator Walk(float x, float z)
    {
        var until = Time.realtimeSinceStartup + 15f;
        while (new Vector2(At.x - x, At.z - z).magnitude > 0.35f)
        {
            if (Time.realtimeSinceStartup > until) { Fail($"не дойти до ({x}, {z})"); yield break; }
            P.WalkTo = new Vector3(x, 0, z);
            yield return null;
        }
        P.WalkTo = null;
    }

    static Interactable Find(string title) => Interactable.All.FirstOrDefault(i => i.title == title);

    // Дойти по центральному проходу, подойти к объекту, убедиться что он в фокусе, взаимодействовать.
    IEnumerator Use(string title, string choice = null, bool keepOpen = false)
    {
        var it = Find(title);
        if (it == null) { Fail("нет активного объекта: " + title); yield break; }
        var goal = it.Point;
        var lineZ = Mathf.Abs(goal.x) < 0.5f ? goal.z + (At.z < goal.z ? -1.7f : 1.7f) : goal.z;
        yield return Walk(0, At.z);
        yield return Walk(0, lineZ);
        var until = Time.realtimeSinceStartup + 10f;
        while (M.FindFocus() != it)
        {
            if (Time.realtimeSinceStartup > until) { Fail("объект не берётся в фокус: " + title); yield break; }
            P.WalkTo = goal;
            yield return null;
        }
        P.WalkTo = null;
        it.Interact(M.PlayerObject);
        yield return null;
        if (keepOpen) yield break;
        if (choice != null)
        {
            var index = M.UI.Choices.FindIndex(c => c.label.Contains(choice));
            if (index < 0) { Fail($"нет варианта «{choice}» у {title}"); yield break; }
            M.UI.Choose(index);
        }
        yield return Ready();
        CloseDialogs();
        yield return Wait(0.15f);
    }

    IEnumerator Door(string title, string expected)
    {
        yield return Use(title);
        yield return Ready();
        CloseDialogs();
        yield return Wait(0.2f);
        Check(M.LoadedLocation == expected, $"переход «{title}» → {expected}");
    }

    IEnumerator Fight(string id)
    {
        var until = Time.realtimeSinceStartup + 40f;
        while (true)
        {
            var enemy = FindObjectsByType<StubEnemy>(FindObjectsSortMode.None).FirstOrDefault(e => e.id == id);
            if (enemy == null) yield break;
            if (Time.realtimeSinceStartup > until) { Fail("враг не побеждён: " + id); yield break; }
            CloseDialogs();
            if (!M.TimeStopped) P.StopTime();
            P.RestoreTime(5);
            enemy.TakeDamage(25);
            yield return Wait(0.25f);
        }
    }

    IEnumerator Start()
    {
        Directory.CreateDirectory(shots);
        deadline = Time.realtimeSinceStartup + 300f;
        while (M == null || M.PlayerObject == null || M.UI.Panel != "menu") yield return null;
        yield return Shot("00_menu");

        M.NewGame();
        yield return Ready();
        Check(M.LoadedLocation == "Office" && M.UI.Panel == "modal", "новая игра открывает пролог в кабинете");
        CloseDialogs();
        yield return Shot("01_office");

        yield return Use("Дверь на улицу");
        Check(M.LoadedLocation == "Office", "дверь кабинета заперта до осмотра");
        yield return Use("Письмо");
        yield return Use("Карманные часы");
        yield return Use("Револьвер");
        yield return Use("Эхо: целый документ");
        Check(S.Quests.Completed.Contains("q_letter"), "квест «Письмо самому себе» выполнен");
        yield return Door("Дверь на улицу", "London");
        yield return Shot("02_london");

        yield return Use("Мастерская часовщика");
        Check(M.LoadedLocation == "London", "мастерская заперта без алиби");
        yield return Use("Убийство, которого ещё не было");
        yield return Use("Констебль Эдвард Хейл");
        yield return Use("Элеонора");
        yield return Use("Эхо 23:45");
        yield return Shot("03_echo");
        Check(S.Inventory.Count("echo_alley") == 1, "эхо переулка дало улику");
        yield return Door("Кабинет", "Office");
        yield return Use("Доска расследования", keepOpen: true);
        Check(M.UI.Panel == "board" && !S.Conclude(new[] { "testimony_constable", "echo_alley" }).ok, "неполный вывод отклонён");
        Check(S.Conclude(new[] { "testimony_constable", "testimony_eleanor", "echo_alley" }).ok, "ложное алиби раскрыто");
        yield return Shot("04_board");
        M.UI.Close();
        yield return Door("Дверь на улицу", "London");
        yield return Door("Мастерская часовщика", "Clockmaker");
        yield return Shot("05_clockmaker");

        yield return Fight("faceless_1");
        Check(S.Has("faceless_defeated") && P.HasAbility("unlock_stop"), "Безликий побеждён, открыта остановка времени");
        yield return Wait(8f);
        yield return Walk(0, 16);
        P.WalkTo = new Vector3(0, 0, 23);
        yield return Wait(1.2f);
        P.WalkTo = null;
        Check(!S.Has("mechanism_passed") && At.z < 19.5f, "без остановки времени механизм отбрасывает");
        P.RestoreTime(100);
        Check(P.StopTime(), "время остановлено");
        yield return Walk(0, 26.5f);
        yield return Wait(0.2f);
        Check(S.Has("mechanism_passed"), "механизм пройден в остановленном времени");
        yield return Shot("06_mechanism");
        yield return Wait(5f);
        yield return Walk(0, 29);
        var armored = FindObjectsByType<StubEnemy>(FindObjectsSortMode.None).First(e => e.id == "clockwork_1");
        Check(!armored.TakeDamage(25), "броня не пробивается без остановки");
        yield return Fight("clockwork_1");
        yield return Walk(0, 44);
        yield return Use("Записка часовщика");
        yield return Use("Часовой замок", keepOpen: true);
        Check(!M.UI.TryClock(10, 0) && M.UI.TryClock(11, 45), "часовой замок открывается только на 11:45");
        yield return Walk(0, 54);
        yield return Use("Воспоминание часовщика", "Восстановить");
        yield return Use("Заказ на механизм");
        yield return Shot("07_memory");
        yield return Door("Часы тянут назад", "Office");
        Check(P.HasAbility("unlock_rewind"), "после мастерской открыта перемотка");

        var fragments = S.Inventory.Count("fragment");
        GameEvents.RaisePlayerDied();
        yield return Wait(1f);
        yield return Shot("08_death");
        yield return Wait(4f);
        yield return Ready();
        Check(S.Cycles == 1 && !S.Dead && S.Inventory.Count("fragment") == fragments - fragments * 30 / 100, "наследование после смерти");
        Check(P.HasAbility("unlock_stop") && S.Inventory.Count("doc_commission") == 1, "способности и документы сохранены");

        yield return Use("Механизм часов", keepOpen: true);
        Check(S.Buy("stop_duration_1") && P.HasUpgrade("stop_duration_1"), "улучшение куплено");
        yield return Shot("09_upgrades");
        M.UI.Close();
        yield return Use("Новое письмо");
        yield return Door("Дверь на улицу", "London");
        yield return Door("Заброшенная лечебница", "Asylum");
        yield return Shot("10_asylum");

        P.WalkTo = new Vector3(0, 0, 20);
        yield return Wait(4.5f);
        P.WalkTo = null;
        Check(At.z < 18f && At.y > -1f, "через провал не пройти, падение возвращает к входу");
        yield return Use("Временной якорь");
        yield return Use("Восстановление прошлого");
        yield return Walk(0, 20);
        Check(At.y > -0.5f, "восстановленный мост держит игрока");
        yield return Shot("11_bridge");
        yield return Fight("forgotten_1");
        yield return Use("Редкое воспоминание");
        yield return Walk(0, 36);
        yield return Use("Человек в петле", "Пожертвовать");
        Check(S.Has("witness_saved") && S.Inventory.Count("testimony_witness") == 1, "свидетель спасён жертвой");
        yield return Door("Архив разрушенных линий", "Archive");
        yield return Shot("12_archive");
        yield return Use("Медицинская карта");
        yield return Use("Фотография");
        yield return Use("Смех Эмили", "Восстановить");
        yield return Use("Журнал опытов");
        yield return Use("Доска расследования", keepOpen: true);
        Check(S.Conclude(new[] { "doc_commission", "doc_medical", "photo_emily" }).ok, "связь Артура с механизмом доказана");
        M.UI.Close();
        yield return Wait(0.3f);

        M.ToMenu();
        yield return Wait(0.3f);
        Check(M.Continue(), "продолжение из сохранения");
        yield return Ready();
        Check(M.LoadedLocation == "Archive" && S.Has("witness_saved") && P.HasUpgrade("stop_duration_1") && P.HasAbility("unlock_restore"),
            "сохранение восстанавливает место, решения, улучшения и способности");

        yield return Door("Подземный собор", "Cathedral");
        yield return Shot("13_cathedral");
        Check(Find("Часовой механизм") == null && S.AvailableEndings().Count == 0, "до победы над боссом выбора нет");
        yield return Walk(0, 8);
        yield return Fight("doppelganger");
        yield return Walk(0, 25);
        yield return Use("Часовой механизм", keepOpen: true);
        Check(M.UI.Choices.Count == 4, "доступны четыре концовки");
        yield return Shot("14_choice");
        M.UI.Choose(M.UI.Choices.FindIndex(c => c.label.Contains("Уничтожить")));
        Check(M.UI.Panel == "ending" && S.Ending == "redemption", "концовка «Искупление»");
        yield return Shot("15_ending");

        M.NewGame(true);
        yield return Ready();
        CloseDialogs();
        Check(M.LoadedLocation == "Office" && S.Has("looped") && S.Inventory.Items.Count == 0 && !P.HasAbility("unlock_stop"), "«Снова полночь» начинает чистый круг");

        Debug.Log($"AUTOTEST DONE: {checks} проверок пройдено");
        deadline = 0;
        SaveSystem.Erase();
        Application.Quit(0);
    }
}

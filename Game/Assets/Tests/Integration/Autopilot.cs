#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering.Universal;

// Проходит игру в собранном приложении: ходит ногами, открывает двери, решает загадки.
// Запуск: TheThirteenthHour.exe -selftest <папка для снимков>
public class Autopilot : MonoBehaviour
{
    public string shots;
    string volumeProbe; // "write" или "read": проверка сохранения громкости между запусками
    int checks;
    float deadline;
    string touched = ""; // настоящие нажатия во время прогона: сам автопилот клавиш не нажимает

    static Main M => Main.I;
    static GameState S => Main.I.State;
    static PlayerController P => PlayerController.Current;
    static Vector3 At => Main.I.PlayerObject.transform.position;

    // Запуск: TheThirteenthHour.exe -selftest <папка для снимков>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var args = Environment.GetCommandLineArgs();
        var at = Array.IndexOf(args, "-selftest");
        if (at < 0 || at + 1 >= args.Length) return;
        var probe = Array.IndexOf(args, "-volumeprobe");
        SaveSystem.FileName = "selftest_save.json";
        SaveSystem.Erase();
        var pilot = new GameObject("Autopilot").AddComponent<Autopilot>();
        pilot.shots = args[at + 1];
        if (probe >= 0 && probe + 1 < args.Length) pilot.volumeProbe = args[probe + 1];
        DontDestroyOnLoad(pilot.gameObject);
    }

    void OnEnable() => Application.logMessageReceived += OnLog;
    void OnDisable() => Application.logMessageReceived -= OnLog;

    void OnLog(string message, string trace, LogType type)
    {
        if (type == LogType.Exception) Fail("исключение: " + message + "\n" + trace);
    }

    void Update()
    {
        if (Input.anyKeyDown)
            foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
                if (Input.GetKeyDown(key))
                {
                    Debug.Log($"AUTOTEST TOUCH: нажата {key} на {Time.realtimeSinceStartup:0.0} с");
                    touched += key + " ";
                }
        if (deadline > 0 && Time.realtimeSinceStartup > deadline) Fail("превышено время прохождения");
    }

    void Fail(string why)
    {
        deadline = 0;
        Debug.Log("AUTOTEST FAIL: " + why + (M != null && M.PlayerObject ? $" [локация {M.LoadedLocation}, позиция {At}]" : "")
            + (touched == "" ? "" : $" ВНИМАНИЕ: во время прогона в окне игры нажимали: {touched}— не трогайте клавиатуру и мышь и повторите"));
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

    // met — повод остановиться раньше точки: идти дальше уже незачем.
    IEnumerator Walk(float x, float z, Func<bool> met = null)
    {
        var until = Time.realtimeSinceStartup + 15f;
        while (new Vector2(At.x - x, At.z - z).magnitude > 0.35f && (met == null || !met()))
        {
            if (Time.realtimeSinceStartup > until) { Fail($"не дойти до ({x}, {z}), панель «{M.UI.Panel}», управление {P.ControlsEnabled}, время {Time.timeScale}, жив {!P.IsDead}, окно в фокусе {Application.isFocused}"); yield break; }
            P.WalkTo = new Vector3(x, 0, z);
            yield return null;
        }
        P.WalkTo = null;
    }

    // Ближайший: одноимённых объектов (якорей) в локации несколько, а порядок в списке не гарантирован.
    static Interactable Find(string title) => Interactable.All.Where(i => i.title == title).OrderBy(i => Vector3.Distance(At, i.Point)).FirstOrDefault();

    // Дойти по центральному проходу, подойти к объекту, убедиться что он в фокусе, взаимодействовать.
    IEnumerator Use(string title, string choice = null, bool keepOpen = false)
    {
        var it = Find(title);
        if (it == null) { Fail("нет активного объекта: " + title); yield break; }
        var goal = it.Point;
        var office = M.LoadedLocation == "Office";
        var lane = office ? -2.2f : 0f; // посреди кабинета стоит стол
        var lineZ = Mathf.Abs(goal.x - lane) < 0.5f ? goal.z + (At.z < goal.z ? -1.7f : 1.7f) : goal.z;
        var desk = office && goal.y < 1.2f && goal.z > 2.7f && goal.z < 3.5f && goal.x > -1f && goal.x < 1.8f; // вещи на столе берут спереди
        var door = office && goal.x > 4f; // к двери обходят стол и кресло сзади
        if (desk) lineZ = 1.9f;
        if (door) lineZ = 5.5f;
        if (office && goal.z > 7f) lineZ = goal.z - 1.4f;
        yield return Walk(lane, At.z);
        yield return Walk(lane, lineZ);
        if (desk) yield return Walk(goal.x, lineZ);
        if (door) yield return Walk(3.9f, lineZ);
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

    static Enemy Foe(string id) => FindObjectsByType<Enemy>(FindObjectsSortMode.None).FirstOrDefault(e => e.Id == id && !e.IsDead);

    // Держит персонажа живым и снаряжённым: проверяем механику, а не меткость.
    static void Sustain()
    {
        P.RestoreHealth(100);
        P.RestoreTime(100);
        P.Resupply();
    }

    // Стреляет настоящим револьвером; перед Часовым и якорями пользуется остановкой времени.
    IEnumerator Fight(string id)
    {
        var until = Time.realtimeSinceStartup + 90f;
        var shots = 0;
        while (true)
        {
            var enemy = Foe(id);
            if (enemy == null) yield break;
            if (Time.realtimeSinceStartup > until) { Fail($"враг не побеждён: {id}, здоровье {enemy.Health:0}, выстрелов {shots}"); yield break; }
            CloseDialogs();
            Sustain();
            Vector3? aim = enemy.Centre;
            if (enemy is Clockwork guard)
            {
                if (!guard.CoreOpen) aim = null;
                else if (!TimeController.Stopped) P.TryStopTime();
            }
            else if (enemy is Forgotten spirit && !spirit.Visible) P.TryStopTime();
            else if (enemy is Doppelganger boss && boss.Shielded)
            {
                if (!TimeController.Stopped) P.TryStopTime();
                var anchor = boss.Anchors.First(a => a && !a.IsDead);
                aim = anchor.transform.position + Vector3.up * 1.4f;
            }
            if (aim.HasValue && P.Fire(aim.Value) != null) shots++;
            yield return Wait(0.1f);
        }
    }

    // Оформление локации: все материалы на месте, частота кадров записана, обзорные снимки с свободной камеры.
    IEnumerator Survey(string label, params (Vector3 from, Vector3 to)[] views)
    {
        var broken = FindObjectsByType<Renderer>(FindObjectsSortMode.None)
            .Where(r => r.sharedMaterials.Any(m => !m || !m.shader.isSupported || m.shader.name == "Hidden/InternalErrorShader"))
            .Select(r => r.name).Distinct().Take(5).ToArray();
        if (!Check(broken.Length == 0, $"материалы на месте: {label} {string.Join(", ", broken)}")) yield break;
        var sync = QualitySettings.vSyncCount;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        yield return Wait(0.5f);
        int frames = 0;
        float total = 0, worst = 0;
        while (total < 2f)
        {
            yield return null;
            frames++;
            total += Time.unscaledDeltaTime;
            worst = Mathf.Max(worst, Time.unscaledDeltaTime);
        }
        QualitySettings.vSyncCount = sync;
        Debug.Log($"AUTOTEST FPS {label}: среднее {frames / total:0}, худший кадр {worst * 1000:0} мс, {Screen.width}x{Screen.height}");
        for (var i = 0; i < views.Length; i++)
        {
            var camera = new GameObject("Tour").AddComponent<Camera>();
            camera.depth = 50;
            camera.fieldOfView = 62;
            camera.nearClipPlane = 0.1f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RenderSettings.fogColor;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camera.transform.position = views[i].from;
            camera.transform.LookAt(views[i].to);
            yield return Shot($"view_{label}_{i}");
            Destroy(camera.gameObject);
        }
    }

    static (Vector3, Vector3) View(float x, float y, float z, float tx, float ty, float tz) => (new Vector3(x, y, z), new Vector3(tx, ty, tz));

    // Камера в углу кабинета не должна выходить за стены.
    IEnumerator CameraStaysInside()
    {
        var inside = true;
        foreach (var yaw in new[] { 0f, 45f, -45f, 90f, -90f })
        {
            yield return Walk(-2.2f, 1f);
            P.View.Yaw = yaw;
            yield return Wait(0.7f);
            var lens = P.View.Lens.transform.position;
            inside &= Mathf.Abs(lens.x) < 5f && lens.z > -0.05f && lens.z < 7.9f && lens.y < 4.7f && lens.y > 0.2f;
        }
        P.View.Yaw = 0;
        Check(inside, "камера не проходит сквозь стены кабинета");
    }

    // Снимки револьвера: выстрел временной пулей и крупный план сбоку.
    IEnumerator RevolverShots()
    {
        P.ApplyUpgrade("temporal_bullet_1");
        P.CycleAmmo();
        P.Fire(At + P.transform.forward * 20f + Vector3.up * 1.4f);
        yield return Wait(0.15f);
        yield return Shot("revolver_game");
        var close = new GameObject("CloseUp").AddComponent<Camera>();
        close.depth = 50;
        close.fieldOfView = 30;
        P.Fire(At + P.transform.forward * 20f + Vector3.up * 1.4f);
        yield return Wait(0.35f); // рука ещё поднята: Shot() ждёт дольше, поэтому снимаем сами
        var hand = P.Model.Muzzle.position - P.transform.forward * 0.2f;
        close.transform.position = hand + P.transform.right * 1.1f + P.transform.forward * 0.25f + Vector3.up * 0.15f;
        close.transform.LookAt(hand);
        yield return null;
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, "revolver_close.png"));
        yield return Wait(0.4f);
        Destroy(close.gameObject);
    }

    IEnumerator Arenas()
    {
        foreach (var arena in Main.Arenas)
        {
            M.UI.DebugArena(arena);
            yield return Ready();
            CloseDialogs();
            yield return Wait(0.5f);
            if (!Check(M.LoadedLocation == arena && FindObjectsByType<Enemy>(FindObjectsSortMode.None).Length > 0, "арена запускается: " + arena)) yield break;
            yield return Shot("arena_" + arena);
            if (arena == "combat_arena") yield return RevolverShots();
        }
        M.UI.DebugArena("time_lab");
        yield return Ready();
        Sustain();
        yield return Walk(0, 20);
        yield return Wait(0.2f);
        var lever = Find("Разрушенный мост");
        lever.Interact(M.PlayerObject);
        yield return Wait(0.2f);
        CloseDialogs();
        Sustain();
        yield return Walk(0, 30);
        Check(At.y > -0.5f && At.z > 29f, "в лаборатории восстановленный мост проходим");
        M.ToMenu();
        yield return Wait(0.3f);
    }

    // Главное меню: вступление, все экраны, подтверждение выхода и переход в игру кнопкой «Новая игра».
    IEnumerator MainMenu()
    {
        yield return Wait(1.2f);
        yield return Shot("00a_intro");
        M.UI.SkipIntro();
        yield return Wait(0.5f);
        yield return Shot("00_menu");
        yield return Wait(2f);
        yield return Shot("00_menu_later");
        yield return Measure("menu");
        M.UI.Press(1);
        Check(M.UI.Panel == "menu" && !M.UI.Departing, "без сохранения «Продолжить» не нажимается");
        M.UI.Press(2);
        Check(M.UI.Panel == "settings" && M.UI.Transitioning, "«Настройки» открывают панель настроек с переходом");
        M.UI.Back();
        Check(M.UI.Panel == "settings", "во время перехода повторные нажатия не принимаются");
        yield return Wait(0.22f);
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, "00b_opening.png"));
        yield return Shot("00c_settings");
        Check(!M.UI.Transitioning, "переход в настройки закончился");
        yield return Volumes();
        M.UI.Back();
        Check(M.UI.Panel == "menu", "«Назад» возвращает в главное меню");
        M.UI.Press(3);
        Check(M.UI.Panel == "menu", "пока панель растворяется, меню не нажимается");
        yield return Wait(0.7f);
        M.UI.Press(3);
        Check(M.UI.Panel == "controls" && M.UI.Transitioning, "«Управление» открывает список клавиш с переходом");
        M.UI.Back();
        Check(M.UI.Panel == "controls", "во время перехода «Назад» не принимается");
        yield return Wait(0.4f);
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, "00e_controls_opening.png"));
        yield return Wait(0.5f);
        Check(!M.UI.Transitioning, "переход в управление закончился");
        yield return Shot("00e_controls");
        M.UI.ScrollControls(3);
        yield return Wait(0.5f);
        yield return Shot("00e_controls_scrolled");
        M.UI.ScrollControls(100);
        yield return Wait(0.5f);
        yield return Shot("00e_controls_end");
        M.UI.Back();
        Check(M.UI.Panel == "menu", "«Назад» из управления возвращает в главное меню");
        yield return Wait(0.7f);
        M.UI.Press(4);
        Check(M.UI.Panel == "confirm", "«Выход» спрашивает подтверждение");
        yield return Shot("00f_exit");
        M.UI.Confirm(false);
        Check(M.UI.Panel == "menu", "отмена выхода возвращает в меню");
        yield return Wait(0.5f);
        M.UI.Press(0);
        Check(M.UI.Departing, "«Новая игра» запускает переход");
        yield return Wait(0.8f);
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, "00g_leaving.png"));
        var until = Time.realtimeSinceStartup + 20f;
        while (M.UI.Departing || M.Busy || M.LoadedLocation != "Office")
        {
            if (Time.realtimeSinceStartup > until) { Fail("переход из меню в кабинет не случился"); yield break; }
            yield return null;
        }
    }

    static float Loudness()
    {
        var data = new float[1024];
        AudioListener.GetOutputData(data, 0);
        return Mathf.Sqrt(data.Sum(v => v * v) / data.Length);
    }

    IEnumerator Listen(Action<float> result)
    {
        yield return Wait(0.4f);
        var loudest = 0f;
        for (var i = 0; i < 20; i++)
        {
            yield return Wait(0.05f);
            loudest = Mathf.Max(loudest, Loudness());
        }
        result(loudest);
    }

    // Ползунки действуют на настоящий звук: значения доходят до AudioMixer, на нуле наступает тишина.
    IEnumerator Volumes()
    {
        var sounds = M.Sounds;
        var mixer = Resources.Load<AudioMixer>("GameMixer");
        var keys = new[] { "MasterVolume", "MusicVolume", "SFXVolume" };
        var kept = keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetFloat(k) : (float?)null).ToArray();
        sounds.Master = 0.8f;
        sounds.Music = 0.55f;
        sounds.Effects = 0.7f;
        yield return Wait(0.2f);
        bool At(string key, float volume) => mixer.GetFloat(key, out var db) && Mathf.Abs(db - Sounds.Decibels(volume)) < 0.1f;
        Check(At("MasterVolume", 0.8f) && At("MusicVolume", 0.55f) && At("SFXVolume", 0.7f), "громкости дошли до AudioMixer");
        float all = 0, master = 0, both = 0, music = 0;
        yield return Listen(v => all = v);
        sounds.Master = 0f;
        yield return Listen(v => master = v);
        sounds.Master = 0.8f;
        sounds.Music = 0f;
        sounds.Effects = 0f;
        yield return Listen(v => both = v);
        sounds.Music = 0.55f;
        yield return Listen(v => music = v);
        Debug.Log($"AUTOTEST SOUND всё {all:0.00000}, общая 0: {master:0.00000}, музыка и эффекты 0: {both:0.00000}, только музыка {music:0.00000}");
        Check(all > 0.0005f && master < 0.00002f, "общая громкость 0% выключает весь звук");
        Check(both < 0.0002f, "музыка и эффекты 0%: все источники заведены в свои группы");
        Check(music > 0.0005f, "музыка слышна, когда выключены только эффекты");
        for (var i = 0; i < keys.Length; i++)
            if (kept[i] is float value) PlayerPrefs.SetFloat(keys[i], value);
            else PlayerPrefs.DeleteKey(keys[i]);
        sounds.ApplyVolumes();
        PlayerPrefs.Save();
    }

    // Два запуска подряд: «write» меняет громкость музыки, «read» проверяет её после перезапуска и возвращает прежнюю.
    IEnumerator VolumeProbe()
    {
        const string key = "MusicVolume", had = "probe_had", kept = "probe_value";
        yield return Wait(0.5f);
        if (volumeProbe == "write")
        {
            PlayerPrefs.SetInt(had, PlayerPrefs.HasKey(key) ? 1 : 0);
            PlayerPrefs.SetFloat(kept, M.Sounds.Music);
            M.Sounds.Music = 0.33f;
            PlayerPrefs.Save();
            Check(Mathf.Approximately(M.Sounds.Music, 0.33f), "перед перезапуском выбрана громкость музыки 33%");
        }
        else
        {
            var mixer = Resources.Load<AudioMixer>("GameMixer");
            var loaded = M.Sounds.Music;
            var applied = mixer.GetFloat(key, out var db) && Mathf.Abs(db - Sounds.Decibels(0.33f)) < 0.1f;
            if (PlayerPrefs.GetInt(had) == 1) PlayerPrefs.SetFloat(key, PlayerPrefs.GetFloat(kept));
            else PlayerPrefs.DeleteKey(key);
            PlayerPrefs.DeleteKey(had);
            PlayerPrefs.DeleteKey(kept);
            PlayerPrefs.Save();
            Check(Mathf.Approximately(loaded, 0.33f) && applied, "после перезапуска громкость загружена и применена к AudioMixer");
        }
        Debug.Log($"AUTOTEST DONE: {checks} проверок пройдено");
        deadline = 0;
        Application.Quit(0);
    }

    // Замер частоты кадров на месте.
    IEnumerator Measure(string label)
    {
        var sync = QualitySettings.vSyncCount;
        var cap = Application.targetFrameRate;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        yield return Wait(0.5f);
        int frames = 0;
        float total = 0, worst = 0;
        while (total < 3f)
        {
            yield return null;
            frames++;
            total += Time.unscaledDeltaTime;
            worst = Mathf.Max(worst, Time.unscaledDeltaTime);
        }
        QualitySettings.vSyncCount = sync;
        Application.targetFrameRate = cap;
        Debug.Log($"AUTOTEST FPS {label}: среднее {frames / total:0}, худший кадр {worst * 1000:0} мс, {Screen.width}x{Screen.height}");
    }

    // Журнал заданий на настоящих делах игрока: открытие, выбор, закрытие без побочных эффектов.
    IEnumerator CaseBook()
    {
        var ui = M.UI;
        var fragments = S.Inventory.Count("fragment");
        var flags = S.Flags.Count;
        var energy = P.Energy;
        var current = S.Quests.Current();
        ui.Open("quests");
        yield return Wait(0.3f);
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, "04d_quests_opening.png"));
        yield return Wait(0.6f);
        Check(ui.QuestsSettled && Time.timeScale == 0f && !P.ControlsEnabled && Cursor.visible, "журнал открыт: игра стоит, персонаж не слушает ввод, курсор виден");
        Check(ui.QuestSelected == current.id, "по умолчанию выбрано текущее дело");
        yield return Shot("04d_quests");
        ui.QuestPick("q_murder");
        yield return Wait(0.12f);
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, "04e_quests_turning.png"));
        yield return Shot("04e_quests_done");
        Check(ui.QuestSelected == "q_murder" && S.Quests.Completed.Contains("q_murder"), "выполненное дело открывается из списка");
        ui.QuestPick("q_thirteen");
        Check(ui.QuestSelected == "q_murder", "ещё не начатое дело не открывается");
        ui.QuestPick(current.id);
        ui.QuestPick("q_letter");
        ui.QuestPick(current.id);
        Check(ui.QuestSelected == current.id, "быстрые переключения оставляют последнее выбранное");
        ui.QuestsBack();
        ui.QuestPick("q_letter");
        Check(ui.Panel == "quests" && ui.QuestSelected == current.id, "пока журнал гаснет, нажатия не принимаются");
        yield return Wait(0.5f);
        Check(ui.Panel == "" && Time.timeScale == 1f && P.ControlsEnabled, "«Назад» возвращает в игру");
        Check(S.Inventory.Count("fragment") == fragments && S.Flags.Count == flags && Mathf.Abs(P.Energy - energy) < 5f, "просмотр журнала не выдаёт наград и ничего не тратит");
    }

    // Доска на настоящих уликах игрока: выбор, нити, изучение, перестановка и вывод про алиби.
    IEnumerator Evidence()
    {
        var ui = M.UI;
        yield return Wait(0.3f);
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, "04_board_opening.png"));
        yield return Wait(1.6f);
        Check(ui.Panel == "board" && ui.BoardSettled && Time.timeScale == 0f && !P.ControlsEnabled, "доска открыта: игра стоит, персонаж не слушает ввод");
        Check(ui.BoardSelected == "pocket_watch" && ui.BoardCards.Contains("testimony_constable") && ui.BoardCards.All(id => S.Inventory.Count(id) > 0),
            "на доске только найденные улики, в центре карманные часы");
        yield return Shot("04_board");
        ui.BoardPin("testimony_constable");
        Check(ui.BoardLinking == "testimony_constable", "щелчок по кнопке начинает нить");
        ui.BoardBack();
        Check(ui.BoardLinking == "" && ui.Panel == "board", "Esc сначала отменяет нить");
        ui.BoardPin("testimony_constable");
        ui.BoardPin("testimony_eleanor");
        ui.BoardPin("testimony_eleanor");
        ui.BoardPin("echo_alley");
        Check(S.Board.Links.Count == 2 && !ui.BoardTie("echo_alley", "testimony_eleanor"), "две нити натянуты, повторная отклонена");
        Check(ui.BoardTie("pocket_watch", "doc_newspaper") && ui.BoardCut("doc_newspaper", "pocket_watch") && S.Board.Links.Count == 2, "лишняя нить снимается");
        ui.BoardSelect("echo_alley");
        yield return Shot("04_board_threads");
        ui.BoardPin("echo_alley");
        yield return Shot("04_board_linking");
        ui.BoardBack();
        ui.BoardInspect("doc_newspaper");
        yield return Shot("04_board_newspaper");
        ui.BoardBack();
        ui.BoardInspect("testimony_eleanor");
        yield return Shot("04_board_details");
        ui.BoardBack();
        Check(ui.Panel == "board" && ui.BoardView == "", "«Закрыть» возвращает к доске");
        ui.BoardMove("echo_alley", new Vector2(9000, 9000));
        var moved = ui.BoardCardRect("echo_alley");
        Check(moved.xMax <= BoardLayout.Inside.xMax + 0.5f && moved.yMax <= BoardLayout.Inside.yMax + 0.5f && S.Board.Places.ContainsKey("echo_alley"), "карточка переставляется и не выходит за рамку");
        S.Board.Places.Clear();
        ui.BoardSelect("testimony_constable");
        ui.BoardAskConclusion();
        Check(ui.BoardView == "choose" && ui.BoardChecked.Count == 3, "в окне вывода отмечены связанные улики");
        ui.BoardCheck("echo_alley");
        Check(!ui.BoardSubmit() && ui.BoardView == "result" && !S.Has("alibi_solved"), "неполный вывод отклонён");
        yield return Shot("04_board_wrong");
        ui.BoardBack();
        ui.BoardAskConclusion();
        yield return Shot("04_board_choose");
        Check(ui.BoardSubmit() && S.Has("alibi_solved") && S.Inventory.Count("key_workshop") == 1, "ложное алиби раскрыто");
        yield return Shot("04_board_result");
        ui.BoardBack();
        yield return Shot("04_board_solved");
        Check(!ui.BoardCut("testimony_constable", "testimony_eleanor"), "подтверждённая нить остаётся");
        ui.BoardBack();
        Check(ui.Panel == "board", "закрытие доски плавное");
        yield return Wait(0.5f);
        Check(ui.Panel == "" && Time.timeScale == 1f && P.ControlsEnabled, "после доски управление вернулось, пауза не открылась");
        for (var i = 0; i < 5; i++)
        {
            ui.Open("board");
            yield return null;
            ui.Close();
        }
        Check(ui.Panel == "" && S.Board.Links.Count == 2, "частое открытие доски без сбоев, нити на месте");
    }

    // Инвентарь на настоящих предметах игрока: вкладки, выбор, документ, лист воспоминания, страницы, закрытие.
    IEnumerator Notebook()
    {
        var ui = M.UI;
        ui.Open("inventory");
        yield return Wait(0.3f);
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, "04a_inventory_opening.png"));
        yield return Wait(0.6f);
        Check(ui.InventorySettled && Time.timeScale == 0f && !P.ControlsEnabled, "инвентарь открыт: игра стоит, персонаж не слушает ввод");
        Check(ui.InventoryCategory == 3 && ui.InventorySelected.StartsWith("testimony_"), "первой открыта вкладка улик с настоящим предметом");
        ui.InventoryPick("echo_alley");
        Check(ui.InventorySelected == "echo_alley", "щелчок по предмету выбирает его");
        yield return Shot("04b_inventory");
        ui.InventoryPick("key_workshop");
        Check(ui.InventorySelected == "echo_alley", "предмет чужой категории не выбирается");
        ui.InventoryTab(4);
        ui.InventoryPick("pocket_watch");
        Check(ui.InventorySelected == "pocket_watch", "магические предметы: часы и револьвер");
        yield return Shot("04b_magic");
        ui.InventoryAct();
        Check(ui.InventorySheet == "", "у обычного предмета нет действий");
        ui.InventoryTab(2);
        Check(ui.InventorySelected == "key_workshop", "ключ констебля лежит во вкладке ключей");
        yield return Shot("04b_keys");
        ui.InventoryTab(1);
        Check(ItemDb.Items[ui.InventorySelected].type == "document", "вкладка документов показывает документы");
        yield return Shot("04b_documents");
        var read = ui.InventorySelected;
        ui.InventoryAct();
        Check(ui.InventorySheet == "read", "«Прочитать» открывает лист документа");
        yield return Shot("04b_read");
        ui.InventoryTab(2);
        ui.InventoryBack();
        Check(ui.Panel == "inventory" && ui.InventorySheet == "" && ui.InventoryCategory == 1 && ui.InventorySelected == read, "«Назад» сначала закрывает лист и возвращает к тому же предмету");

        // Пробные предметы только в памяти: без события изменения они не попадают в сохранение.
        var fragments = S.Inventory.Count("fragment");
        S.Inventory.Add("memory_lullaby");
        var borrowed = S.Inventory.Add("doc_letter");
        ui.InventoryPick("doc_letter");
        yield return Shot("04b_long_text");
        ui.InventoryTab(0);
        ui.InventoryPick("memory_lullaby");
        yield return Shot("04b_lullaby");
        S.Inventory.Remove("memory_lullaby");
        var had = S.Inventory.Count("memory_emily");
        S.Inventory.Add("memory_emily");
        ui.InventoryPick("memory_emily");
        yield return Shot("04b_memory");
        ui.InventoryAct();
        Check(ui.InventorySheet == "memory", "у уникального воспоминания можно решить судьбу");
        yield return Shot("04b_choice");
        ui.InventoryBack();
        Check(had == 0 && S.Inventory.Count("memory_emily") == 1 && S.Inventory.Fate("memory_emily") == "" && S.Inventory.Count("fragment") == fragments,
            "просмотр ничего не тратит и не начисляет");
        S.Inventory.Remove("memory_emily");
        if (borrowed) S.Inventory.Remove("doc_letter");
        ui.InventoryTab(3);
        ui.InventoryTab(0);
        yield return Shot("04b_memories_now");

        InventoryLayout.PerPage = 1;
        ui.InventoryTab(3);
        var first = ui.InventorySelected;
        ui.InventoryFlip(1);
        Check(ui.InventorySelected != first && ui.InventorySelected != "", "перелистывание открывает следующую страницу");
        yield return Shot("04b_pages");
        ui.InventoryFlip(-1);
        Check(ui.InventorySelected == first, "и возвращает обратно");
        InventoryLayout.PerPage = 12;

        ui.InventoryBack();
        Check(ui.Panel == "inventory", "закрытие плавное");
        yield return Wait(0.5f);
        Check(ui.Panel == "" && Time.timeScale == 1f && P.ControlsEnabled, "после закрытия управление и игра вернулись, пауза не открылась");
        for (var i = 0; i < 6; i++)
        {
            ui.Open("inventory");
            yield return null;
            ui.InventoryTab(i % 5);
            yield return null;
            ui.Close();
        }
        Check(ui.Panel == "", "частое открытие и закрытие без сбоев");
    }

    IEnumerator Frame(string name, float wait)
    {
        yield return Wait(wait);
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, name + ".png"));
    }

    // Гибель: экран «Время истекло», перемотка по кнопке и возвращение в новый цикл.
    IEnumerator Expiry()
    {
        var ui = M.UI;
        S.Inventory.Add("fragment", 10); // чтобы было что терять; без события изменения, в сохранение попадёт только с гибелью
        var fragments = S.Inventory.Count("fragment");
        var lost = fragments * 30 / 100;
        P.TakeDamage(100000f);
        yield return null;
        Check(ui.Panel == "death" && ui.ExpiredPhase == ExpiredState.Entering && ui.ExpiredCycle == 1 && ui.ExpiredLost == lost && lost > 0,
            "гибель открывает «Время истекло» с настоящими итогами цикла");
        ui.ExpiredRestart();
        ui.ExpiredSkip();
        Check(ui.ExpiredPhase == ExpiredState.Entering, "до появления кнопки новый цикл не начать, первое вступление не пропускается");
        yield return Frame("08a_fading", 0.35f);
        yield return Frame("08b_clock", 0.85f);
        yield return Frame("08c_breaking", 0.5f);
        yield return Wait(1.6f);
        Check(ui.ExpiredPhase == ExpiredState.Waiting && Time.timeScale == 0f && !P.ControlsEnabled && S.Dead && Cursor.visible,
            "экран ждёт игрока: мир стоит, персонаж не слушает ввод");
        var saved = SaveSystem.Read();
        Check(saved != null && saved.cycles == 1, "итог цикла сразу записан: выход из игры потерю не отменит");
        yield return Shot("08_death");
        yield return Wait(4f);
        Check(ui.ExpiredPhase == ExpiredState.Waiting && S.Cycles == 1 && S.Inventory.Count("fragment") == fragments - lost, "без кнопки цикл не начинается, повторных списаний нет");
        ui.ExpiredRestart();
        ui.ExpiredRestart();
        Check(ui.ExpiredPhase == ExpiredState.Rewinding, "кнопка запускает перемотку");
        yield return Frame("08d_rewind", 0.5f);
        yield return Frame("08e_rewind", 0.5f);
        while (ui.Panel == "death") yield return null;
        yield return Ready();
        yield return Wait(0.8f);
        Check(S.Cycles == 1 && !S.Dead && S.Inventory.Count("fragment") == fragments - lost, "наследование после смерти");
        Check(ui.Panel == "" && P.ControlsEnabled && Time.timeScale == 1f && !AudioListener.pause, "новый цикл: игра, управление и звуки вернулись");
        yield return Shot("08f_return");

        // Второй цикл подряд: вступление уже можно пропустить.
        var again = S.Inventory.Count("fragment");
        P.TakeDamage(100000f);
        yield return Wait(1f);
        ui.ExpiredSkip();
        ui.ExpiredRestart();
        Check(ui.ExpiredPhase == ExpiredState.Waiting && ui.ExpiredCycle == 2 && ui.ExpiredLost == again * 30 / 100, "повтор пропускается сразу к итогам, пропуск не жмёт кнопку");
        yield return Wait(0.4f);
        ui.ExpiredRestart();
        while (ui.Panel == "death") yield return null;
        yield return Ready();
        Check(S.Cycles == 2 && !S.Dead && P.ControlsEnabled, "несколько циклов подряд проходят без сбоев");
        S.Inventory.Add("fragment", again * 30 / 100); // дальше по сценарию нужны фрагменты на улучшение
    }

    IEnumerator Start()
    {
        Directory.CreateDirectory(shots);
        deadline = Time.realtimeSinceStartup + 600f;
        while (M == null || M.PlayerObject == null || M.UI.Panel != "menu") yield return null;
        if (volumeProbe != null)
        {
            yield return VolumeProbe();
            yield break;
        }
        yield return MainMenu();
        if (M.LoadedLocation != "Office") yield break;
        yield return Ready();
        Check(M.LoadedLocation == "Office" && M.UI.Panel == "modal", "новая игра открывает пролог в кабинете");
        CloseDialogs();
        yield return Shot("01_office");
        yield return Survey("office", View(0, 2.5f, 0.4f, 0, 1.2f, 5), View(-3.8f, 2.8f, 6.8f, 1.6f, 1f, 1.5f), View(2.2f, 2.2f, 1, -3.5f, 1.5f, 7.5f), View(-2.5f, 2.2f, 2, 4.8f, 1.2f, 4.5f), View(0.4f, 1.8f, 1.4f, 0.2f, 0.85f, 3.1f));
        yield return CameraStaysInside();
        yield return Walk(-2.2f, 0.9f);
        yield return Walk(-2.8f, 0.9f);
        P.View.Yaw = -90;
        yield return Shot("01b_prompt");
        Check(M.UI.HudShown >= 1f && M.UI.HudPrompt.StartsWith("[E] "), "HUD виден, подсказка у предмета с настоящей клавишей: " + M.UI.HudPrompt);
        P.View.Yaw = 0;
        M.UI.Open("pause");
        yield return Shot("01c_pause");
        Check(M.UI.HudShown == 0f && Time.timeScale == 0f, "под паузой HUD скрыт");
        M.UI.Open("settings");
        yield return Shot("01d_settings");
        M.UI.Open("controls");
        yield return Wait(0.5f);
        yield return Shot("01e_controls");
        M.UI.Close();

        yield return Use("Дверь на улицу");
        Check(M.LoadedLocation == "Office", "дверь кабинета заперта до осмотра");
        yield return Use("Письмо");
        yield return Use("Карманные часы");
        yield return Use("Револьвер");
        yield return Use("Эхо: целый документ");
        Check(S.Quests.Completed.Contains("q_letter"), "квест «Письмо самому себе» выполнен");
        yield return Door("Дверь на улицу", "London");
        yield return Shot("02_london");
        Check(M.UI.HudShown >= 1f && M.UI.HudGoal == S.Quests.Objective(S.Flags), "после перехода HUD показывает настоящую цель: " + M.UI.HudGoal);
        yield return Survey("london", View(0, 3.2f, -3.5f, 0, 2.4f, 20), View(4.5f, 2.2f, 5, -5, 1f, 12), View(-3, 2f, 18, 4, 2.6f, 36), View(0, 4.5f, 22, 3, 7f, 44));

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
        yield return Evidence();
        yield return Notebook();
        yield return CaseBook();
        M.UI.Open("journal");
        yield return Shot("04c_journal");
        M.UI.Close();
        yield return Door("Дверь на улицу", "London");
        yield return Door("Мастерская часовщика", "Clockmaker");
        yield return Shot("05_clockmaker");
        yield return Survey("clockmaker", View(0, 2.9f, 0.8f, 0, 1.4f, 12), View(2, 2.6f, 45, -4, 1f, 50), View(1.5f, 2.6f, 53, -3, 1.4f, 61));

        yield return Fight("faceless_1");
        Check(S.Has("faceless_defeated") && P.HasAbility("unlock_stop"), "Безликий побеждён из револьвера, открыта остановка времени");
        yield return Wait(2f);
        Check(S.Inventory.Count("fragment") >= 2, "воспоминание Безликого долетело до игрока");
        Sustain();
        yield return Walk(0, 16);
        P.WalkTo = new Vector3(0, 0, 23);
        yield return Wait(1.2f);
        P.WalkTo = null;
        Check(!S.Has("mechanism_passed") && At.z < 19.5f, "без остановки времени механизм отбрасывает");
        yield return Walk(0, 17.8f);
        Check(P.TryStopTime(), "время остановлено");
        M.UI.Open("inventory");
        yield return Wait(4f); // дольше самой остановки
        M.UI.InventoryBack();
        yield return Wait(0.35f);
        Check(M.UI.Panel == "" && TimeController.Stopped, "открытый инвентарь не тратит остановку времени");
        yield return Wait(0.1f);
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, "06a_stop.png"));
        yield return null;
        P.WalkRun = true;
        yield return Walk(0, 26f);
        P.WalkRun = false;
        yield return Wait(0.2f);
        Check(S.Has("mechanism_passed"), "механизм пройден за 2 секунды остановки");
        yield return Shot("06_mechanism");
        yield return Wait(2f);
        Sustain();
        yield return Walk(0, 29);
        var armored = (Clockwork)Foe("clockwork_1");
        while (armored.CoreOpen) yield return null;
        Check(!armored.Hit(25f, armored.Centre, false, BulletKind.Normal), "броня не пробивается при закрытом ядре");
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

        Sustain();
        var start = At;
        yield return Wait(0.3f);
        yield return Walk(start.x, start.z + 3f);
        Check(P.TryRewind() && Vector3.Distance(At, start) < 1f && P.Energy < P.MaxEnergy, "перемотка возвращает назад в настоящей игре");
        yield return Wait(0.2f);
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, "07b_rewind.png"));
        yield return Wait(0.5f);
        yield return Expiry();
        Check(P.HasAbility("unlock_stop") && S.Inventory.Count("doc_commission") == 1, "способности и документы сохранены");

        yield return Use("Механизм часов", keepOpen: true);
        Check(S.Buy("stop_duration_1") && P.HasUpgrade("stop_duration_1") && P.StopDuration == 4f, "улучшение куплено и действует");
        yield return Shot("09_upgrades");
        M.UI.Close();
        yield return Use("Новое письмо");
        yield return Door("Дверь на улицу", "London");
        yield return Door("Заброшенная лечебница", "Asylum");
        yield return Shot("10_asylum");
        yield return Survey("asylum", View(0, 2.8f, 0.8f, 0, 1f, 14), View(-3, 2.5f, 20, 4.5f, 0.8f, 27), View(2, 2.4f, 33.5f, -3.5f, 1.2f, 40));

        P.WalkTo = new Vector3(0, 0, 20);
        yield return Wait(4.5f);
        P.WalkTo = null;
        Check(At.z < 18f && At.y > -1f, "через провал не пройти, падение возвращает к входу");
        yield return Use("Временной якорь");
        yield return Use("Восстановление прошлого");
        yield return Walk(0, 20);
        Check(At.y > -0.5f, "восстановленный мост держит игрока");
        yield return Shot("11_bridge");
        // Забытый идёт навстречу и может занять точку раньше игрока: тогда пора стрелять, а не упираться в него.
        yield return Walk(0, 21, () => Foe("forgotten_1") is Enemy near && Vector3.Distance(At, near.transform.position) < 2f);
        yield return Fight("forgotten_1");
        Check(P.HasAbility("unlock_slow"), "в лечебнице открыто замедление");
        Sustain();
        P.TrySlowTime();
        yield return Shot("11b_slow");
        yield return Use("Редкое воспоминание");
        yield return Walk(0, 36);
        yield return Use("Человек в петле", "Пожертвовать");
        Check(S.Has("witness_saved") && S.Inventory.Count("testimony_witness") == 1, "свидетель спасён жертвой");
        yield return Wait(0.5f);
        yield return Fight("time_eater_1");
        yield return Door("Архив разрушенных линий", "Archive");
        yield return Shot("12_archive");
        yield return Survey("archive", View(0, 2.9f, 0.8f, 0, 1.2f, 14), View(3, 2.6f, 17.5f, -3, 1f, 8));
        yield return Use("Медицинская карта");
        yield return Use("Фотография");
        yield return Use("Смех Эмили", "Восстановить");
        yield return Use("Журнал опытов");
        yield return Use("Доска расследования", keepOpen: true);
        yield return Wait(2.5f);
        yield return Shot("12b_board_archive");
        M.UI.BoardTie("doc_commission", "doc_medical");
        M.UI.BoardTie("doc_medical", "photo_emily");
        M.UI.BoardTie("pocket_watch", "photo_emily");
        M.UI.BoardSelect("photo_emily");
        M.UI.BoardAskConclusion();
        Check(M.UI.BoardSubmit(), "связь Артура с механизмом доказана");
        yield return Shot("12c_board_machine");
        M.UI.Close();
        yield return Wait(0.3f);

        M.ToMenu();
        yield return Wait(0.3f);
        Check(M.Continue(), "продолжение из сохранения");
        yield return Ready();
        Check(S.Board.Links.Contains(BoardNotes.Key("pocket_watch", "photo_emily")) && S.Board.Seen.Contains("photo_emily"), "нити доски пережили загрузку");
        Check(M.LoadedLocation == "Archive" && S.Has("witness_saved") && P.HasUpgrade("stop_duration_1") && P.HasAbility("unlock_restore"),
            "сохранение восстанавливает место, решения, улучшения и способности");

        yield return Door("Подземный собор", "Cathedral");
        yield return Shot("13_cathedral");
        yield return Survey("cathedral", View(0, 4.5f, 1.2f, 0, 3.5f, 31), View(-9, 3.5f, 20, 4, 2f, 31));
        Check(Find("Часовой механизм") == null && S.AvailableEndings().Count == 0, "до победы над боссом выбора нет");
        yield return Walk(0, 8);
        yield return Shot("13b_boss");
        yield return Fight("doppelganger");
        Check(S.Has("boss_defeated"), "Первый Артур побеждён через якоря");
        yield return Walk(0, 25);
        M.UI.Open("quests");
        yield return Wait(0.4f);
        yield return Shot("13c_quests_many");
        M.UI.QuestPick("q_workshop");
        yield return Shot("13d_quests_workshop");
        Check(M.UI.QuestSelected == "q_workshop", "в длинном списке выполненных выбирается любое дело");
        M.UI.QuestsBack();
        yield return Wait(0.5f);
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
        M.UI.Open("quests");
        yield return Shot("16_quests_loop");
        Check(M.UI.QuestSelected == QuestLog.Pick(S.Quests, ""), "после нового круга журнал показывает дела этого круга");
        M.UI.Close();

        yield return Arenas();

        Debug.Log($"AUTOTEST DONE: {checks} проверок пройдено");
        deadline = 0;
        SaveSystem.Erase();
        Application.Quit(0);
    }
}
#endif

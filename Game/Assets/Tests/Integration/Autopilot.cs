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
public partial class Autopilot : MonoBehaviour
{
    public string shots;
    string volumeProbe; // "write" или "read": проверка сохранения громкости между запусками
    int checks;
    bool cutProbe; // "-cutscenes": только кат-сцены, каждый кадр снимком
    bool newCuts; // "-newcuts": пролог, приходы Элеоноры, поднос и концовки
    string only = ""; // "-only a,b": из них только названные сцены
    bool viewProbe; // "-views": снимки локаций и Часового после новых моделей
    bool lightProbe; // "-lights": свет и тени: частота кадров и обзорные снимки каждой локации
    bool paperProbe; // "-papers": стол, бумаги, журнал, прохожие и движение Первого Артура
    bool windowProbe; // "-windows": окна и разговоры по макетам, стекло у двери, надпись над эхо, выстрел
    bool animProbe;   // "-anim": серии снимков движения: герой, люди, враги, босс
    bool baseProbe;   // "-base": постоянные ракурсы локаций, время кадра и записи движения (до/после)
    bool fpsProbe;    // "-fps": частота кадров по точкам, маршрутам и в бою; разбор расходов
    bool prologueProbe; // "-prologue": пролог настоящими действиями, счёт обязательных окон и кадры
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
        pilot.newCuts = args.Contains("-newcuts");
        var chosen = Array.IndexOf(args, "-only");
        if (chosen >= 0 && chosen + 1 < args.Length) pilot.only = args[chosen + 1];
        pilot.cutProbe = pilot.newCuts || args.Contains("-cutscenes");
        pilot.paperProbe = args.Contains("-papers");
        pilot.windowProbe = args.Contains("-windows");
        pilot.viewProbe = args.Contains("-views");
        pilot.animProbe = args.Contains("-anim");
        pilot.baseProbe = args.Contains("-base");
        pilot.fpsProbe = args.Contains("-fps");
        pilot.prologueProbe = args.Contains("-prologue");
        pilot.lightProbe = args.Contains("-lights");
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
        if (!cutProbe && !prologueProbe && M != null && M.UI != null && M.UI.CutsceneId != "") M.UI.SkipCutscene(); // прохождение кат-сцены не смотрит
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
        for (var i = 0; i < 20; i++)
            if (M.UI.Panel == "modal") M.UI.Choose(0);
            else if (M.UI.Panel == "doc") M.UI.CloseDocument();
            else if (M.UI.Panel == "desk") M.UI.Close();
            else break;
    }

    // met — повод остановиться раньше точки: идти дальше уже незачем.
    IEnumerator Walk(float x, float z, Func<bool> met = null)
    {
        var until = Time.realtimeSinceStartup + 15f;
        var was = At;
        var checkAt = Time.realtimeSinceStartup + 1.5f;
        var turn = 1f;
        while (new Vector2(At.x - x, At.z - z).magnitude > 0.35f && (met == null || !met()))
        {
            // Первый Артур ходит за героем и может встать на пути: упёршись в бою с ним, бот обходит сбоку.
            if (Doppelganger.Active && Time.realtimeSinceStartup > checkAt)
            {
                if (Vector3.Distance(At, was) < 0.3f)
                {
                    var side = Vector3.Cross(Vector3.up, new Vector3(x - At.x, 0, z - At.z).normalized) * (turn = -turn);
                    for (var t = Time.realtimeSinceStartup + 0.8f; Time.realtimeSinceStartup < t;)
                    {
                        if (keepAlive) Sustain();
                        P.WalkTo = At + side * 2f;
                        yield return null;
                    }
                }
                was = At;
                checkAt = Time.realtimeSinceStartup + 1.5f;
            }
            if (keepAlive) Sustain();
            if (Time.realtimeSinceStartup > until)
            {
                // Кто стоит у цели: статика обычно ни при чём, а подошедший враг в логе не виден.
                var near = Physics.OverlapSphere(new Vector3(x, At.y + 1f, z), 0.9f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(o => !o.transform.IsChildOf(P.transform)).Select(o => $"{o.transform.root.name}/{o.name} {o.bounds.center}").Take(5);
                var around = Physics.OverlapSphere(At + Vector3.up, 1.2f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(o => !o.transform.IsChildOf(P.transform)).Select(o => $"{o.transform.root.name}/{o.name} {o.bounds.center}").Take(6);
                Fail($"не дойти до ({x}, {z}), панель «{M.UI.Panel}», управление {P.ControlsEnabled}, время {Time.timeScale}, жив {!P.IsDead}, окно в фокусе {Application.isFocused}; у цели: {string.Join("; ", near)}; рядом с ботом: {string.Join("; ", around)}");
                yield break;
            }
            P.WalkTo = new Vector3(x, 0, z);
            yield return null;
        }
        P.WalkTo = null;
    }

    // Ближайший: одноимённых объектов (якорей) в локации несколько, а порядок в списке не гарантирован.
    static Interactable Find(string title) => Interactable.All.Where(i => i.title == title).OrderBy(i => Vector3.Distance(At, i.Point)).FirstOrDefault();

    // Дойти по центральному проходу, подойти к объекту, убедиться что он в фокусе, взаимодействовать.
    IEnumerator Use(string title, string choice = null, bool keepOpen = false, bool direct = false)
    {
        var it = Find(title);
        if (it == null) { Fail("нет активного объекта: " + title); yield break; }
        yield return UseIt(it, choice, keepOpen, direct);
    }

    // direct: не выходить на центральный проход (камера, площадка) — подойти прямо с текущего места.
    IEnumerator UseIt(Interactable it, string choice = null, bool keepOpen = false, bool direct = false)
    {
        var title = it.title;
        var goal = it.Point;
        var office = M.LoadedLocation == "Office";
        var lane = office ? -2.2f : 0f; // посреди кабинета стоит стол
        var lineZ = Mathf.Abs(goal.x - lane) < 0.5f ? goal.z + (At.z < goal.z ? -1.7f : 1.7f) : goal.z;
        var desk = office && goal.y < 1.2f && goal.z > 2.7f && goal.z < 3.5f && goal.x > -1f && goal.x < 1.8f; // вещи на столе берут спереди
        var door = office && goal.x > 4f; // к двери обходят стол и кресло сзади
        if (desk) lineZ = 1.9f;
        if (door) lineZ = 5.5f;
        if (office && goal.z > 7f) lineZ = goal.z - 1.4f;
        if (!direct)
        {
            // Стол и кресло не перейти напрямик: обход сзади, дальше от кресла, чтобы бот не упирался в него лоб в лоб.
            if (office && At.x > 1.8f && goal.x < 1.8f && At.z > 1.4f && At.z < 5.4f) yield return Walk(Mathf.Min(At.x, 3.5f), 6f); // правее стоит вешалка
            yield return Walk(lane, At.z);
            yield return Walk(lane, lineZ);
            if (desk) yield return Walk(goal.x, lineZ);
            if (door) yield return Walk(3.9f, lineZ);
        }
        var until = Time.realtimeSinceStartup + 10f;
        while (M.FindFocus() != it)
        {
            if (Time.realtimeSinceStartup > until) { Fail("объект не берётся в фокус: " + title); yield break; }
            P.WalkTo = it.Point; // люди на улице ходят: цель берём заново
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
        CloseDialogs(); // после показаний следом открывается досье свидетеля
        yield return null;
    }

    // Подойти к столу, выбрать вещь в окне стола и закрыть всё.
    IEnumerator FromDesk(string title)
    {
        yield return Use("Стол", keepOpen: true);
        if (!M.UI.DeskTake(title)) Fail("нет на столе: " + title);
        yield return null;
        CloseDialogs();
        yield return Ready();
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

    // Пройти по точкам (x, z) по очереди.
    IEnumerator Route(params float[] xz)
    {
        for (var i = 0; i + 1 < xz.Length; i += 2) yield return Walk(xz[i], xz[i + 1]);
    }

    // Выбрать варианты разговора по очереди (по части текста), остальные окна закрыть.
    IEnumerator Say(params string[] picks)
    {
        foreach (var pick in picks)
        {
            var index = M.UI.Choices.FindIndex(c => c.label.Contains(pick));
            if (M.UI.Panel != "modal" || index < 0) { Fail($"нет варианта «{pick}»: {string.Join(" | ", M.UI.Choices.Select(c => c.label))}"); yield break; }
            M.UI.Choose(index);
            yield return Wait(0.15f);
        }
        CloseDialogs();
        yield return Wait(0.15f);
        CloseDialogs();
    }

    // Механизм с собственным временем: дождаться нужного положения, остановить время и взаимодействовать.
    IEnumerator Freeze(string mechanism, int pose, Interactable it, string flag)
    {
        var m = LoopMechanism.Find(mechanism);
        if (!Check(m != null && it != null, "механизм на месте: " + mechanism)) yield break;
        var until = Time.realtimeSinceStartup + 40f;
        while (!S.Has(flag))
        {
            if (Time.realtimeSinceStartup > until) { Fail($"не удалось закрепить {mechanism}: положение {m.Pose:0.00}"); yield break; }
            Sustain();
            CloseDialogs();
            if (!TimeController.Stopped && m.Near(pose) && P.TryStopTime())
            {
                yield return null;
                it.Interact(M.PlayerObject);
                yield return Wait(0.2f);
                CloseDialogs();
            }
            yield return null;
        }
    }

    static Interactable Of(Interactable.Kind kind) => Interactable.All.FirstOrDefault(i => i.kind == kind);

    // Первый Артур: три якоря, каждый своей способностью.
    static bool keepAlive; // в бою с боссом идём под огнём: проверяем механику якорей, а не уклонение

    IEnumerator BossFight()
    {
        keepAlive = true;
        var until = Time.realtimeSinceStartup + 180f;
        Doppelganger boss = null;
        while (boss == null && Time.realtimeSinceStartup < until) { boss = Doppelganger.Active; yield return null; }
        while (boss.Anchors.Count < 3) yield return null;
        var restoredPlatform = false;
        while (!S.Has("boss_defeated"))
        {
            if (Time.realtimeSinceStartup > until) { Fail($"Первый Артур не остановлен: разбито якорей {boss.Destroyed}"); yield break; }
            CloseDialogs();
            Sustain();
            var anchor = boss.Anchors.FirstOrDefault(a => a && !a.IsDead);
            if (anchor == null) { yield return null; continue; }
            var aim = anchor.transform.position + Vector3.up * 1.4f;
            if (anchor.Index == 1)
            {
                if (Vector2.Distance(new Vector2(At.x, At.z), new Vector2(-3.5f, 11f)) > 0.6f) yield return Walk(-3.5f, 11f);
                if (anchor.ShieldOpen && !TimeController.Stopped) P.TryStopTime();
                if (anchor.ShieldOpen) P.Fire(aim);
            }
            else if (anchor.Index == 2)
            {
                if (!restoredPlatform)
                {
                    yield return Wait(0.5f);
                    if (!Check(S.Has("boss_platform_broken"), "Первый Артур рушит пандус к якорю II")) yield break;
                    if (!Check(!anchor.Hit(500f, aim, false, BulletKind.Normal), "якорь на площадке пуля не берёт")) yield break;
                    yield return Route(4, At.z, 4, 4.4f);
                    yield return Use("Пандус площадки", direct: true);
                    if (!Check(!S.Has("boss_platform_broken") && S.Has("boss_platform_restored"), "пандус перемотан назад")) yield break;
                    restoredPlatform = true;
                    Sustain();
                    yield return Route(At.x, 3.2f, 8.8f, 3.2f, 8.8f, 10.2f);
                    if (!Check(At.y > 1.2f, "по пандусу можно подняться на площадку")) yield break;
                    yield return Use("Якорь II", direct: true);
                }
                yield return null;
            }
            else
            {
                if (Vector2.Distance(new Vector2(At.x, At.z), new Vector2(3.2f, 21f)) > 0.6f) yield return Route(At.x, 15.5f, 3.2f, 15.5f, 3.2f, 21f); // мимо колонн, статуи и упавшей колонны
                if (anchor.ShieldOpen) P.Fire(aim);
            }
            yield return Wait(0.1f);
        }
        keepAlive = false;
    }

    static Enemy Foe(string id) => FindObjectsByType<Enemy>(FindObjectsSortMode.None).FirstOrDefault(e => e.Id == id && !e.IsDead);

    // Держит персонажа живым и снаряжённым: проверяем механику, а не меткость.
    static void Sustain()
    {
        P.RestoreHealth(100);
        P.RestoreTime(100);
        P.Gun.Take(100); // патроны в игре конечны, а проверяем мы механику
    }

    // Что заслоняет врага от пули; null — путь чист.
    static string Cover(Enemy enemy)
    {
        var chest = At + Vector3.up * 1.4f;
        var way = enemy.Centre - chest;
        return Ballistics.First(chest, way.normalized, way.magnitude + 1f, P.transform, out var hit) && hit.collider.GetComponentInParent<Enemy>() != enemy
            ? $"{hit.collider.transform.root.name}/{hit.collider.name} в {hit.point}" : null;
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
            if (Time.realtimeSinceStartup > until)
            {
                // Что стоит на пути пули: без этого промахи не разобрать по логу.
                Fail($"враг не побеждён: {id}, здоровье {enemy.Health:0}, выстрелов {shots}; враг {enemy.transform.position}, {enemy.Current}, на линии: {Cover(enemy) ?? "ничего"}");
                yield break;
            }
            CloseDialogs();
            Sustain();
            Vector3? aim = enemy.Centre;
            // За преградой не стреляем и время не держим: замерший за плитой враг сам оттуда не выйдет.
            if (Cover(enemy) != null) aim = null;
            else if (enemy is Clockwork guard)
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
        Check(ui.BoardSelected == "pocket_watch" && ui.BoardCards.Contains("testimony_hale") && ui.BoardCards.All(id => S.Inventory.Count(id) > 0),
            "на доске только найденные улики, в центре карманные часы");
        yield return Shot("04_board");
        ui.BoardPin("testimony_hale");
        Check(ui.BoardLinking == "testimony_hale", "щелчок по кнопке начинает нить");
        ui.BoardBack();
        Check(ui.BoardLinking == "" && ui.Panel == "board", "Esc сначала отменяет нить");
        ui.BoardPin("testimony_hale");
        ui.BoardPin("testimony_eleanor");
        ui.BoardPin("testimony_eleanor");
        ui.BoardPin("doc_chronology");
        Check(S.Board.Links.Count == 2 && !ui.BoardTie("doc_chronology", "testimony_eleanor"), "две нити натянуты, повторная отклонена");
        Check(ui.BoardTie("pocket_watch", "doc_future_newspaper") && ui.BoardCut("doc_future_newspaper", "pocket_watch") && S.Board.Links.Count == 2, "лишняя нить снимается");
        ui.BoardSelect("doc_chronology");
        yield return Shot("04_board_threads");
        ui.BoardPin("doc_chronology");
        yield return Shot("04_board_linking");
        ui.BoardBack();
        ui.BoardInspect("doc_future_newspaper");
        yield return Shot("04_board_newspaper");
        ui.BoardBack();
        ui.BoardInspect("testimony_eleanor");
        yield return Shot("04_board_details");
        ui.BoardBack();
        Check(ui.Panel == "board" && ui.BoardView == "", "«Закрыть» возвращает к доске");
        ui.BoardMove("doc_chronology", new Vector2(9000, 9000));
        var moved = ui.BoardCardRect("doc_chronology");
        Check(moved.xMax <= BoardLayout.Inside.xMax + 0.5f && moved.yMax <= BoardLayout.Inside.yMax + 0.5f && S.Board.Places.ContainsKey("doc_chronology"), "карточка переставляется и не выходит за рамку");
        S.Board.Places.Clear();
        ui.BoardSelect("testimony_hale");
        ui.BoardAskConclusion();
        Check(ui.BoardView == "choose" && ui.BoardChecked.Count == 3, "в окне вывода отмечены связанные улики");
        ui.BoardCheck("doc_chronology");
        Check(!ui.BoardSubmit() && ui.BoardView == "result" && !S.Has("alibi_reconstructed"), "неполный вывод отклонён");
        yield return Shot("04_board_wrong");
        ui.BoardBack();
        ui.BoardAskConclusion();
        yield return Shot("04_board_choose");
        Check(ui.BoardSubmit() && S.Has("alibi_reconstructed"), "алиби доказано уликами на доске");
        yield return Shot("04_board_result");
        ui.BoardBack();
        yield return Shot("04_board_solved");
        Check(!ui.BoardCut("testimony_hale", "testimony_eleanor"), "подтверждённая нить остаётся");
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
        Check(ui.InventoryCategory == 3 && ItemDb.Items.TryGetValue(ui.InventorySelected, out var opened) && opened.type == "evidence", "первой открыта вкладка улик с настоящим предметом");
        ui.InventoryPick("echo_lamp");
        Check(ui.InventorySelected == "echo_lamp", "щелчок по предмету выбирает его");
        yield return Shot("04b_inventory");
        ui.InventoryPick("keys_bundle");
        Check(ui.InventorySelected == "echo_lamp", "предмет чужой категории не выбирается");
        ui.InventoryTab(4);
        ui.InventoryPick("pocket_watch");
        Check(ui.InventorySelected == "pocket_watch", "магические предметы: часы и револьвер");
        yield return Shot("04b_magic");
        ui.InventoryAct();
        Check(ui.InventorySheet == "", "у обычного предмета нет действий");
        ui.InventoryTab(2);
        Check(ui.InventorySelected == "keys_bundle", "ключи двойника лежит во вкладке ключей");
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
        S.Inventory.Add("doc_clockmaker_journal");
        ui.InventoryPick("doc_clockmaker_journal");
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
        S.Inventory.Remove("doc_clockmaker_journal");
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
        Check(saved != null && saved.cycles == 0, "итог гибели сразу записан: выход из игры потерю не отменит");
        yield return Shot("08_death");
        yield return Wait(4f);
        Check(ui.ExpiredPhase == ExpiredState.Waiting && S.Cycles == 0 && S.Inventory.Count("fragment") == fragments - lost, "без кнопки цикл не начинается, повторных списаний нет");
        ui.ExpiredRestart();
        ui.ExpiredRestart();
        Check(ui.ExpiredPhase == ExpiredState.Rewinding, "кнопка запускает перемотку");
        yield return Frame("08d_rewind", 0.5f);
        yield return Frame("08e_rewind", 0.5f);
        while (ui.Panel == "death") yield return null;
        yield return Ready();
        yield return Wait(0.8f);
        Check(S.Cycles == 0 && !S.Dead && S.Inventory.Count("fragment") == fragments - lost, "наследование после смерти");
        Check(ui.Panel == "" && P.ControlsEnabled && Time.timeScale == 1f && !AudioListener.pause, "новый цикл: игра, управление и звуки вернулись");
        yield return Shot("08f_return");

        // Второй цикл подряд: вступление уже можно пропустить.
        var again = S.Inventory.Count("fragment");
        P.TakeDamage(100000f);
        yield return Wait(1f);
        ui.ExpiredSkip();
        ui.ExpiredRestart();
        Check(ui.ExpiredPhase == ExpiredState.Waiting && ui.ExpiredCycle == 1 && ui.ExpiredLost == again * 30 / 100, "повтор пропускается сразу к итогам, пропуск не жмёт кнопку");
        yield return Wait(0.4f);
        ui.ExpiredRestart();
        while (ui.Panel == "death") yield return null;
        yield return Ready();
        Check(S.Cycles == 0 && !S.Dead && P.ControlsEnabled, "несколько гибелей подряд проходят без сбоев");
        S.Inventory.Add("fragment", again * 30 / 100); // дальше по сценарию нужны фрагменты на улучшение
    }

    IEnumerator LightProbe()
    {
        yield return Wait(1f);
        M.NewGame();
        yield return Wait(1f);
        M.UI.SkipCutscene();
        yield return Wait(0.5f);
        IEnumerator Place(string place, params (Vector3 from, Vector3 to)[] views)
        {
            foreach (var (seen, _) in GameUI.Cutscenes) S.SetFlag("cut_" + seen); // кат-сцены не мешают замеру
            M.UI.DebugGo(place);
            yield return Ready();
            yield return Wait(0.5f);
            M.UI.SkipCutscene();
            CloseDialogs();
            foreach (var foe in FindObjectsByType<Enemy>(FindObjectsSortMode.None)) foe.enabled = false;
            yield return Wait(1.5f);
            yield return Measure("lights_" + place);
            for (var i = 0; i < views.Length; i++)
            {
                P.View.enabled = false;
                P.View.transform.SetPositionAndRotation(views[i].from, Quaternion.LookRotation(views[i].to - views[i].from));
                yield return Wait(1.2f);
                ScreenCapture.CaptureScreenshot(Path.Combine(shots, $"light_{place}_{i}.png"));
                yield return Wait(0.4f);
                P.View.enabled = true;
            }
        }
        yield return Place("prologue", View(0, 2.5f, 0.4f, 0, 1.2f, 5), View(-3.8f, 2.8f, 6.8f, 1.6f, 1f, 1.5f), View(2.2f, 2.2f, 1, -3.5f, 1.5f, 7.5f));
        yield return Place("street", View(0, 3.2f, -3.5f, 0, 2.4f, 20), View(4.5f, 2.2f, 5, -5, 1f, 12), View(-3, 2f, 18, 4, 2.6f, 36));
        yield return Place("workshop", View(0, 2.9f, 0.8f, 0, 1.4f, 12), View(2, 2.6f, 45, -4, 1f, 50), View(1.5f, 2.6f, 53, -3, 1.4f, 61));
        yield return Place("asylum", View(0, 2.8f, 0.8f, 0, 1f, 14), View(-3, 2.5f, 20, 4.5f, 0.8f, 27), View(2, 2.4f, 33.5f, -3.5f, 1.2f, 40));
        yield return Place("archive", View(0, 2.9f, 0.8f, 0, 1.2f, 14), View(3, 2.6f, 17.5f, -3, 1f, 8));
        yield return Place("cathedral", View(0, 4.5f, 1.2f, 0, 3.5f, 31), View(-9, 3.5f, 20, 4, 2f, 31));
        Debug.Log($"AUTOTEST DONE: {checks} проверок пройдено");
        deadline = 0;
        SaveSystem.Erase();
        Application.Quit(0);
    }

    // Показывает все кат-сцены в своих локациях и снимает каждый кадр под конец его движения.
    IEnumerator ViewProbe()
    {
        IEnumerator Go(string place)
        {
            M.UI.DebugGo(place);
            yield return Ready();
            yield return Wait(0.5f);
            M.UI.SkipCutscene();
            yield return Wait(0.3f);
            CloseDialogs();
            yield return Wait(0.3f);
        }
        IEnumerator Snap(string name, Vector3 from, Vector3 look)
        {
            if (keepAlive) Sustain(); // пока снимаем, враги бьют: смерть запустила бы вторую загрузку поверх нашей
            P.View.enabled = false;
            P.View.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from));
            yield return Wait(0.8f);
            ScreenCapture.CaptureScreenshot(Path.Combine(shots, name + ".png"));
            yield return Wait(0.4f);
            P.View.enabled = true;
        }
        yield return Wait(1f);
        M.NewGame();
        yield return Wait(1f);
        CloseDialogs();
        IEnumerator Doors(string place)
        {
            foreach (var door in Interactable.All.Where(i => i.GetComponent<DoorSwing>()).ToArray())
            {
                var t = door.transform.Find("Frame");
                yield return Snap($"door_{place}_{door.title}", t.position + t.forward * 4.4f + Vector3.up * 2.3f, t.position + Vector3.up * 2.9f);
            }
        }
        // Модель действительно движется клипом художника, а не стоит в позе.
        IEnumerator Moves(string id)
        {
            var foe = Foe(id);
            if (!Check(foe != null, "враг на месте: " + id)) yield break;
            var parts = foe.GetComponentsInChildren<Transform>().Where(t => !t.name.Contains("Gear")).ToArray();
            var was = parts.Select(t => t.localRotation).ToArray();
            var moved = 0;
            // Часовой идёт только на шум: даём ему время заметить героя.
            for (var until = Time.realtimeSinceStartup + 8f; moved < 2 && Time.realtimeSinceStartup < until;)
            {
                if (keepAlive) Sustain();
                yield return Wait(0.35f);
                moved = parts.Where((t, i) => Quaternion.Angle(t.localRotation, was[i]) > 0.5f).Count();
            }
            Check(moved >= 2, $"{id}: анимация в сборке двигает части модели ({moved})");
            var at = foe.transform.position;
            yield return Snap(id + "_a", at + foe.transform.forward * 3.4f + foe.transform.right * 1.2f + Vector3.up * 1.7f, at + Vector3.up * 1.1f);
            yield return Wait(0.35f);
            yield return Snap(id + "_b", foe.transform.position + foe.transform.forward * 3.4f + foe.transform.right * 1.2f + Vector3.up * 1.7f, foe.transform.position + Vector3.up * 1.1f);
        }
        // Ящики с патронами не утоплены в стены и мебель, и каждый виден на снимке.
        IEnumerator Boxes(string place)
        {
            foreach (var box in FindObjectsByType<AmmoBox>(FindObjectsSortMode.None))
            {
                var at = box.transform.position;
                var inside = Physics.OverlapBox(at + Vector3.up * 0.75f, new Vector3(0.3f, 0.45f, 0.3f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                    .Where(c => !c.transform.IsChildOf(box.transform) && !c.transform.IsChildOf(M.PlayerObject.transform)).Select(c => c.name).ToArray();
                Check(inside.Length == 0, $"ящик «{box.name}» стоит свободно {string.Join(", ", inside)}");
                yield return Snap($"box_{place}_{box.rewardId.Substring(5)}", at + new Vector3(-Mathf.Sign(at.x) * 2f, 1.6f, -1.4f), at + Vector3.up * 0.2f);
            }
        }
        yield return Go("prologue");
        Check(!P.Armed, "в начале пролога руки Артура пусты");
        yield return Snap("office_empty_hand", At + new Vector3(1.4f, 1.6f, 2.2f), At + Vector3.up * 1.1f);
        yield return Snap("office_chair", new Vector3(-1.4f, 2.5f, 0.2f), new Vector3(0.8f, 0.7f, 3f));
        yield return Snap("office_chair_top", new Vector3(0.4f, 4.4f, 1.2f), new Vector3(0.4f, 0.4f, 3.3f));
        yield return Snap("office_window", new Vector3(0.5f, 2.2f, 4.5f), new Vector3(3.9f, 2.4f, 9.6f));
        yield return Doors("office");
        var exitDoor = Interactable.All.First(i => i.title == "Дверь на улицу").GetComponent<DoorSwing>();
        exitDoor.Pose(0.6f);
        var frame = exitDoor.transform.Find("Frame");
        yield return Snap("door_opening", frame.position + frame.forward * 3.6f + Vector3.up * 2.2f, frame.position + Vector3.up * 2f);
        exitDoor.Pose(0f);
        P.View.Yaw = 90;
        yield return Wait(0.8f);
        Check(Quaternion.Angle(M.PlayerObject.transform.rotation, Quaternion.Euler(0, 90, 0)) < 6f, "герой повернулся туда, куда смотрит прицел");
        P.View.Yaw = 0;

        yield return Go("street");
        yield return Wait(1f);
        yield return Snap("north_gate", new Vector3(-0.8f, 2.6f, 21.5f), new Vector3(0.8f, 2.4f, 27f));
        yield return Doors("street");
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, "london_spawn.png"));
        yield return Wait(0.4f);
        yield return Snap("london_back", new Vector3(0, 2.6f, 1f), new Vector3(0, 1.2f, -20f));
        yield return Snap("london_end", new Vector3(0, 4f, 22f), new Vector3(0, 2.5f, 45f));
        yield return Snap("london_puddles", new Vector3(1.5f, 2.2f, 4f), new Vector3(-0.5f, 0f, 9f));
        yield return Walk(0, 24f);
        Check(At.z > 23f, "по улице можно идти от входа к воротам");
        yield return Walk(0, -3.5f);
        Check(At.z < -2.5f && At.z > -5.3f && At.y > -0.5f, "у начала улицы стоит граница, пол на месте");

        yield return Go("workshop");
        var guard = Foe("clockwork_1") as Clockwork;
        Check(guard != null, "Часовой стоит в мастерской");
        if (guard != null)
        {
            var at = guard.transform.position;
            P.SpawnAt(new Vector3(0, 0.05f, 2f), Quaternion.identity, false);
            for (var t = Time.realtimeSinceStartup + 8f; guard.CoreOpen && Time.realtimeSinceStartup < t;) yield return null;
            yield return Snap("clockwork_closed", at + guard.transform.forward * 3.4f + Vector3.up * 1.7f, at + Vector3.up * 1.2f);
            for (var t = Time.realtimeSinceStartup + 8f; !guard.CoreOpen && Time.realtimeSinceStartup < t;) yield return null;
            yield return Snap("clockwork_open", at + guard.transform.forward * 3.4f + Vector3.up * 1.7f, at + Vector3.up * 1.2f);
            yield return Snap("clockwork_back", at - guard.transform.forward * 3.2f + guard.transform.right + Vector3.up * 2f, at + Vector3.up * 1.2f);
            P.SpawnAt(at - Vector3.forward * 6f, Quaternion.identity, false);
            P.WalkTo = at + new Vector3(0.5f, 0, -1.5f);
            yield return Wait(0.8f);
            yield return Moves("clockwork_1");
            P.WalkTo = null;
        }
        yield return Snap("workshop", new Vector3(0, 3f, 2f), new Vector3(0, 0.8f, 14f));
        yield return Go("workshop");
        keepAlive = true;
        P.SpawnAt(new Vector3(0, 0.05f, 4f), Quaternion.identity, false);
        yield return Moves("faceless_1");
        var lift = FindObjectsByType<GateLift>(FindObjectsSortMode.None).First(g => g.openWhen == "faceless_defeated");
        S.SetFlag("faceless_defeated");
        yield return Wait(0.2f);
        CloseDialogs();
        yield return Snap("gate_lifting", new Vector3(1.5f, 2.6f, 9.5f), new Vector3(0, 2.2f, 14f));
        yield return Wait(1.5f);
        Check(!lift.blocker.enabled && lift.bars.localPosition.y > 3f, "решётка поднялась и пропускает");
        yield return Snap("gate_lifted", new Vector3(1.5f, 2.6f, 9.5f), new Vector3(0, 2.2f, 14f));
        yield return Doors("workshop");
        yield return Boxes("workshop");
        var near = FindObjectsByType<AmmoBox>(FindObjectsSortMode.None).First(b => b.rewardId == "ammo:clockmaker_1");
        P.ResetRun(); // Sustain набил карманы: начинаем с обычного запаса
        var had = P.Gun.Reserve;
        P.SpawnAt(near.transform.position + new Vector3(-0.6f, 0.05f, 0), Quaternion.identity, false);
        yield return Wait(0.5f);
        Check(!near.gameObject.activeSelf && P.Gun.Reserve == had + GameplayConfig.Current.boxRounds && S.Claimed.Contains(near.rewardId), "патроны подбираются на ходу и один раз");
        P.View.enabled = false;
        var stand = At;
        P.View.transform.SetPositionAndRotation(stand + new Vector3(0.4f, 1.7f, 2.9f), Quaternion.LookRotation(new Vector3(-0.4f, -0.5f, -2.5f)));
        yield return Wait(1f);
        Check(P.Strike(), "Артур замахивается тростью");
        for (var t = 0f; t < GameplayConfig.Current.caneTime * 0.55f; t += Time.deltaTime) yield return null;
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, "cane.png"));
        yield return Wait(0.5f);
        P.View.enabled = true;
        keepAlive = false;
        yield return Go("asylum");
        yield return Snap("ward_bed", new Vector3(-3f, 2.5f, 36f), new Vector3(-5.2f, 0.7f, 38f));
        yield return Snap("ward_bed_side", new Vector3(-3.2f, 2.2f, 38f), new Vector3(-5.4f, 0.7f, 37.8f));
        yield return Snap("ward_south", new Vector3(0, 3.2f, 12.5f), new Vector3(0, 0.8f, 24f));
        yield return Snap("ward_north", new Vector3(0, 3.2f, 24f), new Vector3(-1f, 0.8f, 37f));
        yield return Doors("asylum");
        yield return Boxes("asylum");
        yield return Snap("asylum", new Vector3(0, 3f, 2f), new Vector3(0, 0.8f, 16f));
        var ghost = Foe("forgotten_1") as Forgotten;
        Check(ghost != null, "Забытый стоит в палате");
        if (ghost != null)
        {
            for (var t = Time.realtimeSinceStartup + 8f; !ghost.Visible && Time.realtimeSinceStartup < t;) yield return null;
            yield return null;
            yield return Moves("forgotten_1");
            for (var t = Time.realtimeSinceStartup + 8f; !ghost.Visible && Time.realtimeSinceStartup < t;) yield return null;
            ghost.enabled = false; // замирает видимым, пока снимаем
            var at = ghost.transform.position;
            yield return Snap("forgotten_front", at + ghost.transform.forward * 3.2f + Vector3.up * 1.7f, at + Vector3.up * 1.3f);
            yield return Snap("forgotten_head", at + ghost.transform.forward * 1.5f + ghost.transform.right * 0.5f + Vector3.up * 2.2f, at + Vector3.up * 1.9f);
        }
        yield return Go("boss");
        yield return Snap("cathedral", new Vector3(0, 4f, 2f), new Vector3(0, 2f, 22f));
        var first = Doppelganger.Active;
        if (first)
        {
            first.enabled = false; // стоит смирно, пока снимаем
            yield return Snap("first_artur", first.transform.position + first.transform.forward * 2.4f - first.transform.right * 0.5f + Vector3.up * 1.7f, first.transform.position + Vector3.up * 1.2f);
            first.enabled = true;
        }
        yield return Boxes("cathedral");
        yield return Go("archive");
        yield return Doors("archive");
        Debug.Log($"AUTOTEST DONE: {checks} проверок пройдено");
        deadline = 0;
        SaveSystem.Erase();
        Application.Quit(0);
    }

    // Каждое движение снимается серией кадров: по ним видно, что поза меняется и ничего не разваливается.
    IEnumerator AnimProbe()
    {
        void Look(Vector3 at, Vector3 from)
        {
            P.View.enabled = false;
            P.View.Lens.transform.position = at + from;
            P.View.Lens.transform.LookAt(at);
        }
        IEnumerator Series(string name, Func<Vector3> at, Vector3 from, params float[] times)
        {
            var begun = Time.realtimeSinceStartup;
            for (var i = 0; i < times.Length; i++)
            {
                while (Time.realtimeSinceStartup - begun < times[i])
                {
                    if (keepAlive) Sustain();
                    Look(at(), from);
                    yield return null;
                }
                Look(at(), from);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(shots, $"{name}_{i}.png"));
                yield return null;
            }
            P.View.enabled = true;
        }
        IEnumerator Go(string place)
        {
            foreach (var (seen, _) in GameUI.Cutscenes) S.SetFlag("cut_" + seen);
            M.UI.DebugGo(place);
            yield return Ready();
            M.UI.SkipCutscene();
            CloseDialogs();
            yield return Wait(0.5f);
            CloseDialogs();
        }
        yield return Wait(1f);
        M.NewGame();
        yield return Wait(1f);
        M.UI.SkipCutscene();
        CloseDialogs();
        keepAlive = true;
        S.SetFlag("eleanor_met");
        yield return Wait(8f);
        var lady = Find("Элеонора Уорд");
        if (!Check(lady, "Элеонора в кабинете")) yield break;
        var her = lady.transform;
        var face = her.Find("Body").forward;
        yield return Series("eleanor", () => her.position + Vector3.up * 1.05f, face * 2.2f + Vector3.Cross(Vector3.up, face) * 0.7f + Vector3.up * 0.25f, 0.2f, 1.6f);
        yield return Series("eleanor_face", () => her.position + Vector3.up * 1.6f, face * 0.8f + Vector3.up * 0.02f, 0.2f);
        yield return Series("eleanor_side", () => her.position + Vector3.up * 0.9f, Vector3.Cross(Vector3.up, face) * 2.6f + Vector3.up * 0.2f, 0.2f);
        yield return Go("street");
        yield return Wait(12f); // всплывающие находки уходят
        foreach (var foe in FindObjectsByType<Enemy>(FindObjectsSortMode.None)) Destroy(foe.gameObject);

        var walkers = FindObjectsByType<Patrol>(FindObjectsSortMode.None);
        P.SpawnAt(new Vector3(0, 0.1f, 8f), Quaternion.identity, false);
        var legs = walkers.Select(w => Fx.Find(w.transform, "Leg_L")).ToArray();
        var stood = legs.Select(l => l.localRotation).ToArray();
        var swung = new float[legs.Length];
        for (var until = Time.realtimeSinceStartup + 9f; Time.realtimeSinceStartup < until;)
        {
            for (var i = 0; i < legs.Length; i++) swung[i] = Mathf.Max(swung[i], Quaternion.Angle(legs[i].localRotation, stood[i]));
            yield return null;
        }
        Check(legs.Length == 2 && swung.All(a => a > 12f), "прохожие переставляют ноги: " + string.Join(", ", swung.Select(a => a.ToString("0"))));
        for (var i = 0; i < walkers.Length; i++)
        {
            var one = walkers[i].transform;
            yield return Series("walk" + i, () => one.position + Vector3.up, new Vector3(2.6f, 0.5f, 0.4f), 0.1f, 0.4f, 0.7f, 1f);
        }

        var hero = P.transform;
        P.SpawnAt(new Vector3(0, 0.1f, 2f), Quaternion.identity, false);
        yield return Wait(1f);
        Func<Vector3> self = () => hero.position + Vector3.up;
        yield return Series("hero_idle", self, new Vector3(1.6f, 0.4f, 2f), 0.1f, 1.4f);
        P.WalkTo = new Vector3(0, 0, 9f);
        yield return Series("hero_walk", self, new Vector3(2.8f, 0.4f, 0.3f), 0.4f, 0.55f, 0.7f);
        P.WalkTo = null;
        yield return Wait(0.6f);
        P.Model.Use();
        yield return Series("hero_use", self, new Vector3(2.2f, 0.4f, 0.8f), 0.22f);
        P.Model.WatchFlare(Fx.Past);
        yield return Series("hero_watch", self, new Vector3(1.2f, 0.4f, 2.1f), 0.33f);
        foreach (var gesture in new[] { PlayerModel.Gesture.Slow, PlayerModel.Gesture.Rewind, PlayerModel.Gesture.Sacrifice })
        {
            yield return Wait(0.8f);
            P.Model.WatchFlare(Fx.Past, gesture);
            yield return Series("hero_watch_" + gesture, self, new Vector3(1.2f, 0.4f, 2.1f), 0.08f, 0.35f);
        }
        P.Fire(hero.position + new Vector3(0, 1.4f, 20f));
        yield return Wait(0.6f);
        Check(P.Reload(), "перезарядка начата");
        yield return Series("hero_reload", self, new Vector3(1.8f, 0.3f, 1.4f), 0.12f, 0.45f, 0.72f, 0.95f, 1.25f);
        P.Model.Flinch();
        yield return Series("hero_flinch", self, new Vector3(2.4f, 0.4f, 0.4f), 0.05f);

        // Враги: появление, покой, удар, гибель.
        var away = new Vector3(0, 0.1f, 1f);
        P.SpawnAt(away, Quaternion.identity, false);
        foreach (var type in new[] { "clockwork", "faceless", "forgotten", "time_eater" })
        {
            var spot = new Vector3(0, 0, 19f);
            var foe = EnemyFactory.Create(type, "anim_" + type, spot);
            foe.transform.rotation = Quaternion.Euler(0, 180, 0);
            Func<Vector3> body = () => spot + Vector3.up * 1.1f;
            var from = new Vector3(1.7f, 0.7f, -3.6f);
            yield return Series(type + "_born", body, from, 0.15f, 0.4f, 1.4f, 2.4f);
            foe.Bash(5f, foe.Centre + Vector3.back * 0.5f);
            yield return Series(type + "_hit", body, from, 0.05f);
            for (var until = Time.realtimeSinceStartup + 8f; foe && !foe.IsDead && Time.realtimeSinceStartup < until;)
            {
                foe.Bash(10000f, foe.Centre + Vector3.back * 0.5f);
                if (foe && !foe.IsDead) yield return null;
            }
            yield return Series(type + "_die", body, from, 0.2f, 0.6f, 1.1f, 1.7f);
            CloseDialogs();
            yield return Wait(2.5f);
            Check(FindObjectsByType<Remains>(FindObjectsSortMode.None).Length == 0, "после гибели ничего не остаётся: " + type);
        }

        // Вещи, механизмы и окружение.
        keepAlive = false;
        IEnumerator Near(string name, string thing, Vector3 from, params float[] times)
        {
            var found = GameObject.Find(thing);
            if (!Check(found, "на месте: " + thing)) yield break;
            var at = found.transform.position;
            yield return Series(name, () => at, from, times);
        }
        yield return Go("street");
        yield return Wait(10f);
        foreach (var foe in FindObjectsByType<Enemy>(FindObjectsSortMode.None)) Destroy(foe.gameObject);
        yield return Near("moths", "Moths", new Vector3(0.9f, -0.1f, -0.9f), 0.1f, 0.4f);
        yield return Near("litter", "Litter", new Vector3(0.7f, 0.7f, -1f), 0.2f, 1.4f, 2.6f);
        var anchorSpot = FindObjectsByType<Interactable>(FindObjectsSortMode.None).First(i => i.kind == Interactable.Kind.Anchor);
        anchorSpot.Interact(M.PlayerObject);
        var post2 = anchorSpot.transform.position + Vector3.up;
        yield return Series("anchor_use", () => post2, new Vector3(2.4f, 0.9f, -2.4f), 0.15f, 0.5f);
        CloseDialogs();
        S.SetFlag("alibi_reconstructed");
        var chain = Find("Аварийная цепь");
        if (!Check(chain, "аварийная цепь на месте")) yield break;
        P.SpawnAt(new Vector3(0, 0.2f, 23.5f), Quaternion.identity, false);
        yield return Wait(0.5f);
        chain.Interact(M.PlayerObject);
        yield return Series("chain", () => new Vector3(0.8f, 2f, 27f), new Vector3(-1.2f, 0.4f, -4.4f), 0.3f, 1.2f, 2.3f);
        CloseDialogs();
        yield return Go("asylum");
        foreach (var foe in FindObjectsByType<Enemy>(FindObjectsSortMode.None)) Destroy(foe.gameObject);
        var box = FindObjectsByType<AmmoBox>(FindObjectsSortMode.None).First();
        var crate = box.transform.position;
        for (var i = 0; i < 6; i++)
        {
            P.Fire(P.transform.position + P.transform.forward * 8f + Vector3.up);
            yield return Wait(0.6f);
        }
        P.Gun.StartReload();
        yield return Wait(3f); // барабан берёт из запаса, и ящику есть что пополнить
        P.SpawnAt(crate + new Vector3(0, 0.1f, -1f), Quaternion.identity, false);
        yield return Series("ammo", () => crate + Vector3.up * 0.7f, new Vector3(2.2f, 0.7f, -1.2f), 0.06f, 0.22f, 0.42f);
        CloseDialogs();
        var span = FindObjectsByType<TemporalObject>(FindObjectsSortMode.None).First(t => t.objectId == "asylum_bridge");
        P.SpawnAt(new Vector3(0, 0.2f, 9f), Quaternion.identity, false);
        yield return Wait(6f);
        span.RestorePast();
        yield return Series("bridge", () => new Vector3(0, 0, 14.8f), new Vector3(2f, 2.4f, -3f), 0.15f, 0.45f, 0.8f, 1.6f);
        yield return Go("prologue");
        yield return Near("steam", "Steam", new Vector3(0.25f, 0.2f, -0.55f), 0.2f, 1.2f);
        keepAlive = true;

        yield return Go("boss");
        var boss = Doppelganger.Active;
        Check(boss, "Первый Артур на месте");
        yield return Wait(2f);
        CloseDialogs();
        Func<Vector3> him = () => boss ? boss.transform.position + Vector3.up * 1.2f : P.transform.position;
        yield return Series("boss_aim", him, new Vector3(2.8f, 0.6f, -2.8f), 0.2f, 1.2f, 2.1f);
        var first = boss.Anchors[0];
        var post = first.transform.position + Vector3.up * 1.2f;
        first.Disable();
        yield return Series("anchor_break", () => post, new Vector3(2f, 0.9f, -3.6f), 0.15f, 0.5f, 1.2f);
        CloseDialogs();
        yield return Series("boss_reel", him, new Vector3(2.8f, 0.6f, -2.8f), 0.25f);
        var last = boss.transform.position + Vector3.up * 0.9f;
        boss.Anchors[1].Active = true;
        boss.Anchors[1].Disable();
        boss.Anchors[2].Active = true;
        boss.Anchors[2].Disable();
        CloseDialogs();
        yield return Series("boss_die", () => last, new Vector3(3f, 1f, -3f), 0.3f, 1f, 2.2f, 3.2f);

        keepAlive = false;
        CloseDialogs();
        yield return Go("street");
        foreach (var foe in FindObjectsByType<Enemy>(FindObjectsSortMode.None)) Destroy(foe.gameObject);
        P.SpawnAt(new Vector3(0, 0.1f, 2f), Quaternion.identity, false);
        yield return Wait(1f);
        P.TakeDamage(10000f);
        yield return Series("hero_die", () => P.transform.position + Vector3.up * 0.6f, new Vector3(2.6f, 0.8f, 0.6f), 0.1f, 0.3f, 0.55f);
        Debug.Log($"AUTOTEST DONE: {checks} проверок пройдено");
        deadline = 0;
        SaveSystem.Erase();
        Application.Quit(0);
    }

    IEnumerator WindowProbe()
    {
        IEnumerator Snap(string name, float wait = 0.7f)
        {
            yield return Wait(wait);
            ScreenCapture.CaptureScreenshot(Path.Combine(shots, name + ".png"));
            yield return Wait(0.3f);
        }
        IEnumerator Shows(string name, Action open, bool talk = false)
        {
            CloseDialogs();
            open();
            Check(M.UI.Panel == "modal" && M.UI.Talking == talk, (talk ? "разговор снизу: " : "окно: ") + name);
            yield return Snap(name);
        }
        yield return Wait(1f);
        M.NewGame();
        yield return Ready();
        M.UI.SkipCutscene();
        yield return Wait(1f);
        CloseDialogs();
        yield return Ready();
        S.SetFlag("second_knock_answered");
        P.SpawnAt(new Vector3(2.6f, 0.2f, 1.3f), Quaternion.Euler(0, 90, 0), false);
        P.View.Yaw = 90;
        yield return Snap("palm", 3f);
        P.View.enabled = false; // крупный план стекла
        P.View.Lens.transform.position = new Vector3(2.8f, 1.7f, 0.5f);
        P.View.Lens.transform.LookAt(new Vector3(4.95f, 1.5f, 1.9f));
        yield return Snap("palm_close");
        P.View.enabled = true;

        M.UI.DebugGo("street");
        yield return Ready();
        M.UI.SkipCutscene();
        yield return Wait(0.5f);
        CloseDialogs();
        S.SetFlag("seen_lamp");
        foreach (var (name, z, yaw) in new[] { ("label_front", 8.5f, 0f), ("label_back", 17f, 180f) })
        {
            P.SpawnAt(new Vector3(-2.6f, 0.2f, z), Quaternion.Euler(0, yaw, 0), false);
            P.View.Yaw = yaw;
            yield return Snap(name, 2.5f);
        }
        yield return Wait(8f); // уведомления уходят
        yield return Shows("w_door", () => M.UI.Show("Дверь на улицу", "Ещё рано. Письмо, стук в дверь, часы и револьвер: сначала разберитесь, что происходит в кабинете."));
        yield return Shows("w_echo", () => M.UI.Show("Эхо у разбитого фонаря", "Дождь замирает. Прошлая ночь: выстрел — и фонарь брызжет стеклом. Хейл бежит к площади. Бьёт колокол.\n\nДорожка записана в журнал (J, «Хронология»)."));
        yield return Shows("w_missing", () => M.UI.Show("Эхо: карточка пропавшей", "Чернила поднимаются над бумагой. Призрачная рука — ваша рука — выводит: «Элеонора Уорд, Блекфраерс-лейн».\n\nТа же ошибка в названии улицы, что и в некрологе. Вы уже расследовали её исчезновение."));
        yield return Shows("w_memory", () => M.UI.Show("Редкое воспоминание", "Кто-то поёт ребёнку. Это воспоминание плотнее прочих: им можно вытащить человека из временной петли — или усилить часы."));
        yield return Shows("w_hale", () => M.UI.Dialog("hale_first"));
        yield return Shows("w_witness", () => M.UI.Dialog("street_witness"));
        yield return Shows("w_eleanor", () => M.UI.Dialog("eleanor_photo"));
        yield return Shows("t_eleanor", () => M.UI.Dialog("eleanor_l1"), true);
        yield return Shows("t_voice", () => M.UI.Dialog("door_answer"), true);
        yield return Shows("t_long", () => M.UI.Dialog("messenger"), true);
        yield return Shows("t_arthur", () => M.UI.FirstArthur(), true);
        for (var i = 0; i < 6 && M.UI.Panel == "modal"; i++) M.UI.Choose(0);
        yield return Shows("t_choices", () => M.UI.Dialog("door_knock2"), true);
        M.UI.Close();
        var memory = ItemDb.Items.First(p => p.Value.type == "memory" && p.Value.unique && !p.Value.sacrificable).Key;
        S.Give(memory);
        yield return Shows("w_memchoice", () => M.UI.MemoryChoice(memory));
        M.UI.Close();
        S.SetFlag("boss_defeated");
        yield return Shows("w_final1", () => M.UI.EndingChoice());
        M.UI.Choose(0);
        yield return Snap("w_final2");
        M.UI.Choose(M.UI.Choices.Count - 1);
        yield return Snap("w_final3");
        M.UI.Close();
        M.UI.Open("clock");
        yield return Snap("w_clock");
        M.UI.Close();
        Check(S.ChooseEnding("midnight"), "выбрана концовка");
        M.UI.Open("ending");
        yield return Snap("e_midnight");
        M.UI.Close();

        M.UI.DebugGo("workshop");
        yield return Ready();
        M.UI.SkipCutscene();
        yield return Wait(0.5f);
        CloseDialogs();
        keepAlive = true;
        Sustain();
        yield return Wait(8f);
        P.View.Yaw = 25;
        yield return Wait(0.6f);
        var shot = P.Fire(At + Vector3.up * 1.4f + Quaternion.Euler(0, 25, 0) * Vector3.forward * 12f);
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, "shot.png"));
        Check(shot != null && P.Model.Muzzle.position.y - At.y < 1.55f, "выстрел идёт от пистолета у груди: " + (P.Model.Muzzle.position.y - At.y));
        yield return Wait(0.4f);
        Debug.Log($"AUTOTEST DONE: {checks} проверок пройдено");
        deadline = 0;
        SaveSystem.Erase();
        Application.Quit(0);
    }

    IEnumerator PaperProbe()
    {
        IEnumerator Snap(string name)
        {
            yield return Wait(0.9f);
            ScreenCapture.CaptureScreenshot(Path.Combine(shots, name + ".png"));
            yield return Wait(0.4f);
        }
        yield return Wait(1f);
        cutProbe = true; // сцену «Стук в дверь» смотрим по кадрам, остальные пропускаются
        M.NewGame();
        for (var t = Time.realtimeSinceStartup + 20f; M.UI.CutsceneId != "wake" && Time.realtimeSinceStartup < t;) yield return null;
        yield return Wait(0.5f);
        M.UI.SkipCutscene();
        yield return null;
        Check(M.UI.CutsceneId == "visit", "после пробуждения стучит Элеонора");
        for (var n = 1; M.UI.CutsceneId == "visit"; n++)
        {
            var line = M.UI.Subtitle;
            yield return Wait(3.8f);
            ScreenCapture.CaptureScreenshot(Path.Combine(shots, $"visit_{n}.png"));
            yield return Wait(0.3f);
            if (M.UI.Subtitle == line) M.UI.NextShot();
            yield return Wait(0.2f);
        }
        cutProbe = false;
        for (var t = Time.realtimeSinceStartup + 10f; M.UI.CutsceneId != "" && Time.realtimeSinceStartup < t;) yield return null;
        CloseDialogs();
        yield return Ready();
        yield return Walk(-2.2f, 4.45f);
        yield return Walk(-2.2f, 1.9f);
        yield return Walk(0.2f, 1.9f);
        P.View.Yaw = 0;
        yield return Snap("desk_focus");
        yield return Use("Стол", keepOpen: true);
        Check(M.UI.Panel == "desk" && M.UI.DeskThings().Count >= 6, "у стола одно действие, в окне все вещи: " + M.UI.DeskThings().Count);
        yield return Snap("desk");
        foreach (var (title, shot) in new[] { ("Письмо", "letter"), ("Фотография", "photo"), ("Карманные часы", "watch"), ("Револьвер", "gun") })
        {
            if (shot == "watch" || shot == "gun")
            {
                Check(M.UI.DeskTake(title) && M.UI.Panel == "desk" && M.UI.Remarking, "находка в одну строку, стол остаётся открыт: " + title);
                yield return Snap(shot + "_brief");
            }
            Check(M.UI.DeskTake(title) && M.UI.Panel == "doc", "со стола открывается: " + title);
            yield return Snap(shot);
            if (M.UI.Glancing)
            {
                M.UI.Unfold();
                yield return Snap(shot + "_full");
            }
            M.UI.CloseDocument();
            Check(M.UI.Panel == "desk", "после листа снова стол");
        }
        Check(S.Has("letter_read") && S.Has("watch_taken") && S.Has("revolver_taken"), "письмо прочитано, часы и револьвер взяты");
        yield return Snap("desk_after");
        M.UI.Close();
        yield return Ready();
        S.Give("keys_bundle");
        yield return Snap("pickup");
        foreach (var (key, title, text) in new[]
        {
            ("doc_order_arthur", "Заказ с вашей подписью", ItemDb.Items["doc_order_arthur"].description), ("История болезни", "История болезни", ""),
            ("Медицинская карта", "Медицинская карта", ""), ("Приказ о заключении", "Приказ о заключении", ""),
            ("doc_future_newspaper", "Газета", ItemDb.Items["doc_future_newspaper"].description), ("doc_clockmaker_journal", "Журнал", ItemDb.Items["doc_clockmaker_journal"].description),
            ("note_inherited", "Записка", ItemDb.Items["note_inherited"].description), ("Письма самому себе", "Письма самому себе", "Три письма, и каждое короче предыдущего."),
        })
        {
            M.UI.Read(key, title, text);
            yield return Snap("leaf_" + key);
            M.UI.CloseDocument();
        }
        foreach (var id in new[] { "doc_order_arthur", "doc_clockmaker_journal", "testimony_hale", "echo_lamp" }) S.Give(id);
        for (var t = Time.realtimeSinceStartup + 3f; M.UI.Panel != "doc" && Time.realtimeSinceStartup < t;) yield return null;
        Check(M.UI.Panel == "doc", "после получения показаний открывается досье свидетеля");
        yield return Snap("dossier");
        M.UI.CloseDocument();
        yield return Wait(0.6f);
        yield return Snap("toast_goal");
        M.UI.Open("journal");
        yield return Snap("journal");
        M.UI.JournalTab(5);
        yield return Snap("journal_awards");
        M.UI.Close();
        M.UI.Open("controls");
        yield return Snap("controls");
        M.UI.Close();

        M.UI.DebugGo("street");
        yield return Ready();
        CloseDialogs();
        M.UI.SkipCutscene();
        yield return Wait(0.5f);
        CloseDialogs();
        yield return Use("Констебль Эдвард Хейл", keepOpen: true);
        Check(M.UI.Panel == "modal", "разговор с констеблем открылся");
        yield return Snap("talk");
        CloseDialogs();
        yield return Wait(0.3f);
        CloseDialogs();
        yield return Wait(0.3f);
        var walkers = FindObjectsByType<Patrol>(FindObjectsSortMode.None);
        var before = walkers.Select(w => w.transform.position).ToArray();
        P.SpawnAt(new Vector3(0, 0.2f, 1f), Quaternion.identity, false);
        yield return Wait(14f); // всплывающие находки уходят
        before = walkers.Select(w => w.transform.position).ToArray();
        yield return Snap("street_1");
        P.SpawnAt(new Vector3(0, 0.2f, 1.2f), Quaternion.identity, false);
        yield return Wait(5f);
        yield return Snap("street_2");
        Check(walkers.Length == 2 && walkers.Select((w, i) => Vector3.Distance(w.transform.position, before[i])).All(d => d > 1f), "констебль и свидетель ходят по улице");

        M.UI.DebugGo("boss");
        yield return Ready();
        CloseDialogs();
        keepAlive = true;
        var boss = Doppelganger.Active;
        var last = boss.transform.position;
        var heading = Vector3.zero;
        int turns = 0, frames = 0;
        var path = 0f;
        for (var t = Time.time + 12f; Time.time < t && boss && !boss.IsDead;)
        {
            yield return new WaitForSeconds(0.1f);
            Sustain();
            CloseDialogs();
            var step = boss.transform.position - last;
            step.y = 0;
            last = boss.transform.position;
            path += step.magnitude;
            frames++;
            if (step.magnitude < 0.03f) continue;
            if (heading != Vector3.zero && Vector3.Dot(step.normalized, heading) < -0.5f) turns++;
            heading = step.normalized;
        }
        yield return Snap("boss");
        Check(path > 5f && turns <= 8, $"Первый Артур движется без дрожи: путь {path:0.0} м, разворотов {turns} за {frames} замеров");
        Debug.Log($"AUTOTEST DONE: {checks} проверок пройдено");
        deadline = 0;
        SaveSystem.Erase();
        Application.Quit(0);
    }

    IEnumerator CutsceneProbe()
    {
        IEnumerator Watch(string id, Action begin, bool chained = false)
        {
            begin();
            for (var t = Time.realtimeSinceStartup + 20f; M.UI.CutsceneId != id && Time.realtimeSinceStartup < t;) yield return null;
            if (!Check(M.UI.CutsceneId == id, "кат-сцена началась: " + id)) yield break;
            for (var n = 1; M.UI.CutsceneId == id; n++)
            {
                var line = M.UI.Subtitle;
                yield return Wait(4.2f);
                ScreenCapture.CaptureScreenshot(Path.Combine(shots, $"cut_{id}_{n}.png"));
                yield return Wait(0.3f);
                if (M.UI.Subtitle == line) M.UI.NextShot();
                yield return Wait(0.2f);
            }
            if (chained) yield break; // следом сразу идёт другая сцена
            Check(P.View.enabled && !M.Frozen && !P.Posing, "после сцены камера и мир вернулись: " + id);
            CloseDialogs();
            yield return Wait(0.3f);
        }
        yield return Wait(1f);
        if (newCuts)
        {
            Walls.Watching = true;
            M.NewGame();
            yield return Wait(0.5f);
            M.UI.SkipCutscene();
            yield return Wait(0.3f);
            M.UI.SkipCutscene();
            yield return Wait(0.3f);
            CloseDialogs();
            IEnumerator Scene(string id, string place, params string[] flags)
            {
                if (only != "" && !only.Split(',').Contains(id)) yield break;
                foreach (var (seen, _) in GameUI.Cutscenes) S.SetFlag("cut_" + seen); // чтобы сами не начинались
                if (place.StartsWith("end:")) M.UI.DebugEnding(place.Substring(4));
                else if (place != "") M.UI.DebugGo(place);
                yield return Ready();
                foreach (var flag in flags) S.SetFlag(flag);
                yield return Wait(0.5f);
                M.UI.SkipCutscene();
                CloseDialogs();
                yield return Wait(0.3f);
                yield return Watch(id, () => M.UI.PlayCutscene(id));
                // Пропуск посреди сцены: камера вернулась, вещи видны как прежде, временных копий не осталось.
                CloseDialogs();
                yield return Wait(0.6f);
                var things = FindObjectsByType<Transform>(FindObjectsSortMode.None).Select(x => x.GetInstanceID()).ToHashSet();
                // враги сами то видны, то нет: их не считаем
                var visible = FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && !r.GetComponentInParent<Enemy>()).ToArray();
                M.UI.PlayCutscene(id);
                yield return Wait(2.5f);
                M.UI.SkipCutscene();
                yield return Wait(1.5f); // искры и кольца догорают сами
                var left = FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(x => !things.Contains(x.GetInstanceID())).Select(x => x.name).Distinct().Take(6).ToArray();
                var gone = visible.Where(r => r && !r.enabled).Select(r => r.transform.root.name + "/" + r.name).Take(6).ToArray();
                Check(P.View.enabled && !M.Frozen && !P.Posing && left.Length == 0 && gone.Length == 0,
                    $"пропуск сцены {id}: лишнее [{string.Join(", ", left)}], пропало [{string.Join(", ", gone)}]");
                CloseDialogs();
            }
            yield return Scene("visit", "");
            yield return Scene("news", "", "letter_read", "eleanor_met");
            yield return Scene("palm", "", "eleanor_met", "photo_changed", "second_knock_answered");
            yield return Scene("street", "street");
            yield return Scene("workshop_eleanor", "lift", "doppel_plate_echo_seen");
            yield return Scene("cell", "apprentice", "apprentice_met");
            yield return Scene("asylum_eleanor", "apprentice", "archive_key_found");
            yield return Scene("cathedral_eleanor", "cathedral");
            yield return Scene("end_dawn", "end:dawn");
            yield return Scene("end_last_sacrifice", "end:last_sacrifice");
            yield return Scene("end_midnight", "end:midnight");
            foreach (var bump in Walls.Bumps) Debug.Log("ПУТЬ ЗАДЕВАЕТ " + bump);
            Check(Walls.Bumps.Count == 0, "в кат-сценах никто не идёт сквозь стены, вещи и людей: задето " + Walls.Bumps.Count);
            Walls.Watching = false;
            // Новые окна и подсказки: по снимку на каждое. Состояние с чистого листа, чтобы загадки были не решены.
            M.NewGame();
            yield return Wait(0.5f);
            M.UI.SkipCutscene();
            yield return Wait(0.3f);
            M.UI.SkipCutscene();
            yield return Wait(0.3f);
            CloseDialogs();
            IEnumerator Go(string place)
            {
                M.UI.DebugGo(place);
                foreach (var (seen, _) in GameUI.Cutscenes) S.SetFlag("cut_" + seen);
                yield return Ready();
                yield return Wait(0.5f);
                M.UI.SkipCutscene();
                CloseDialogs();
                yield return Wait(0.5f);
                CloseDialogs();
            }
            IEnumerator Look(string name, Vector3 from, Vector3 at)
            {
                P.View.enabled = false;
                P.View.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                yield return Shot(name);
                P.View.enabled = true;
            }
            yield return Go("prologue");
            yield return Look("new_office", new Vector3(0.6f, 2.3f, 4.6f), new Vector3(4.6f, 1f, 1.5f));
            yield return Go("street");
            yield return Shot("new_guide");
            M.UI.OpenSync("street");
            yield return Shot("new_sync");
            M.UI.OpenQuestion("alibi");
            yield return Shot("new_question");
            M.UI.OpenQuestion("order");
            yield return Shot("new_question_order");
            M.UI.OpenQuestion("newspapers");
            yield return Shot("new_question_news");
            M.UI.Open("cipher");
            yield return Shot("new_cipher");
            S.Deaths.Add("Ночь 1, Мастерская часовщика: гибель, потеряно фрагментов — 3");
            S.Deaths.Add("Ночь 2, Лечебница: гибель, потеряно фрагментов — 1");
            M.UI.Open("journal");
            for (var tab = 0; tab < 6; tab++)
            {
                M.UI.JournalTab(tab);
                yield return Shot("new_journal_" + tab);
            }
            M.UI.Close();
            yield return Go("workshop");
            yield return Look("new_ammo", new Vector3(1.6f, 1.9f, 2f), new Vector3(4.2f, 0.7f, 4.5f));
            // За открытой дверью видна комната: выход мастерской и дверь кабинета с улицы.
            foreach (var swing in FindObjectsByType<DoorSwing>(FindObjectsSortMode.None)) swing.Pose(1);
            yield return Look("new_door_workshop", new Vector3(0.9f, 1.9f, 4.4f), new Vector3(0, 1.5f, 0));
            P.SpawnAt(new Vector3(0, 0.05f, 8f), Quaternion.identity, true);
            P.Fire(new Vector3(0, 1.4f, 20f));
            yield return Wait(0.08f);
            ScreenCapture.CaptureScreenshot(Path.Combine(shots, "new_bullet.png"));
            yield return Wait(0.5f);
            M.UI.Open("pause");
            M.UI.Open("settings");
            yield return Wait(1f);
            yield return Shot("new_settings");
            M.UI.Close();
            yield return Go("street");
            foreach (var swing in FindObjectsByType<DoorSwing>(FindObjectsSortMode.None)) swing.Pose(1);
            yield return Look("new_door_office", new Vector3(2.6f, 1.9f, -1.2f), new Vector3(6.5f, 1.4f, -2f));
            yield return Look("new_door_asylum", new Vector3(2.8f, 1.9f, 3.6f), new Vector3(6.5f, 1.4f, 5f));
            yield return Go("workshop");
            P.SpawnAt(new Vector3(0, 0.05f, 21.3f), Quaternion.identity, true);
            P.View.Yaw = 0;
            yield return Shot("new_gear");
            P.TryStopTime();
            yield return Shot("new_gear_stop");
            yield return Go("cathedral");
            P.SpawnAt(new Vector3(0, 0.05f, 19f), Quaternion.identity, true);
            P.View.Yaw = 0;
            yield return Shot("new_gear_cathedral");
            yield return Go("apprentice");
            S.SetFlag("cell_echo_mattress_seen");
            S.SetFlag("cell_echo_glass_seen");
            yield return Look("new_tray", new Vector3(-3.9f, 2.4f, 35.4f), new Vector3(-2.6f, 0, 37.2f));
            Debug.Log($"AUTOTEST DONE: {checks} проверок пройдено");
            deadline = 0;
            SaveSystem.Erase();
            Application.Quit(0);
            yield break;
        }
        yield return Watch("wake", M.NewGame, true);
        yield return Watch("visit", () => { });
        yield return Watch("thirteen", () => M.UI.DebugGo("street"));
        yield return Watch("creature", () => M.UI.DebugGo("workshop"));
        yield return Watch("memory", () => Foe("faceless_1").Hit(100000f, Foe("faceless_1").Centre, false, BulletKind.Normal));
        yield return Watch("truth", () => { M.UI.DebugGo("archive"); S.SetFlag("first_launch_heard"); });
        M.UI.DebugGo("boss");
        yield return Ready();
        yield return Watch("meeting", () => M.UI.PlayCutscene("meeting", M.UI.FirstArthur));
        Debug.Log($"AUTOTEST DONE: {checks} проверок пройдено");
        deadline = 0;
        SaveSystem.Erase();
        Application.Quit(0);
    }

    IEnumerator Start()
    {
        Directory.CreateDirectory(shots);
        deadline = Time.realtimeSinceStartup + 900f;
        while (M == null || M.PlayerObject == null || M.UI.Panel != "menu") yield return null;
        if (prologueProbe)
        {
            deadline = 0;
            yield return PrologueProbe();
            yield break;
        }
        if (fpsProbe)
        {
            deadline = 0; // замер длиннее обычного прохождения
            yield return FpsProbe();
            yield break;
        }
        if (volumeProbe != null)
        {
            yield return VolumeProbe();
            yield break;
        }
        if (lightProbe)
        {
            yield return LightProbe();
            yield break;
        }
        if (viewProbe)
        {
            yield return ViewProbe();
            yield break;
        }
        if (baseProbe)
        {
            yield return BaseProbe();
            yield break;
        }
        if (animProbe)
        {
            yield return AnimProbe();
            yield break;
        }
        if (windowProbe)
        {
            yield return WindowProbe();
            yield break;
        }
        if (paperProbe)
        {
            yield return PaperProbe();
            yield break;
        }
        if (cutProbe)
        {
            yield return CutsceneProbe();
            yield break;
        }
        yield return MainMenu();
        if (M.LoadedLocation != "Office") yield break;
        yield return Ready();
        Check(M.LoadedLocation == "Office" && M.UI.Panel == "" && M.UI.CutsceneId == "" && M.UI.Remarking, "новая игра: после сцен пролога управление без окна");
        yield return Shot("01_office");
        yield return Survey("office", View(0, 2.5f, 0.4f, 0, 1.2f, 5), View(-3.8f, 2.8f, 6.8f, 1.6f, 1f, 1.5f), View(2.2f, 2.2f, 1, -3.5f, 1.5f, 7.5f), View(-2.5f, 2.2f, 2, 4.8f, 1.2f, 4.5f), View(0.4f, 1.8f, 1.4f, 0.2f, 0.85f, 3.1f));
        yield return CameraStaysInside();
        yield return Walk(-2.2f, 4.45f);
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

        // ---------- Пролог: второй стук ----------
        yield return Use("Дверь на улицу");
        Check(M.LoadedLocation == "Office", "дверь кабинета заперта до пролога");
        yield return Use("Стол", keepOpen: true);
        Check(M.UI.DeskTake("Письмо") && M.UI.Glancing, "письмо: сразу главная строка");
        yield return Shot("01f_letter_glance");
        M.UI.Unfold();
        Check(M.UI.Panel == "doc" && !M.UI.Glancing, "письмо целиком по отдельному действию");
        CloseDialogs();
        yield return Ready();
        Check(S.Has("letter_read") && Find("Дверь") != null, "письмо прочитано: в дверь стучат");
        yield return Use("Дверь", keepOpen: true);
        yield return Ready();
        Check(S.Has("eleanor_met") && M.UI.Panel == "" && Find("Завтрашняя газета") != null, "дверь открывается без окна, Элеонора принесла газету");
        yield return Use("Завтрашняя газета", keepOpen: true);
        Check(M.UI.DocumentKind == LeafKind.Tomorrow && !S.Has("photo_changed"), "газета: дата, портрет и некролог на одном листе");
        yield return Wait(4.2f);
        yield return Shot("02_newspaper");
        M.UI.CloseDocument();
        Check(S.Inventory.Count("doc_future_newspaper") == 1 && S.Has("photo_changed") && M.UI.Remarking, "газета осмотрена: констебль на снимке, Элеонора говорит, к кому идти");
        yield return Wait(0.3f);
        yield return Shot("02_eleanor");
        yield return Use("Дверь", keepOpen: true);
        yield return Say("Спросить через дверь");
        yield return Ready();
        Check(S.Has("voice_heard") && S.Has("second_knock_answered") && M.UI.Panel == "", "голос из тринадцатого часа слышен в сцене, окна после неё нет");
        yield return Use("Эхо: отпечаток ладони");
        Check(!S.Has("corridor_echo_seen"), "без часов отпечаток молчит");
        yield return FromDesk("Карманные часы");
        yield return Use("Эхо: отпечаток ладони", keepOpen: true);
        yield return Wait(0.4f);
        Check(S.Has("corridor_echo_seen") && M.UI.Panel == "" && M.UI.Remarking, "эхо отпечатка: Элеонора у стекла и одна строка");
        yield return Shot("02b_palm");
        yield return Use("Эхо: карточка пропавшей");
        Check(!P.Armed && P.Fire(At + Vector3.forward * 5f) == null, "пока револьвер на столе, стрелять нечем");
        yield return FromDesk("Револьвер");
        Check(P.Armed, "взятый револьвер оказался в руке");
        Check(P.HasAbility("unlock_stop") && S.Has("corridor_echo_seen") && S.Has("missing_card_found"), "пролог: часы, эхо в коридоре, карточка пропавшей");
        yield return Door("Дверь на улицу", "London");
        Check(S.Quests.Completed.Contains("q_prologue"), "пролог завершён");
        yield return Shot("03_london");
        Check(M.UI.HudShown >= 1f && M.UI.HudGoal == S.Quests.Objective(S.Flags), "после перехода HUD показывает настоящую цель: " + M.UI.HudGoal);
        yield return Survey("london", View(0, 3.2f, -3.5f, 0, 2.4f, 20), View(4.5f, 2.2f, 5, -5, 1f, 12), View(-3, 2f, 18, 4, 2.6f, 36), View(0, 4.5f, 22, 3, 7f, 44));

        // ---------- Глава I: убийство, которого ещё не было ----------
        Check(Find("Связка ключей") == null, "ключей от мастерской пока нет");
        yield return Use("Эхо у разбитого фонаря");
        Check(!S.Has("lamp_echo_seen"), "эхо без показаний не открывается");
        yield return Use("Констебль Эдвард Хейл");
        yield return Use("Элеонора Уорд");
        Check(S.Inventory.Count("testimony_hale") == 1 && S.Has("eleanor_testimony_collected"), "два правдивых и противоречивых показания");
        yield return Use("Эхо у разбитого фонаря");
        yield return Use("Эхо у соборной арки");
        yield return Shot("04_echo");
        yield return Use("Сопоставить эхо", keepOpen: true);
        Check(M.UI.Panel == "sync", "открыта синхронизация двух дорожек");
        yield return Shot("04b_sync");
        Check(!S.TrySync("street", 0) && !S.Has("street_echo_synchronized"), "неверное совмещение ничего не открывает");
        Check(S.TrySync("street", Timeline.Street.Solution) && S.Inventory.Count("doc_chronology") == 1, "дорожки совмещены по колоколу");
        M.UI.OpenQuestion("alibi");
        yield return Shot("04c_alibi");
        Check(!S.Answer(Timeline.Alibi, (Timeline.Alibi.correct + 1) % 3) && !S.Has("alibi_reconstructed"), "неверный ответ об алиби ничего не открывает");
        M.UI.Close();
        yield return Door("Кабинет", "Office");
        yield return Use("Доска расследования", keepOpen: true);
        yield return Evidence();
        S.Inventory.Add("fragment", 10); // на пробное улучшение
        yield return Use("Механизм часов", keepOpen: true);
        Check(S.Buy("stop_duration_1") && P.HasUpgrade("stop_duration_1") && P.StopDuration == 4f, "улучшение куплено и действует");
        yield return Shot("04_upgrades");
        M.UI.Close();
        yield return Door("Дверь на улицу", "London");
        M.UI.Open("journal");
        yield return Shot("04d_journal");
        M.UI.Close();

        yield return Walk(0, 24.5f);
        P.WalkTo = new Vector3(0, 0, 31);
        yield return Wait(2f);
        P.WalkTo = null;
        Check(!S.Has("gate_passed") && At.z < 26.6f, "решётка не пропускает бегом");
        yield return Route(0, 25.3f, 1.6f, 25.3f);
        var chain = Find("Аварийная цепь");
        yield return UseIt(chain, direct: true);
        var raised = LoopMechanism.Find("north_gate");
        Check(S.Has("gate_opened"), "цепь поднимает решётку по кнопке");
        yield return Wait(1f);
        yield return Shot("05_gate");
        yield return Wait(1.6f);
        Check(raised.Locked == 1, "решётка дошла доверху и осталась там");
        yield return Route(0, 25.3f, 0, 30);
        Check(S.Has("gate_passed"), "решётка закреплена открытой: проход");
        yield return Use("Связка ключей");
        yield return Use("Человек в бордовом пальто");
        Check(S.Has("workshop_key_found") && S.Has("messenger_met") && S.Quests.Completed.Contains("q_gate"), "ключи двойника, ложный подозреваемый");
        yield return Notebook();
        yield return CaseBook();
        yield return Door("Мастерская часовщика", "Clockmaker");
        yield return Shot("06_clockmaker");
        yield return Survey("clockmaker", View(0, 2.9f, 0.8f, 0, 1.4f, 12), View(2, 2.6f, 45, -4, 1f, 50), View(1.5f, 2.6f, 53, -3, 1.4f, 61));

        // ---------- Глава II: мастерская ----------
        Check(P.HasAbility("unlock_slow"), "в мастерской открыто замедление");
        yield return Fight("faceless_1");
        Check(S.Has("faceless_defeated") && P.HasAbility("unlock_rewind"), "Безликий побеждён, открыта перемотка себя");
        yield return Wait(2f);
        Check(S.Inventory.Count("fragment") >= 2, "воспоминание Безликого долетело до игрока");
        Sustain();
        var start = At;
        yield return Walk(start.x, start.z + 3f);
        Check(P.TryRewind() && Vector3.Distance(At, start) < 1f, "перемотка себя возвращает назад");
        yield return Wait(0.5f);
        Sustain();
        yield return Walk(0, 15.2f);
        Check(P.TrySlowTime(), "лезвия замедлены");
        for (var i = 0; i < 40 && !S.Has("blades_passed"); i++) { Sustain(); P.WalkTo = new Vector3(0, 0, 21.6f); yield return Wait(0.1f); }
        P.WalkTo = null;
        Check(S.Has("blades_passed"), "лезвия пройдены");
        yield return Walk(0, 21.6f);
        P.WalkTo = new Vector3(0, 0, 27);
        yield return Wait(1.5f);
        P.WalkTo = null;
        Check(!S.Has("gear_passed") && At.z < 23.2f, "шестерня отбрасывает, пока крутится");
        var wheel = LoopMechanism.Find("gear_wheel");
        for (var t = Time.realtimeSinceStartup + 20f; Time.realtimeSinceStartup < t && !(wheel.Near(2) && !TimeController.Stopped);) { Sustain(); yield return null; }
        Check(P.TryStopTime(), "время остановлено у просвета");
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, "06b_gear_stop.png"));
        P.WalkRun = true;
        yield return Walk(0, 26.5f);
        P.WalkRun = false;
        Check(S.Has("gear_passed"), "через просвет остановленной шестерни");
        yield return Wait(2f);
        Sustain();
        yield return Walk(0, 29);
        var armored = (Clockwork)Foe("clockwork_1");
        while (armored.CoreOpen) yield return null;
        Check(!armored.Hit(25f, armored.Centre, false, BulletKind.Normal), "броня не пробивается при закрытом ядре");
        yield return Fight("clockwork_1");

        yield return Use("Записка о приводе");
        Check(P.HasAbility("unlock_restore"), "открыта локальная перемотка механизма");
        yield return Use("Журнал часовщика");
        Check(!S.Has("clockmaker_journal_found"), "без платформы журнал не достать");
        var lift = LoopMechanism.Find("lift");
        var drive = Find("Привод противовеса");
        var latch = Find("Средний фиксатор");
        yield return UseIt(latch);
        Check(!S.Has("workshop_platform_fixed"), "платформа проскакивает фиксатор");
        var energy = P.Energy;
        Sustain();
        energy = P.Energy;
        drive.Interact(M.PlayerObject);
        yield return null;
        Check(lift.Driving && P.Energy < energy, "привод поднимает платформу и стоит энергии");
        yield return Wait(Director.RewindSeconds + 0.4f);
        Check(lift.Parked && lift.Near(1), "платформа ждёт у фиксатора");
        latch.Interact(M.PlayerObject);
        yield return Wait(0.2f);
        CloseDialogs();
        Check(S.Has("workshop_platform_fixed") && lift.Locked == 1, "противовес закреплён у среднего фиксатора");
        yield return Shot("07_lift");
        yield return Route(0.6f, 47, 0.6f, 43.4f, -3.6f, 43.4f, -3.6f, 48.6f);
        yield return Use("Журнал часовщика", direct: true);
        Check(S.Has("clockmaker_journal_found"), "журнал часовщика с уступа");
        yield return Route(-3.6f, 47, 0, 47);
        yield return Use("Заказ с вашей подписью");
        yield return Use("Аварийный протокол привода");
        yield return Use("Эхо: третья пластина");
        yield return Use("Элеонора Уорд");
        Check(S.Has("order_found") && S.Has("archive_cipher_partial") && S.Has("doppel_plate_echo_seen") && S.Quests.Completed.Contains("q_workshop"), "приказ, протокол без третьего символа, эхо двойника");

        yield return Expiry();
        Check(S.Has("workshop_platform_fixed"), "гибель возвращает к якорю, решения сохранены");
        yield return Door("К лечебнице", "London");
        yield return Door("Заброшенная лечебница", "Asylum");
        yield return Shot("10_asylum");
        yield return Survey("asylum", View(0, 2.8f, 0.8f, 0, 1f, 14), View(-3, 2.5f, 20, 4.5f, 0.8f, 27), View(2, 2.4f, 33.5f, -3.5f, 1.2f, 40));

        // ---------- Глава III: лечебница ----------
        yield return Use("Дежурный журнал");
        yield return Use("Маятник и звонки");
        yield return Wait(7.5f);
        CloseDialogs();
        Check(S.Has("asylum_bells_heard"), "три звонка, маятник повторил движение");
        yield return Use("Северное крыло");
        Check(S.Has("asylum_wrong_wing") && At.z < 3.5f && !S.Has("asylum_bell_puzzle_solved"), "ложный звонок возвращает к входу без потери прогресса");
        yield return Use("Южное крыло");
        Check(S.Has("asylum_bell_puzzle_solved") && Find("Южное крыло") == null, "южное крыло открыто");
        yield return Shot("11_wing");
        P.WalkTo = new Vector3(0, 0, 20);
        yield return Wait(4.5f);
        P.WalkTo = null;
        Check(At.z < 18f && At.y > -1f, "через провал не пройти, падение возвращает к входу");
        Sustain();
        yield return Use("Локальная перемотка");
        // Забытый ждёт за провалом и идёт навстречу по вернувшемуся мосту: тогда пора стрелять, а не упираться в него.
        yield return Walk(0, 20, () => Foe("forgotten_1") is Enemy near && Vector3.Distance(At, near.transform.position) < 2f);
        yield return Fight("forgotten_1");
        yield return Walk(0, 20);
        Check(At.y > -0.5f && S.Has("bridge_restored"), "мост перемотан и держит игрока");
        yield return Use("Редкое воспоминание");
        yield return Use("История болезни");
        Check(S.Inventory.Count("memory_lullaby") == 1, "редкое воспоминание найдено");
        yield return Route(0, 34, 0, 38.4f);
        yield return Use("Ученик часовщика", direct: true);
        Check(S.Has("apprentice_met"), "ученик в минутной петле");
        yield return Route(0, 36.8f);
        Find("Дверь камеры").Interact(M.PlayerObject);
        yield return Wait(0.6f);
        yield return Shot("12_cell");
        yield return Wait(1.9f);
        Check(S.Has("cell_door_held") && LoopMechanism.Find("cell_door").Locked == 1, "дверь камеры подперта и открыта");
        yield return Route(0, 38.4f);
        yield return Use("Ученик часовщика", "Пожертвовать", direct: true);
        Check(S.Has("apprentice_saved") && S.Has("rare_memory_sacrificed") && S.Inventory.Count("memory_lullaby") == 0, "ученик спасён ценой воспоминания");
        yield return Route(0, 34.8f, -2.6f, 34.8f, -2.6f, 37.4f);
        yield return Use("Эхо у матраса", direct: true);
        yield return Route(-2.6f, 34.6f);
        yield return Use("Эхо в стекле шкафа", direct: true);
        yield return Route(-2.6f, 36.2f);
        yield return Use("Упавший поднос", keepOpen: true, direct: true);
        Check(M.UI.Panel == "sync" && S.TrySync("tray", Timeline.Tray.Solution) && S.Has("archive_cipher_complete"), "эхо ученика совмещены по подносу: четвёртый символ");
        M.UI.Close();
        yield return Route(-2.6f, 34.8f, 0, 34.8f, 0, 33);
        yield return Wait(0.5f);
        yield return Fight("time_eater_1");
        yield return Use("Приказ о заключении");
        yield return Use("Эхо приказа");
        yield return Use("Подменённый приказ", keepOpen: true);
        Check(!S.Answer(Timeline.Order, (Timeline.Order.correct + 1) % Timeline.Order.answers.Length) && S.Answer(Timeline.Order, Timeline.Order.correct), "подпись Артура поставлена позже");
        M.UI.Close();
        yield return Route(0, 38.4f);
        yield return Use("Ученик часовщика", keepOpen: true, direct: true);
        yield return Say("Приказ подменён");
        Check(S.Has("archive_key_found") && S.Inventory.Count("key_archive") == 1, "ученик отдал ключ архива");
        yield return Use("Элеонора Уорд");
        yield return Door("Архив разрушенных линий", "Archive");
        yield return Shot("13_archive");
        yield return Survey("archive", View(0, 2.9f, 0.8f, 0, 1.2f, 14), View(3, 2.6f, 17.5f, -3, 1f, 8));

        // ---------- Глава IV: архив ----------
        foreach (var news in new[] { "doc_news_dead", "doc_news_fire", "doc_news_dawn" }) yield return Use(ItemDb.Items[news].name);
        yield return Use("Протоколы запуска", keepOpen: true);
        Check(S.Answer(Timeline.Newspapers, Timeline.Newspapers.correct) && S.Has("emergency_protocol_understood"), "остановить машину и вернуть воспоминания — разные действия");
        M.UI.Close();
        yield return Use("Сейф первого запуска", keepOpen: true);
        Check(M.UI.Panel == "cipher", "окно аварийного протокола");
        yield return Shot("13b_cipher");
        Check(!S.EnterCipher(new[] { "Ключ", "Луна", "Песочные часы", "Колокол" }) && S.EnterCipher(Cipher.Code), "код в обратном порядке открывает запись первого запуска");
        CloseDialogs();
        M.UI.Close();
        yield return Use("Последнее воспоминание Эмили", "Сохранить");
        Check(S.Has("emily_memory_preserved") && S.Inventory.Count("memory_emily") == 1, "воспоминание Эмили сохранено");
        yield return Use("Медицинская карта");
        yield return Use("Письма самому себе");
        Check(S.Quests.Completed.Contains("q_archive"), "архив пройден");

        M.ToMenu();
        yield return Wait(0.3f);
        Check(M.Continue(), "продолжение из сохранения");
        yield return Ready();
        // Подтверждённая выводом нить не хранится среди предположений: после загрузки её рисует сам сюжет.
        Check(S.Board.Threads(S.Inventory, S.Flags).Any(t => t.confirmed && BoardNotes.Key(t.a, t.b) == BoardNotes.Key("testimony_hale", "testimony_eleanor")) && S.Board.Seen.Contains("doc_chronology"), "нити доски пережили загрузку");
        Check(M.LoadedLocation == "Archive" && S.Has("apprentice_saved") && S.Has("first_launch_heard") && P.HasAbility("unlock_restore"),
            "сохранение восстанавливает место, решения и способности");

        // ---------- Финал: собор ----------
        yield return Door("Подземный собор", "Cathedral");
        yield return Shot("14_cathedral");
        yield return Survey("cathedral", View(0, 4.5f, 1.2f, 0, 3.5f, 31), View(-9, 3.5f, 20, 4, 2f, 31));
        Check(Of(Interactable.Kind.Final) == null && S.AvailableEndings().Count == 0, "до якорей выбора нет");
        yield return Use("Правая защёлка");
        yield return Use("Элеонора Уорд", keepOpen: true);
        yield return Say("Правый рычаг");
        Check(S.Has("right_lever_identified") && S.Has("eleanor_warned"), "Элеонора предупреждена о правом рычаге");
        yield return Use("Настоящий тормоз");
        Check(!S.Has("true_brake_found"), "левая заслонка закрыта до пробного запуска");
        yield return Route(-5, 22.6f);
        yield return Freeze("trial_gear", 2, Find("Пробный запуск"), "trial_gear_stopped");
        yield return Shot("14b_trial");
        yield return Use("Настоящий тормоз");
        Check(S.Has("true_brake_found"), "найден настоящий тормоз, вышел Первый Артур");
        yield return Wait(0.5f);
        CloseDialogs();
        yield return Shot("15_boss");
        yield return BossFight();
        Check(S.Has("anchor_1_destroyed") && S.Has("anchor_2_destroyed") && S.Has("anchor_3_destroyed") && S.Has("boss_defeated"), "три якоря: остановка, локальная перемотка, Элеонора");
        yield return Wait(1f);
        CloseDialogs();
        M.UI.Open("quests");
        yield return Wait(0.4f);
        yield return Shot("15c_quests_many");
        M.UI.QuestPick("q_workshop");
        Check(M.UI.QuestSelected == "q_workshop", "в длинном списке выбирается любое дело");
        M.UI.QuestsBack();
        yield return Wait(0.5f);
        yield return UseIt(Of(Interactable.Kind.Final), keepOpen: true);
        yield return Shot("16_choice");
        int Pick(string text)
        {
            var index = M.UI.Choices.FindIndex(c => c.label.Contains(text));
            if (index < 0) Fail($"нет варианта «{text}»: {string.Join(" | ", M.UI.Choices.Select(c => c.label))}");
            return index;
        }
        M.UI.Choose(Pick("Оставить записку"));
        yield return Wait(0.1f);
        M.UI.Choose(Pick("колокол"));
        yield return Wait(0.1f);
        Check(M.UI.Choices.Count == 3, "доступны три концовки");
        M.UI.Choose(Pick("Эмили"));
        yield return Wait(0.3f); // сцена концовки пропускается, следом итог
        Check(M.UI.Panel == "ending" && S.Ending == "midnight" && S.Message == "msg_bell", "концовка «Снова полночь», записка оставлена");
        yield return Shot("17_ending");

        M.NewCycle();
        yield return Ready();
        Check(M.LoadedLocation == "Office" && M.UI.Panel == "" && M.UI.CutsceneId == "", "новая ночь начинается в кабинете, без окна перед игрой");
        CloseDialogs();
        Check(S.Cycles == 1 && S.Has("looped") && P.HasAbility("unlock_stop") && S.Inventory.Count("doc_letter") == 0 && !S.Has("apprentice_saved"), "новый круг: способности остались, ночь заново");
        Check(S.Has("street_echo_synchronized") && S.Inventory.Count("doc_chronology") == 1, "записка «Слушай колокол» восстановила хронологию");
        yield return FromDesk("Записка из прошлой ночи");
        Check(S.Inventory.Count("note_inherited") == 1, "записка прошлого Артура лежит на столе");
        M.UI.Open("quests");
        yield return Shot("18_quests_loop");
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

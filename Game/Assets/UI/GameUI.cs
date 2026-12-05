using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

// shortcut: интерфейс на IMGUI без префабов; переходить на UI Toolkit, если понадобится верстка и геймпад.
public partial class GameUI : MonoBehaviour
{
    public string Panel { get; private set; } = "";
    public bool Blocking => Panel != "";
    public readonly List<(string label, Action action)> Choices = new List<(string, Action)>();

    static readonly Color Coal = Hex("111318"), Navy = Hex("172330"), Gold = Hex("E3C27E"), Paper = Hex("EFE2C4"),
        Blue = Hex("5CAFCF"), Wine = Hex("752E35"), Leather = Hex("33241A"), Grey = Hex("68747D");

    readonly List<(string text, float until)> notices = new List<(string, float)>();
    string modalTitle = "", modalBody = "", returnTo = "menu";
    int tab, hours = 12, minutes;
    float echoUntil, width, modalAt;
    Vector2 scroll;
    GUIStyle title, label, small, button;

    static Main M => Main.I;
    static GameState S => Main.I.State;

    static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out var color);
        return color;
    }

    public void Open(string panel)
    {
        Panel = panel;
        scroll = Vector2.zero;
        tab = 0;
        if (panel == "menu") MenuOpened();
        else if (panel == "board") BoardOpened();
        else if (panel == "inventory") InventoryOpened();
        else if (panel == "quests") QuestsOpened();
        else if (panel == "journal") journalAt = Time.unscaledTime;
        else OptionsOpened(panel);
    }

    public void Close() => Panel = "";

    public void Show(string heading, string body, params (string, Action)[] options)
    {
        modalAt = Time.unscaledTime;
        talking = false;
        modalTitle = heading;
        modalBody = body;
        Choices.Clear();
        Choices.AddRange(options);
        if (Choices.Count == 0) Choices.Add(("Закрыть", null));
        Panel = "modal";
        scroll = Vector2.zero;
        look = LookFor(heading);
        picked = 0;
    }

    public void Choose(int index)
    {
        var action = Choices[index].action;
        Close();
        action?.Invoke();
    }

    public void Notify(string text)
    {
        if (notices.Exists(n => n.text == text && n.until > Time.unscaledTime + 3f)) return;
        notices.Add((text, Time.unscaledTime + 5f));
        if (notices.Count > 5) notices.RemoveAt(0);
    }

    public void EchoFlash() => echoUntil = Time.unscaledTime + 6f;

    public void Prologue()
    {
        ForgetPickups(); // находки прошлой ночи не всплывают в новой
        remarkUntil = 0;
        PlayCutscene("wake", () => PlayCutscene("visit", PrologueDone));
    }

    // Артур остаётся у стола с письмом, управление возвращается: читать окно перед первым действием не нужно.
    void PrologueDone()
    {
        StartCoroutine(M.Sounds.ThirteenBells());
        M.Player.SpawnAt(DeskStand, Quaternion.Euler(0, 180, 0), false);
        if (S.Cycles > 0) Notify($"Снова полночь. Ночь {S.Cycles + 1}." + (S.Inherited != "" ? " На столе ещё одна записка вашей рукой." : ""));
        Remark("", "WASD — идти, мышь — смотреть, E — действовать. Все клавиши: Esc, «Управление».");
    }

    public void FirstArthur()
    {
        var lines = new[]
        {
            ("Первый Артур", "У машины стоит человек в вашем пальто. Его часы идут вперёд.\n«Сколько раз ты уже приходил сюда? Десять? Сто? Каждый раз ты думаешь, что отличаешься от меня»."),
            ("Артур", "«Ты забираешь у людей память. Из неё растут твои чудовища»."),
            ("Первый Артур", "«Не я. Мы. Мне нужен один голос. Её последние слова. Ещё одна ночь — и она договорит»."),
            ("Первый Артур", "Он поднимает руку. Три временных якоря вспыхивают вокруг тормоза.\n«Первый откроется на миг. Второй стоит там, где ничего не останется. Третий не откроет никто… кроме неё»."),
        };
        void Say(int i)
        {
            Show(lines[i].Item1, lines[i].Item2, (i + 1 < lines.Length ? "Дальше" : "К бою", i + 1 < lines.Length ? () => Say(i + 1) : (Action)null));
            talking = true;
        }
        Say(0);
    }

    // Разговор: узел данных из Dialogs, варианты фильтруются по флагам.
    public void Dialog(string id)
    {
        var resolved = S.EnterDialog(id);
        if (resolved == null) return;
        var node = Dialogs.Nodes[resolved];
        var options = Dialogs.Options(node, S);
        if (id == "door_knock1" && options.Count == 1)
        {
            Pick(options[0]); // подсказка «Открыть дверь» уже и есть это действие
            return;
        }
        if (options.Count == 0)
        {
            Show(node.speaker, node.text);
            // Показания и снимок — большим окном с картинкой, остальные разговоры идут полосой снизу.
            look = resolved == "hale_first" ? "hale" : resolved == "street_witness" ? "witness" : resolved == "eleanor_photo" ? "eleanor" : "";
            talking = look == "";
            return;
        }
        Show(node.speaker, node.text, options.Select(o => (o.label, (Action)(() => Pick(o)))).ToArray());
        talking = true;
    }

    void Pick(DialogOption o)
    {
        S.ChooseOption(o);
        // Элеонору видно и слышно в сцене; голос за дверью и ладонь тоже показывает сцена. Окон после них нет.
        if (o.flag == "eleanor_met") PlayCutscene("news", () => S.EnterDialog(o.next));
        else if (o.next == "door_answer" || o.next == "door_empty") S.EnterDialog(o.next);
        else if (o.next != "") Dialog(o.next);
        else if (o.action == "rescue_sacrifice" && S.Has("apprentice_saved")) Dialog("apprentice_free");
    }

    bool talking;

    public void MemoryChoice(string id)
    {
        var item = ItemDb.Items[id];
        if (S.Inventory.ActionsFor(id).Count == 0) return;
        void Use(string action) => S.UseMemory(id, action);
        Show(item.name, MemoryText(item), ("Поглотить: усилить часы", () => Use("absorb")), ("Сохранить и взять с собой", () => Use("keep")));
        look = "memory";
    }

    static string MemoryText(Item item)
    {
        var upgrade = item.upgrade != null ? Progression.Find(item.upgrade)?.name : null;
        return item.description + $"\n\nПоглотить: {(upgrade != null ? "улучшение «" + upgrade + "»" : $"+{item.value} фрагментов")} (если оно уже есть — +{item.value} фрагментов). Воспоминание исчезнет."
            + "\nСохранить: воспоминание останется с вами. " + (item.sacrificable ? "Им можно вытащить человека из петли." : "Его не обменять на силу позже, но оно может кое-что изменить в финале.");
    }

    // Финал: голос из машины, записка следующему себе, решение.
    public void EndingChoice()
    {
        var available = S.AvailableEndings();
        if (available.Count == 0)
        {
            Show("Настоящий тормоз", "Пока якоря держат машину, тормоз не сдвинуть.");
            return;
        }
        if (S.Has("ending_chosen")) return;
        var drawing = S.Inventory.Count("emily_drawing") > 0 || S.Inventory.Fate("memory_emily") == "keep";
        Show("Тринадцатый удар", "Машина затихает. Из неё звучит детский голос:\n«Папа, я оставила тебе кое-что на столе. Ты обещал посмотреть, когда вернёшься…»\n\nПервый Артур: «Дай ей договорить».\n\nНастоящий тормоз рядом с вами. С другой стороны Элеонора зовёт вас: она больше не может удерживать заслонку."
            + (drawing ? "\n\nВы знаете, что она оставила. Рисунок. Он у вас." : ""),
            ("Оставить записку следующему себе", MessageChoice), ("Решать без записки", FinalDecision));
    }

    void MessageChoice()
    {
        var options = Inheritance.Messages.Select(m => ($"{m.text}", (Action)(() => { S.LeaveMessage(m.id); FinalDecision(); }))).ToList();
        options.Add(("Не оставлять записки", FinalDecision));
        Show("Записка следующему Артуру", "Перед тринадцатым ударом можно оставить на столе одну записку. Если ночь повторится, следующий Артур найдёт её рядом с первым письмом.\n\n"
            + string.Join("\n", Inheritance.Messages.Select(m => "• " + m.text + " — " + m.effect)), options.ToArray());
    }

    void FinalDecision()
    {
        var available = S.AvailableEndings();
        var body = "Тормоз, протокол или голос дочери.";
        if (!available.Contains("last_sacrifice"))
            body += "\n\nАварийный протокол вы не поняли до конца: в архиве три газеты с одной датой расскажут, чем остановка машины отличается от возвращения воспоминаний.";
        var verbs = new Dictionary<string, string>
        {
            ["dawn"] = "Потянуть настоящий тормоз и вытащить Элеонору", ["last_sacrifice"] = "Открыть аварийный протокол: вернуть память городу ценой себя",
            ["midnight"] = "Дать Эмили договорить",
        };
        Show("Последний выбор", body, available.Select(id => (verbs[id], (Action)(() =>
        {
            if (!S.ChooseEnding(id)) return;
            PlayCutscene("end_" + id, () => Open("ending"));
        }))).ToArray());
    }

    public bool TryClock(int h, int m)
    {
        if (h != 11 || m != 45) return false;
        Close();
        S.SetFlag("clock_puzzle_solved");
        Notify("Замок щёлкнул. Проход открыт.");
        return true;
    }

    void Update()
    {
        if (M.PlayerObject == null) return;
        UpdateDebug();
        PollCutscenes();
        UpdateGuides();
        if (Panel == "cutscene")
        {
            UpdateCutscene();
            return;
        }
        // Экраны настроек сами обрабатывают Esc: иначе то же нажатие тут же закрыло бы паузу.
        var options = OptionsOpen;
        UpdateMenu();
        if (Panel == "death")
        {
            UpdateExpired(); // Esc здесь не открывает паузу: итог цикла закрывает только кнопка
            return;
        }
        if (options || OptionsOpen || Departing || Revealed || !M.Playing || M.Busy || Panel == "death" || Panel == "ending" || Panel == "menu") return;
        if (Panel == "board")
        {
            UpdateBoard(); // Esc закрывает окна и доску, паузу тем же нажатием не открывает
            return;
        }
        if (Panel == "inventory")
        {
            UpdateInventory(); // сама закрывается по Esc и Tab, поэтому то же нажатие не откроет паузу
            return;
        }
        if (Panel == "quests")
        {
            UpdateQuests(); // так же: Esc и K закрывают только журнал
            return;
        }
        if (OpenDossier()) return;
        if (Panel == "doc" || Panel == "desk")
        {
            // Esc и Enter закрывают только это окно: паузу и инвентарь поверх него не открываем.
            if (Panel == "doc" && Input.GetKeyDown(KeyCode.Space)) Unfold();
            else if (Panel == "doc" && (Controls.Down("pause") || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) CloseDocument();
            else if (Panel == "desk" && Controls.Down("pause")) Close();
            return;
        }
        if (Panel == "modal")
        {
            UpdateModal();
            if (Panel != "modal") return;
        }
        if (Panel == "pause") UpdatePause();
        else if (Panel == "upgrades") UpdateUpgrades();
        else if (Panel == "sync") UpdateSync();
        if (Controls.Down("pause"))
        {
            if (Panel == "") Open("pause");
            else Close();
        }
        else if (Controls.Down("inventory")) Toggle("inventory");
        else if (Controls.Down("journal")) Toggle("journal");
        else if (Controls.Down("quest_log")) Toggle("quests");
        UpdateAim();
    }

    void Toggle(string panel)
    {
        if (Panel == panel) Close();
        else if (Panel == "") Open(panel);
    }

    void LateUpdate()
    {
        if (M.PlayerObject == null) return;
        // «E» на листе закрывает его здесь, после всех Update: иначе то же нажатие открыло бы лист снова.
        if (Panel == "doc" && Time.unscaledTime - leafAt > 0.25f && Controls.Down("interact")) CloseDocument();
        else if (Panel == "desk") UpdateDesk();
        else if (Panel == "modal" && talking && Choices.Count == 1 && Time.unscaledTime - modalAt > 0.25f && Controls.Down("interact")) Choose(0);
        if (Panel != "cutscene") EndCutscene(false); // сцену перебило другое окно
        var playing = M.Playing && Panel == "" && !S.Dead && !M.Busy;
        M.Player.SetControlsEnabled(playing);
        Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !playing;
        Time.timeScale = M.Playing && Panel != "" && Panel != "cutscene" && !ExpiredWorldRuns ? 0f : 1f;
    }

    void OnGUI()
    {
        if (M.PlayerObject == null)
        {
            GUI.Label(new Rect(20, 20, 900, 60), "Нет персонажа: откройте сцену Assets/World/Locations/Main.unity.");
            return;
        }
        Styles();
        Animate();
        var scale = Screen.height / 720f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        width = Screen.width / scale;
        Overlays();
        if (M.Playing && Panel == "")
        {
            DrawGuides();
            Hud();
            DrawPickups();
        }
        var scaled = GUI.matrix;
        DrawMenuLayer();
        GUI.matrix = scaled;

        switch (Panel)
        {
            case "pause": if (!Revealed) DrawPause(); break; // настройки ещё растворяются
            case "modal": Modal(); break;
            case "inventory": DrawInventory(); break;
            case "journal": DrawJournal(); break;
            case "doc": DrawDocument(); break;
            case "desk": DrawDesk(); break;
            case "quests": DrawQuests(); break;
            case "board": DrawBoard(); break;
            case "upgrades": DrawUpgrades(); break;
            case "clock": ClockPanel(); break;
            case "death": DrawExpired(); break;
            case "ending": EndingScreen(); break;
            case "debug": DebugPanel(); break;
            case "sync": SyncPanel(); break;
            case "question": QuestionPanel(); break;
            case "cipher": CipherPanel(); break;
            case "cutscene": DrawCutscene(); break;
        }
        DrawRemark();
        // Поверх больших окон уведомления не рисуем: они закрывают кнопки.
        if (Panel != "board" && Panel != "inventory" && Panel != "quests" && Panel != "journal" && Panel != "doc" && Panel != "desk" && Panel != "upgrades" && Panel != "debug" && Panel != "cutscene" && !InMainMenu) DrawNotices();
        DrawCurtain();
    }

    void Modal()
    {
        if (talking) DrawTalk();
        else DrawModal();
    }

    static string FateName(string fate) =>
        fate == "absorb" ? "поглощено" : fate == "restore" ? "восстановлено" : fate == "sacrifice" ? "пожертвовано" : "сохранено";
}

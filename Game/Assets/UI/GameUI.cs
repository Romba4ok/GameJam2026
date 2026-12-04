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
        PlayCutscene("wake", () => PlayCutscene("visit", PrologueWindow));
    }

    void PrologueWindow()
    {
        StartCoroutine(M.Sounds.ThirteenBells());
        var looped = S.Cycles > 0;
        Show(looped ? $"Снова полночь. Ночь {S.Cycles + 1}" : "Пролог. Второй стук",
            (looped
                ? "Дождь. Тринадцать ударов. Вы снова просыпаетесь за столом. Часы идут назад, на столе письмо вашей рукой" + (S.Inherited != "" ? " — и ещё одна записка, которую вы оставили себе." : ".")
                : "Дождь. Тиканье часов. Вы просыпаетесь за рабочим столом. Последнее, что вы помните, — как закрыли дело о пропавшем ребёнке.\n\nЭлеонора принесла письмо, написанное вашей рукой. Подойдите к столу и посмотрите, что на нём лежит.")
            + "\n\nWASD — идти, мышь — смотреть, E — взаимодействовать, T — эхо прошлого.\nПолный список клавиш: Esc, «Управление».");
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
        void Say(int i) => Show(lines[i].Item1, lines[i].Item2,
            (i + 1 < lines.Length ? "Дальше" : "К бою", i + 1 < lines.Length ? () => Say(i + 1) : (Action)null));
        Say(0);
    }

    // Разговор: узел данных из Dialogs, варианты фильтруются по флагам.
    public void Dialog(string id)
    {
        var resolved = S.EnterDialog(id);
        if (resolved == null) return;
        var node = Dialogs.Nodes[resolved];
        var options = Dialogs.Options(node, S);
        if (options.Count == 0)
        {
            Show(node.speaker, node.text);
            talking = true;
            return;
        }
        Show(node.speaker, node.text, options.Select(o => (o.label, (Action)(() =>
        {
            S.ChooseOption(o);
            if (o.next != "") Dialog(o.next);
            else if (o.action == "rescue_sacrifice" && S.Has("apprentice_saved")) Dialog("apprentice_free");
        }))).ToArray());
        talking = true;
    }

    // Разговор: полоса внизу экрана, мир виден. Enter продолжает, цифры выбирают ответ.
    bool talking;

    void UpdateTalk()
    {
        if (Choices.Count == 1 && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) Choose(0);
        else
            for (var i = 0; i < Choices.Count && i < 9; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    Choose(i);
                    break;
                }
    }

    void DrawTalk()
    {
        var w = Mathf.Min(1000f, width - 40);
        var text = label.CalcHeight(new GUIContent(modalBody), w - 60);
        var many = Choices.Count > 1;
        var h = Mathf.Min(620f, 76 + text + (many ? Choices.Count * 48 : 40));
        var rect = new Rect(width / 2 - w / 2, 706 - h, w, h);
        Frame(rect, Navy);
        GUI.Label(new Rect(rect.x, rect.y + 8, w, 36), modalTitle, title);
        GUILayout.BeginArea(new Rect(rect.x + 30, rect.y + 56, w - 60, h - 66));
        scroll = GUILayout.BeginScrollView(scroll);
        GUILayout.Label(modalBody, label);
        GUILayout.EndScrollView();
        if (many)
        {
            for (var i = 0; i < Choices.Count; i++)
                if (Button($"{i + 1}. {Choices[i].label}"))
                {
                    Choose(i);
                    break;
                }
        }
        else if (Button("Enter — " + (Choices[0].label == "Закрыть" ? "закрыть" : Choices[0].label.ToLower()))) Choose(0);
        GUILayout.EndArea();
    }

    public void MemoryChoice(string id)
    {
        var item = ItemDb.Items[id];
        if (S.Inventory.ActionsFor(id).Count == 0) return;
        void Use(string action) => S.UseMemory(id, action);
        Show(item.name, MemoryText(item), ("Поглотить: усилить часы", () => Use("absorb")), ("Сохранить и взять с собой", () => Use("keep")));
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
            if (id == "midnight") StartCoroutine(M.Sounds.ThirteenBells());
            Open("ending");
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
            if (Panel == "doc" && (Controls.Down("pause") || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) CloseDocument();
            else if (Panel == "desk" && Controls.Down("pause")) Close();
            return;
        }
        if (Panel == "modal" && talking)
        {
            UpdateTalk();
            if (Panel != "modal") return;
        }
        if (Panel == "pause") UpdatePause();
        else if (Panel == "upgrades") UpdateUpgrades();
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
        // Поверх больших окон уведомления не рисуем: они закрывают кнопки.
        if (Panel != "board" && Panel != "inventory" && Panel != "quests" && Panel != "journal" && Panel != "doc" && Panel != "desk" && Panel != "upgrades" && Panel != "debug" && Panel != "cutscene" && !InMainMenu) DrawNotices();
        DrawCurtain();
    }

    void Modal()
    {
        if (talking)
        {
            DrawTalk();
            return;
        }
        Window(modalTitle, Navy, 720, 520, () =>
        {
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label(modalBody, label);
            GUILayout.EndScrollView();
            for (var i = 0; i < Choices.Count; i++)
                if (Button(Choices[i].label))
                {
                    Choose(i);
                    break;
                }
        });
        // Окно с одной кнопкой «Закрыть» закрывается и щелчком мимо.
        if (Panel == "modal" && Choices.Count == 1 && Choices[0].label == "Закрыть" && ClickedOutside(new Rect(width / 2 - 360, 100, 720, 520), modalAt)) Close();
    }

    static string FateName(string fate) =>
        fate == "absorb" ? "поглощено" : fate == "restore" ? "восстановлено" : fate == "sacrifice" ? "пожертвовано" : "сохранено";

    void ClockPanel()
    {
        Window("Часовой замок", Navy, 520, 340, () =>
        {
            GUILayout.Label($"{hours:00}:{minutes:00}", title);
            GUILayout.BeginHorizontal();
            if (Button("Часы −")) hours = (hours + 22) % 12 + 1;
            if (Button("Часы +")) hours = hours % 12 + 1;
            if (Button("Минуты −")) minutes = (minutes + 45) % 60;
            if (Button("Минуты +")) minutes = (minutes + 15) % 60;
            GUILayout.EndHorizontal();
            GUILayout.Space(14);
            if (Button("Повернуть механизм") && !TryClock(hours, minutes)) Notify("Стрелки вернулись назад. Где-то здесь есть подсказка.");
            if (Button("Отойти")) Close();
        });
    }

    void EndingScreen()
    {
        Fill(new Rect(0, 0, width, 720), S.Ending == "dawn" ? Hex("5A4630") : Coal);
        var ending = Endings.All.GetValueOrDefault(S.Ending) ?? new[] { "Конец", "" };
        GUI.Label(new Rect(0, 110, width, 50), ending[0], title);
        GUI.Label(new Rect(width / 2 - 360, 200, 720, 330), Endings.Epilogue(S.Ending, S.Flags, S.Inventory), label);
        var again = S.Ending == "midnight";
        Sprite("rule", new Rect(width / 2 - 220, 190, 440, 12), Color.white);
        if (GUI.Button(new Rect(width / 2 - 160, 540, 320, 48), again ? "Проснуться" : "В главное меню", button))
        {
            if (again) M.NewCycle();
            else
            {
                M.Playing = false;
                SaveSystem.Erase();
                Open("menu");
            }
        }
    }
}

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
    readonly HashSet<string> selected = new HashSet<string>();
    string modalTitle = "", modalBody = "", boardMessage = "", returnTo = "menu";
    int tab, hours = 12, minutes, lostFragments;
    float echoUntil, width;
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
        boardMessage = "";
        selected.Clear();
        if (panel == "menu") MenuOpened();
        else if (panel == "inventory") InventoryOpened();
        else if (panel == "quests") QuestsOpened();
        else OptionsOpened(panel);
    }

    public void Close() => Panel = "";

    public void Show(string heading, string body, params (string, Action)[] options)
    {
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
        StartCoroutine(M.Sounds.ThirteenBells());
        var looped = S.Cycles > 0;
        Show(looped ? $"Снова полночь. Ночь {S.Cycles + 1}" : "Пролог. Второй стук",
            (looped
                ? "Дождь. Тринадцать ударов. Вы снова просыпаетесь за столом. Часы идут назад, на столе письмо вашей рукой" + (S.Inherited != "" ? " — и ещё одна записка, которую вы оставили себе." : ".")
                : "Дождь. Тиканье часов. Вы просыпаетесь за рабочим столом. Последнее, что вы помните, — как закрыли дело о пропавшем ребёнке.\n\nКарманные часы на столе идут назад. Рядом письмо, написанное вашей рукой.")
            + "\n\nWASD — идти, мышь — смотреть, E — взаимодействовать, T — эхо прошлого.\nПолный список клавиш: Esc, «Управление».");
    }

    public void Death(int lost)
    {
        lostFragments = lost;
        Open("death");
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
            return;
        }
        Show(node.speaker, node.text, options.Select(o => (o.label, (Action)(() =>
        {
            S.ChooseOption(o);
            if (o.next != "") Dialog(o.next);
            else if (o.action == "rescue_sacrifice" && S.Has("apprentice_saved")) Dialog("apprentice_free");
        }))).ToArray());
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
        // Экраны настроек сами обрабатывают Esc: иначе то же нажатие тут же закрыло бы паузу.
        var options = OptionsOpen;
        UpdateMenu();
        if (options || OptionsOpen || Departing || Revealed || !M.Playing || M.Busy || Panel == "death" || Panel == "ending" || Panel == "menu") return;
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
        var playing = M.Playing && Panel == "" && !S.Dead && !M.Busy;
        M.Player.SetControlsEnabled(playing);
        Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !playing;
        Time.timeScale = M.Playing && Panel != "" && Panel != "death" ? 0f : 1f;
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
        if (M.Playing && Panel != "death" && Panel != "ending" && Panel != "inventory" && Panel != "quests") Hud();
        var scaled = GUI.matrix;
        DrawMenuLayer();
        GUI.matrix = scaled;

        switch (Panel)
        {
            case "pause": if (!Revealed) Pause(); break; // настройки ещё растворяются
            case "modal": Modal(); break;
            case "inventory": DrawInventory(); break;
            case "journal": Journal(); break;
            case "quests": DrawQuests(); break;
            case "board": Board(); break;
            case "upgrades": UpgradePanel(); break;
            case "clock": ClockPanel(); break;
            case "death": DeathScreen(); break;
            case "ending": EndingScreen(); break;
            case "debug": DebugPanel(); break;
            case "sync": SyncPanel(); break;
            case "question": QuestionPanel(); break;
            case "cipher": CipherPanel(); break;
        }
        // Поверх больших окон уведомления не рисуем: они закрывают кнопки.
        if (Panel != "board" && Panel != "inventory" && Panel != "quests" && Panel != "journal" && Panel != "upgrades" && Panel != "debug" && !InMainMenu) DrawNotices();
        DrawCurtain();
    }

    void Pause()
    {
        Window("Пауза", Navy, 440, 380, () =>
        {
            if (Button("Продолжить")) Close();
            if (Button("Сохранить")) { M.Save(); Notify("Сохранено."); }
            if (Button("Настройки")) { returnTo = "pause"; Open("settings"); }
            if (Button("Управление")) { returnTo = "pause"; Open("controls"); }
            if (Button("В главное меню")) M.ToMenu();
        });
    }

    void Modal()
    {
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
    }

    void Journal()
    {
        Window("Журнал расследования", Leather, 900, 600, () =>
        {
            tab = GUILayout.Toolbar(tab, new[] { "Документы", "Улики", "Свидетели", "Хронология", "Воспоминания", "Достижения" }, button);
            scroll = GUILayout.BeginScrollView(scroll);
            if (tab == 3) Chronology();
            else if (tab == 5)
            {
                foreach (var a in Achievements.All)
                    GUILayout.Label((S.Unlocked.Contains(a.flag) ? "★ " : "☆ ") + $"<b>{a.title}</b> — {a.description}", label);
            }
            else if (tab == 4)
            {
                foreach (var fate in S.Inventory.Fates)
                    GUILayout.Label($"{ItemDb.Items.GetValueOrDefault(fate.Key)?.name ?? fate.Key}: {FateName(fate.Value)}", label);
            }
            else
            {
                foreach (var id in S.Inventory.Items.Keys)
                {
                    var item = ItemDb.Items[id];
                    var show = tab == 0 ? item.type == "document" : tab == 2 ? id.StartsWith("testimony_") : item.type == "evidence";
                    if (show) GUILayout.Label($"<b>{item.name}</b>\n{item.description}\n", label);
                }
            }
            GUILayout.EndScrollView();
            if (tab == 3) ChronologyButtons();
            if (Button("Закрыть (J)")) Close();
        });
    }

    static string FateName(string fate) =>
        fate == "absorb" ? "поглощено" : fate == "restore" ? "восстановлено" : fate == "sacrifice" ? "пожертвовано" : "сохранено";

    // Доска в кабинете показывает то же, что вкладка «Хронология» журнала.
    void Board()
    {
        Window("Доска расследования", Hex("4A3524"), 900, 620, () =>
        {
            scroll = GUILayout.BeginScrollView(scroll);
            Chronology();
            GUILayout.EndScrollView();
            ChronologyButtons();
            if (Button("Закрыть")) Close();
        });
    }

    void UpgradePanel()
    {
        Window($"Механизм часов · фрагментов: {S.Inventory.Count("fragment")}", Navy, 960, 560, () =>
        {
            GUILayout.BeginHorizontal();
            foreach (var branch in new[] { "Прошлое", "Настоящее", "Будущее" })
            {
                GUILayout.BeginVertical(GUILayout.Width(298));
                GUILayout.Label(branch, title);
                foreach (var u in Progression.All.Where(u => u.branch == branch))
                {
                    var owned = S.Progression.Upgrades.Contains(u.id);
                    GUI.enabled = !owned && S.Progression.CanBuy(u.id, S.Inventory);
                    if (Button(owned ? "✔ " + u.name : $"{u.name} — {u.cost}") && !S.Buy(u.id)) Notify("Улучшение не поддерживается персонажем.");
                    GUI.enabled = true;
                }
                GUILayout.EndVertical();
            }
            GUILayout.EndHorizontal();
            GUILayout.FlexibleSpace();
            if (Button("Закрыть")) Close();
        });
    }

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

    void DeathScreen()
    {
        Fill(new Rect(0, 0, width, 720), Color.black);
        Dial(new Vector2(width / 2, 260), 280, -Time.unscaledTime * 240f, 1f);
        Vignette(Blood, 0.5f);
        GUI.Label(new Rect(0, 420, width, 50), "Временная линия утрачена", title);
        Text(new Rect(width / 2 - 220, 480, 440, 40), $"Цикл {S.Cycles + 1}. Потеряно фрагментов: {lostFragments}.", number, 1);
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

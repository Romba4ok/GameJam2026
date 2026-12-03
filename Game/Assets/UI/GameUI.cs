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
    string modalTitle = "", modalBody = "", boardMessage = "", returnTo = "menu", inspect = "";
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
        inspect = "";
        boardMessage = "";
        selected.Clear();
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
        Show("Пролог. Письмо самому себе",
            "Дождь. Тиканье часов. Тринадцать ударов колокола.\n\nВы просыпаетесь за рабочим столом в собственном кабинете. Вы не помните, как здесь уснули. И почти ничего до этого.\n\nWASD — идти, мышь — смотреть, E — взаимодействовать, T — эхо прошлого.\nПолный список клавиш: Esc, «Управление».");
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
            ("Первый Артур", "«Сколько раз ты уже приходил сюда? Десять? Сто? Каждый раз ты думаешь, что отличаешься от меня»."),
            ("Артур", "«Я видел, что ты сделал с этими людьми»."),
            ("Первый Артур", "«Не я. Мы»."),
            ("Артур", "«Это должно закончиться»."),
            ("Первый Артур", "«Ты говоришь это каждый раз. А потом вспоминаешь её лицо»."),
        };
        void Say(int i) => Show(lines[i].Item1, lines[i].Item2,
            (i + 1 < lines.Length ? "Дальше" : "К бою", i + 1 < lines.Length ? () => Say(i + 1) : (Action)null));
        Say(0);
    }

    public void MemoryChoice(string id)
    {
        var item = ItemDb.Items[id];
        if (S.Inventory.ActionsFor(id).Count == 0) return;
        void Use(string action) => S.UseMemory(id, action);
        Show(item.name,
            item.description + $"\n\nПоглотить: +{item.value} фрагментов для улучшений, воспоминание исчезнет.\nВосстановить: новая улика, воспоминание исчезнет.\nСохранить: решить позже в инвентаре (Tab).\n\nЭто влияет на доступные концовки.",
            ("Поглотить", () => Use("absorb")), ("Восстановить", () => Use("restore")), ("Сохранить", () => Use("keep")));
    }

    public void WitnessChoice(Interactable witness)
    {
        var value = ItemDb.Items["memory_lullaby"].value;
        Show(witness.title,
            witness.text + $"\n\nЧтобы вытащить его из петли, нужна «Колыбельная».\n• Пожертвовать: свидетель спасён и даст показания. Фрагментов вы не получите.\n• Поглотить: +{value} фрагментов, но спасти его будет уже нельзя, и один из путей к хорошему финалу закроется.\n• Сохранить: пройти дальше и вернуться позже.",
            ("Пожертвовать воспоминанием", () =>
            {
                if (S.ResolveWitness("sacrifice"))
                    Show("Свидетель", ItemDb.Items["testimony_witness"].description);
            }),
            ("Поглотить ради силы", () =>
            {
                if (S.ResolveWitness("absorb")) S.SetFlag("witness_lost");
            }),
            ("Сохранить и вернуться позже", () => S.ResolveWitness("keep")));
    }

    public void EndingChoice()
    {
        var available = S.AvailableEndings();
        if (available.Count == 0)
        {
            Show("Механизм", "Пока Первый Артур стоит между вами и механизмом, выбора нет.");
            return;
        }
        var body = "Стрелки замерли. Механизм ждёт.";
        if (!available.Contains("redemption")) body += "\n\n«Искупление» недоступно: нужны раскрытое алиби, спасённый свидетель и доказательства вашей вины.";
        if (!available.Contains("last_sacrifice")) body += "\n«Последняя жертва» недоступна: нужны спасённый свидетель и восстановленные воспоминания часовщика и Эмили.";
        var verbs = new Dictionary<string, string>
        {
            ["redemption"] = "Уничтожить механизм", ["last_sacrifice"] = "Пожертвовать собой",
            ["time_lord"] = "Поглотить силу Первого Артура", ["midnight"] = "Вернуть дочь ещё раз",
        };
        Show("Тринадцатый час", body, available.Select(id => (verbs[id], (Action)(() =>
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
        if (!M.Playing || M.Busy || Panel == "death" || Panel == "ending" || Panel == "menu") return;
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
        if (M.Playing && Panel != "death" && Panel != "ending") Hud();

        switch (Panel)
        {
            case "menu": Menu(); break;
            case "settings": Settings(); break;
            case "controls": ControlsPanel(); break;
            case "pause": Pause(); break;
            case "modal": Modal(); break;
            case "inventory": InventoryPanel(); break;
            case "journal": Journal(); break;
            case "quests": QuestPanel(); break;
            case "board": Board(); break;
            case "upgrades": UpgradePanel(); break;
            case "clock": ClockPanel(); break;
            case "death": DeathScreen(); break;
            case "ending": EndingScreen(); break;
            case "debug": DebugPanel(); break;
        }
        // Поверх больших окон уведомления не рисуем: они закрывают кнопки.
        if (Panel != "board" && Panel != "inventory" && Panel != "journal" && Panel != "upgrades" && Panel != "debug") DrawNotices();
    }

    // Главное меню: название и кнопки в левой трети, справа видна ночная улица.
    void Menu()
    {
        Fill(new Rect(0, 0, width, 720), new Color(0.02f, 0.025f, 0.04f, 0.28f));
        Dial(new Vector2(width - 210, 210), 250, Time.unscaledTime * 6f, 0.32f);
        Spoke(new Vector2(width - 210, 210), Time.unscaledTime * 72f, 8, 108, 3, Alpha(Gold, 0.3f));
        Frame(new Rect(52, 58, 420, 604), Navy);
        GUI.Label(new Rect(52, 92, 420, 56), "ТРИНАДЦАТЫЙ", title);
        GUI.Label(new Rect(52, 134, 420, 56), "ЧАС", title);
        Sprite("rule", new Rect(92, 196, 340, 12), Color.white);
        Text(new Rect(52, 214, 420, 22), "The Thirteenth Hour · Лондон, 1897", microCentre, 0.85f);
        GUILayout.BeginArea(new Rect(92, 268, 340, 330));
        if (Button("Новая игра")) M.NewGame();
        GUILayout.Space(4);
        GUI.enabled = File.Exists(SaveSystem.DefaultPath);
        if (Button("Продолжить") && !M.Continue()) Show("Сохранение", "Сохранение повреждено или другой версии. Начните новую игру.", ("Назад", () => Open("menu")));
        GUI.enabled = true;
        GUILayout.Space(4);
        if (Button("Настройки")) { returnTo = "menu"; Open("settings"); }
        GUILayout.Space(4);
        if (Button("Управление")) { returnTo = "menu"; Open("controls"); }
        GUILayout.Space(4);
        if (Button("Выход")) Application.Quit();
        GUILayout.EndArea();
        Text(new Rect(52, 616, 420, 22), "Дождь не прекращается.", microCentre, 0.7f);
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

    void Settings()
    {
        Window("Настройки", Navy, 520, 400, () =>
        {
            var sounds = M.Sounds;
            float master = sounds.Master, music = sounds.Music, effects = sounds.Effects;
            GUILayout.Label("Общая громкость", label);
            Slider(ref master);
            GUILayout.Label("Музыка", label);
            Slider(ref music);
            GUILayout.Label("Эффекты и окружение", label);
            Slider(ref effects);
            if (GUI.changed)
            {
                sounds.Master = master;
                sounds.Music = music;
                sounds.Effects = effects;
            }
            GUILayout.Space(8);
            if (Button(Atmosphere.LowQuality ? "Графика: простая (без постобработки и теней)" : "Графика: полная")) Atmosphere.LowQuality = !Atmosphere.LowQuality;
            if (Button("Назад")) Open(returnTo);
        });
    }

    void ControlsPanel()
    {
        Window("Управление", Navy, 720, 420, () =>
        {
            GUILayout.Label(Controls.Help, label);
            if (Button("Назад")) Open(returnTo);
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

    void InventoryPanel()
    {
        var types = new[] { "memory", "document", "key", "evidence", "magic" };
        Window("Записная книжка детектива", Leather, 900, 600, () =>
        {
            tab = GUILayout.Toolbar(tab, new[] { "Воспоминания", "Документы", "Ключи", "Улики", "Магические" }, button);
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(330));
            foreach (var pair in S.Inventory.Items.Where(p => ItemDb.Items[p.Key].type == types[tab]).ToList())
                if (Button($"◆ {ItemDb.Items[pair.Key].name} × {pair.Value}")) inspect = pair.Key;
            GUILayout.EndVertical();
            GUILayout.BeginVertical();
            if (S.Inventory.Count(inspect) > 0 && ItemDb.Items[inspect].type == types[tab])
            {
                var item = ItemDb.Items[inspect];
                GUILayout.Label(item.name, title);
                GUILayout.Label(item.unique ? "Редкость: уникальное" : item.stack ? "Редкость: обычное" : "Редкость: сюжетное", small);
                GUILayout.Label(item.description, label);
                if (S.Inventory.ActionsFor(inspect).Count > 0 && Button("Действия с воспоминанием")) MemoryChoice(inspect);
                if (item.sacrificable) GUILayout.Label("Судьбу этого воспоминания можно решить только у человека в петле.", small);
            }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.FlexibleSpace();
            if (Button("Закрыть (Tab)")) Close();
        });
    }

    void Journal()
    {
        Window("Журнал расследования", Leather, 900, 600, () =>
        {
            tab = GUILayout.Toolbar(tab, new[] { "Документы", "Улики", "Свидетели", "Хронология", "Воспоминания" }, button);
            scroll = GUILayout.BeginScrollView(scroll);
            if (tab == 3)
            {
                foreach (var q in Quests.All.Where(q => S.Quests.Completed.Contains(q.id))) GUILayout.Label("✔ " + q.name, label);
                foreach (var c in Investigation.All.Where(c => S.Has(c.flag))) GUILayout.Label("Вывод: " + c.title, label);
                GUILayout.Label("Пройдено временных циклов: " + S.Cycles, label);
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
            if (Button("Закрыть (J)")) Close();
        });
    }

    static string FateName(string fate) =>
        fate == "absorb" ? "поглощено" : fate == "restore" ? "восстановлено" : fate == "sacrifice" ? "пожертвовано" : "сохранено";

    void QuestPanel()
    {
        Window("Дела", Leather, 760, 560, () =>
        {
            scroll = GUILayout.BeginScrollView(scroll);
            var current = S.Quests.Current();
            if (current != null) GUILayout.Label($"<b>▶ {current.name}</b>\n{current.description}\nЦель: {S.Quests.Objective(S.Flags)}\nНаграда: {current.reward} фрагм.\n", label);
            foreach (var q in Quests.All.Where(q => S.Quests.Completed.Contains(q.id))) GUILayout.Label("✔ " + q.name, label);
            GUILayout.EndScrollView();
            if (Button("Закрыть (K)")) Close();
        });
    }

    void Board()
    {
        Window("Доска расследования", Hex("4A3524"), 900, 620, () =>
        {
            GUILayout.Label("Выберите улики, которые складываются в один вывод.", label);
            scroll = GUILayout.BeginScrollView(scroll);
            foreach (var id in S.Inventory.Items.Keys.Where(k => ItemDb.Items[k].type == "evidence" || ItemDb.Items[k].type == "document"))
            {
                var on = selected.Contains(id);
                if (Button((on ? "■ " : "□ ") + ItemDb.Items[id].name))
                {
                    if (on) selected.Remove(id);
                    else selected.Add(id);
                }
            }
            GUILayout.EndScrollView();
            foreach (var c in Investigation.All.Where(c => S.Has(c.flag))) GUILayout.Label("✔ " + c.title, small);
            GUILayout.Label(boardMessage, label);
            GUILayout.BeginHorizontal();
            if (Button("Сделать вывод"))
            {
                var result = S.Conclude(selected.ToList());
                boardMessage = (result.ok ? "Вывод: " : "") + result.message;
                if (result.ok) selected.Clear();
            }
            if (Button("Закрыть")) Close();
            GUILayout.EndHorizontal();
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
        Fill(new Rect(0, 0, width, 720), S.Ending == "redemption" ? Hex("5A4630") : Coal);
        var ending = Endings.All.GetValueOrDefault(S.Ending) ?? new[] { "Конец", "" };
        GUI.Label(new Rect(0, 130, width, 50), ending[0], title);
        GUI.Label(new Rect(width / 2 - 340, 220, 680, 280), ending[1], label);
        var again = S.Ending == "midnight";
        Sprite("rule", new Rect(width / 2 - 220, 190, 440, 12), Color.white);
        if (GUI.Button(new Rect(width / 2 - 160, 540, 320, 48), again ? "Проснуться" : "В главное меню", button))
        {
            if (again) M.NewGame(true);
            else
            {
                M.Playing = false;
                SaveSystem.Erase();
                Open("menu");
            }
        }
    }
}

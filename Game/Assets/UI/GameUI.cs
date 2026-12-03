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
        notices.Add((text, Time.unscaledTime + 5f));
        if (notices.Count > 5) notices.RemoveAt(0);
    }

    public void EchoFlash() => echoUntil = Time.unscaledTime + 6f;

    public void Prologue()
    {
        StartCoroutine(M.Sounds.ThirteenBells());
        Show("Пролог. Письмо самому себе",
            "Дождь. Тиканье часов. Тринадцать ударов колокола.\n\nВы просыпаетесь за рабочим столом в собственном кабинете. Вы не помните, как здесь уснули. И почти ничего до этого.\n\nWASD — идти, мышь — смотреть, E — взаимодействовать, T — эхо прошлого.");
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
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (Panel == "") Open("pause");
            else Close();
        }
        else if (Input.GetKeyDown(KeyCode.Tab)) Toggle("inventory");
        else if (Input.GetKeyDown(KeyCode.J)) Toggle("journal");
        else if (Input.GetKeyDown(KeyCode.K)) Toggle("quests");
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

    void Styles()
    {
        if (label != null) return;
        label = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };
        label.normal.textColor = Paper;
        small = new GUIStyle(label) { fontSize = 15 };
        title = new GUIStyle(label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        title.normal.textColor = Gold;
        button = new GUIStyle(GUI.skin.button) { fontSize = 17, wordWrap = true, padding = new RectOffset(12, 12, 8, 8) };
    }

    static void Fill(Rect rect, Color color)
    {
        var old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }

    static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

    void OnGUI()
    {
        if (M.PlayerObject == null)
        {
            GUI.Label(new Rect(20, 20, 900, 60), "Нет персонажа: откройте сцену Assets/Tests/Story/Sandbox.");
            return;
        }
        Styles();
        var scale = Screen.height / 720f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        width = Screen.width / scale;
        if (M.TimeStopped) Fill(new Rect(0, 0, width, 720), Alpha(Blue, 0.12f));
        if (Time.unscaledTime < echoUntil) Fill(new Rect(0, 0, width, 720), Alpha(Blue, 0.25f));
        if (M.Playing && Panel != "death" && Panel != "ending") Hud();

        switch (Panel)
        {
            case "menu": Menu(); break;
            case "settings": Settings(); break;
            case "controls": Controls(); break;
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

    void Hud()
    {
        var stats = M.Player.GetStats();
        var quest = S.Quests.Current();
        Fill(new Rect(14, 14, 430, 76), Alpha(Coal, 0.75f));
        GUI.Label(new Rect(24, 18, 410, 24), quest != null ? quest.name : "Все дела закрыты", small);
        GUI.Label(new Rect(24, 40, 410, 50), S.Quests.Objective(S.Flags), small);

        Fill(new Rect(14, 610, 330, 96), Alpha(Coal, 0.75f));
        Bar(new Rect(24, 620, 310, 20), stats.health / stats.maxHealth, Wine, $"Здоровье {stats.health:0}");
        Bar(new Rect(24, 646, 310, 20), stats.energy / stats.maxEnergy, Hex("2A6680"), $"Время {stats.energy:0} / {stats.maxEnergy:0}");
        GUI.Label(new Rect(24, 672, 310, 26), "Барабан " + new string('●', Mathf.Clamp(stats.ammo, 0, 12)) + "   резерв " + stats.reserveAmmo, small);

        var abilities = new[] { ("unlock_echo", "T эхо"), ("unlock_stop", "Q стоп"), ("unlock_rewind", "R перемотка"), ("unlock_restore", "E восстановление") };
        var text = string.Join("   ", abilities.Where(a => M.Player.HasAbility(a.Item1)).Select(a => a.Item2));
        if (M.TimeStopped) text = "ВРЕМЯ СТОИТ   " + text;
        GUI.Label(new Rect(width - 520, 676, 510, 26), text, small);
        GUI.Label(new Rect(width - 260, 14, 250, 26), $"Фрагменты: {S.Inventory.Count("fragment")}   Цикл: {S.Cycles + 1}", small);
        GUI.Label(new Rect(width - 260, 40, 250, 26), "Tab J K Esc", small);

        if (Panel != "") return;
        GUI.Label(new Rect(width / 2 - 6, 348, 20, 26), "+", label);
        if (M.Focus == null) return;
        Fill(new Rect(width / 2 - 250, 520, 500, 40), Alpha(Coal, 0.85f));
        GUI.Label(new Rect(width / 2 - 240, 526, 480, 32), M.Focus.GetInteractionText(), label);
    }

    void Bar(Rect rect, float part, Color color, string text)
    {
        Fill(rect, Alpha(Grey, 0.4f));
        Fill(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(part), rect.height), color);
        GUI.Label(new Rect(rect.x + 6, rect.y - 2, rect.width, 26), text, small);
    }

    void DrawNotices()
    {
        notices.RemoveAll(n => n.until < Time.unscaledTime);
        for (var i = 0; i < notices.Count; i++)
        {
            Fill(new Rect(width - 430, 80 + i * 52, 416, 48), Alpha(Navy, 0.92f));
            GUI.Label(new Rect(width - 420, 82 + i * 52, 400, 48), notices[i].text, small);
        }
    }

    void Window(string heading, Color background, float w, float h, Action content)
    {
        Fill(new Rect(0, 0, width, 720), Alpha(Coal, 0.6f));
        var rect = new Rect(width / 2 - w / 2, 360 - h / 2, w, h);
        Fill(new Rect(rect.x - 2, rect.y - 2, rect.width + 4, rect.height + 4), Gold);
        Fill(rect, background);
        GUI.Label(new Rect(rect.x, rect.y + 8, rect.width, 40), heading, title);
        GUILayout.BeginArea(new Rect(rect.x + 20, rect.y + 56, rect.width - 40, rect.height - 70));
        content();
        GUILayout.EndArea();
    }

    bool Button(string text) => GUILayout.Button(text, button);

    void Menu()
    {
        Window("ТРИНАДЦАТЫЙ ЧАС", Alpha(Coal, 0.9f), 620, 420, () =>
        {
            GUILayout.Label("The Thirteenth Hour. Лондон, 1897. Дождь не прекращается.", label);
            GUILayout.Space(12);
            if (Button("Новая игра")) M.NewGame();
            GUI.enabled = File.Exists(SaveSystem.DefaultPath);
            if (Button("Продолжить") && !M.Continue()) Show("Сохранение", "Сохранение повреждено или другой версии. Начните новую игру.", ("Назад", () => Open("menu")));
            GUI.enabled = true;
            if (Button("Настройки")) { returnTo = "menu"; Open("settings"); }
            if (Button("Управление")) { returnTo = "menu"; Open("controls"); }
            if (Button("Выход")) Application.Quit();
        });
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
        Window("Настройки", Navy, 520, 320, () =>
        {
            var sounds = M.Sounds;
            GUILayout.Label("Общая громкость", label);
            sounds.Master = GUILayout.HorizontalSlider(sounds.Master, 0, 1);
            GUILayout.Label("Музыка", label);
            sounds.Music = GUILayout.HorizontalSlider(sounds.Music, 0, 1);
            GUILayout.Label("Эффекты", label);
            sounds.Effects = GUILayout.HorizontalSlider(sounds.Effects, 0, 1);
            GUILayout.Space(16);
            if (Button("Назад")) Open(returnTo);
        });
    }

    void Controls()
    {
        Window("Управление", Navy, 520, 460, () =>
        {
            GUILayout.Label("WASD — движение, Shift — бег\nМышь — камера\nЛКМ — выстрел\nE — взаимодействие\nT — эхо прошлого\nQ — остановка времени\nR — перемотка\nTab — инвентарь\nJ — журнал расследования\nK — квесты\nEsc — пауза", label);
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
        var matrix = GUI.matrix;
        var centre = new Vector2(width / 2, 270);
        GUIUtility.RotateAroundPivot(-Time.unscaledTime * 240f, centre * (Screen.height / 720f));
        Fill(new Rect(centre.x - 3, centre.y - 110, 6, 110), Gold);
        GUI.matrix = matrix;
        GUI.Label(new Rect(0, 420, width, 50), "Временная линия утрачена", title);
        GUI.Label(new Rect(width / 2 - 220, 480, 440, 80), $"Цикл {S.Cycles + 1}. Потеряно фрагментов: {lostFragments}.", label);
    }

    void EndingScreen()
    {
        Fill(new Rect(0, 0, width, 720), S.Ending == "redemption" ? Hex("5A4630") : Coal);
        var ending = Endings.All.GetValueOrDefault(S.Ending) ?? new[] { "Конец", "" };
        GUI.Label(new Rect(0, 130, width, 50), ending[0], title);
        GUI.Label(new Rect(width / 2 - 340, 220, 680, 280), ending[1], label);
        var again = S.Ending == "midnight";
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

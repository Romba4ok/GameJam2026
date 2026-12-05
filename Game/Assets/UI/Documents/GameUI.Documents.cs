using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Бумаги крупным планом (письмо, фотография, бланк с подписью, газета), вещи в руках Артура,
// вид на рабочий стол и журнал расследования. Координаты — те же 1672x941, что у инвентаря.
// Щелчок по пустому месту закрывает окно.
public partial class GameUI
{
    static readonly Color BlueInk = Hex("1D3A7A"), StampRed = Hex("8E2A22"), Card = Hex("E9DEC2"), Wood = Hex("2A1B10");
    static readonly Rect LeafRect = new Rect(486, 50, 700, 790), LeafClose = new Rect(712, 863, 247, 52);
    static Font hand;
    readonly Dictionary<int, GUIStyle> hands = new Dictionary<int, GUIStyle>();

    Leaf leaf;
    string leafBack = "";
    float leafAt;
    bool leafNew;

    public string DocumentTitle => Panel == "doc" ? leaf.head != "" ? leaf.head : leaf.sub : "";
    public LeafKind DocumentKind => leaf?.kind ?? LeafKind.Page;

    // Открыть лист или вещь крупно. Из стола и журнала окно возвращается туда же.
    public void Read(string key, string title, string text, bool taken = false)
    {
        var back = Panel == "desk" || Panel == "journal" ? Panel : Panel == "doc" ? leafBack : "";
        LeafClosed = null;
        leaf = Leaves.Of(key, title, text);
        leafBack = back;
        leafNew = taken;
        leafAt = Time.unscaledTime;
        Panel = "doc";
    }

    public System.Action LeafClosed; // что случается в мире, когда лист отложен

    // Первый взгляд на письмо: главная строка. Целиком — по отдельному действию и в инвентаре.
    public void ReadLetter(string title, string text)
    {
        Read("doc_letter", title, text, true);
        leaf = Leaves.Glance(leaf);
    }

    public bool Glancing => Panel == "doc" && leaf.more != null;

    public void Unfold()
    {
        if (!Glancing) return;
        leaf = leaf.more;
        Sounds.Play(Sfx.Paper);
    }

    public void CloseDocument()
    {
        if (Panel != "doc") return;
        Panel = leafBack;
        Sounds.Play(Sfx.Paper);
        var after = LeafClosed;
        LeafClosed = null;
        after?.Invoke();
    }

    // Щелчок мимо окна. Только свежий щелчок: тот, которым окно открыли, не считается.
    bool ClickedOutside(Rect window, float openedAt)
    {
        var e = Event.current;
        if (e.type != EventType.MouseDown || e.button != 0 || window.Contains(e.mousePosition) || Time.unscaledTime - openedAt < 0.25f) return false;
        e.Use();
        return true;
    }

    // ---------- рукописный шрифт и мелкая графика ----------

    GUIStyle Script(int size, TextAnchor anchor)
    {
        var key = size * 100 + (int)anchor;
        if (hands.TryGetValue(key, out var style)) return style;
        // Системный рукописный шрифт Windows: в сборку не кладётся, лицензия не нужна.
        if (!hand) hand = Font.CreateDynamicFontFromOSFont(new[] { "Segoe Script", "Segoe Print", "Gabriola", "Times New Roman" }, 32);
        return hands[key] = new GUIStyle { font = hand, fontSize = size, alignment = anchor, wordWrap = true, clipping = TextClipping.Overflow };
    }

    void Write(Rect rect, string content, int size, Color color, float alpha, TextAnchor anchor = TextAnchor.UpperLeft)
    {
        if (alpha <= 0 || Event.current.type != EventType.Repaint) return;
        var style = Script(size, anchor);
        var old = GUI.color;
        style.normal.textColor = QualitySettings.activeColorSpace == ColorSpace.Linear ? color.gamma : color;
        GUI.color = new Color(1, 1, 1, alpha * old.a);
        GUI.Label(rect, content, style);
        GUI.color = old;
    }

    // Самый крупный рукописный кегль, при котором текст помещается в место.
    int Fitting(string content, Rect area, int largest)
    {
        var size = largest;
        while (size > 16 && Script(size, TextAnchor.UpperLeft).CalcHeight(new GUIContent(content), area.width) > area.height) size -= 2;
        return size;
    }

    // Кегль, при котором строка бланка не переносится.
    int OneLine(string content, float width, int largest)
    {
        var size = largest;
        while (size > 14 && Script(size, TextAnchor.UpperLeft).CalcSize(new GUIContent(content)).x > width) size--;
        return size;
    }

    static Matrix4x4 Tilt(Vector2 pivot, float degrees) =>
        Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, degrees)) * Matrix4x4.Translate(-pivot);

    void Stamped(Vector2 at, string content, float alpha)
    {
        var old = GUI.matrix;
        GUI.matrix = old * Tilt(at, -14f);
        var box = new Rect(at.x - 110, at.y - 32, 220, 64);
        var ink = new Color(StampRed.r, StampRed.g, StampRed.b, alpha * 0.78f);
        Border(box, ink, 1f);
        Border(new Rect(box.x + 5, box.y + 5, box.width - 10, box.height - 10), ink, 1f);
        Typeset(box, content, 30, StampRed, alpha * 0.85f, true);
        GUI.matrix = old;
    }

    void SheetBack(Rect sheet, float alpha, bool folds)
    {
        Picture(BookArt("sheet"), new Rect(sheet.x - 24, sheet.y - 24, sheet.width + 48, sheet.height + 48), alpha);
        if (!folds) return;
        foreach (var share in new[] { 0.34f, 0.67f })
        {
            var y = sheet.y + sheet.height * share;
            Fill(new Rect(sheet.x + 14, y, sheet.width - 28, 2), new Color(0.25f, 0.16f, 0.07f, 0.16f * alpha));
            Fill(new Rect(sheet.x + 14, y + 2, sheet.width - 28, 2), new Color(1f, 0.95f, 0.82f, 0.22f * alpha));
        }
    }

    // Один лист в прямоугольнике sheet. Используется окном документа и листом в инвентаре.
    void DrawLeaf(Leaf page, Rect sheet, float alpha)
    {
        if (Papered(page.kind))
        {
            DrawPaper(page, sheet, alpha, false);
            return;
        }
        var x = sheet.x + 64;
        var w = sheet.width - 128;
        switch (page.kind)
        {
            case LeafKind.Form:
            {
                SheetBack(sheet, alpha, false);
                Border(new Rect(sheet.x + 30, sheet.y + 30, sheet.width - 60, sheet.height - 60), Soft, alpha * 0.7f);
                Typeset(new Rect(x, sheet.y + 48, w, 34), page.head.ToUpper(), 27, Soft, alpha, true);
                Typeset(new Rect(x, sheet.y + 88, w, 50), page.sub, 40, Print, alpha, true);
                Picture(BookArt("rule"), new Rect(x + 40, sheet.y + 146, w - 80, 7), alpha);
                var y = sheet.y + 178;
                foreach (var (label, value, struck) in page.rows)
                {
                    Typeset(new Rect(x, y, 220, 40), label, 27, Soft, alpha, true, TextAnchor.LowerLeft);
                    var fit = OneLine(value, w - 234, 25);
                    Write(new Rect(x + 220, y - 4, w - 200, 46), value, fit, Print, alpha, TextAnchor.LowerLeft);
                    Fill(new Rect(x + 216, y + 42, w - 216, 1.5f), new Color(Soft.r, Soft.g, Soft.b, 0.55f * alpha));
                    if (struck) Fill(new Rect(x + 214, y + 22, Mathf.Min(w - 216, Script(fit, TextAnchor.LowerLeft).CalcSize(new GUIContent(value)).x + 14), 2.5f), new Color(StampRed.r, StampRed.g, StampRed.b, alpha));
                    y += 54;
                }
                var area = new Rect(x, y + 20, w, sheet.yMax - 190 - y - 20 - (page.fresh != "" ? 70 : 0));
                var size = Fitting(page.body, area, 29);
                Write(area, page.body, size, Print, alpha);
                if (page.fresh != "") Write(new Rect(x, area.y + Script(size, TextAnchor.UpperLeft).CalcHeight(new GUIContent(page.body), w) + 4, w, 90), page.fresh, size, BlueInk, alpha);
                Typeset(new Rect(x, sheet.yMax - 128, 150, 34), "Подпись:", 27, Soft, alpha, true, TextAnchor.LowerLeft);
                Fill(new Rect(x + 140, sheet.yMax - 94, 270, 2), new Color(Print.r, Print.g, Print.b, 0.7f * alpha));
                Write(new Rect(x + 150, sheet.yMax - 156, 300, 62), page.sign, OneLine(page.sign, 200, 32), BlueInk, alpha, TextAnchor.LowerLeft);
                if (page.stamp != "") Stamped(new Vector2(sheet.xMax - 135, sheet.yMax - 178), page.stamp, alpha);
                break;
            }
            case LeafKind.Thing:
            {
                SheetBack(sheet, alpha, false);
                // Вещь поднимается к глазам: видно, что именно в руках у Артура.
                var up = Mathf.SmoothStep(0, 1, (Time.unscaledTime - leafAt) / 0.5f);
                if (leafNew) Typeset(new Rect(x, sheet.y + 40, w, 34), "Артур берёт", 27, Soft, alpha);
                Typeset(new Rect(x, sheet.y + 76, w, 62), page.head, 46, Print, alpha, true);
                var size = 380f * Mathf.Lerp(0.45f, 1f, up);
                Lying(ItemIcon(page.icon), new Rect(sheet.center.x - size / 2, sheet.y + 160 + (1 - up) * 260 + (380 - size) / 2, size, size), alpha, 9f);
                var area = new Rect(x, sheet.y + 570, w, sheet.height - 610);
                Typeset(area, page.body, TextHeight(page.body, 31, w) > area.height ? 25 : 31, Print, alpha, false, TextAnchor.UpperCenter, true);
                break;
            }
            default:
            {
                SheetBack(sheet, alpha, true);
                Typeset(new Rect(x, sheet.y + 46, w, 100), page.head, 40, Print, alpha, true, TextAnchor.MiddleCenter, true);
                Picture(BookArt("rule"), new Rect(x + 40, sheet.y + 156, w - 80, 7), alpha);
                var area = new Rect(x, sheet.y + 196, w, sheet.height - 260);
                Write(area, page.body, Fitting(page.body, area, 33), Print, alpha);
                break;
            }
        }
    }

    // Наблюдения Артура под листом: на самой бумаге их нет.
    void DrawNote(string note, Rect sheet, float alpha)
    {
        if (note == "") return;
        var height = Mathf.Max(34, TextHeight(note, 25, sheet.width - 40) + 14);
        var strip = new Rect(sheet.x + 6, sheet.yMax - height - 8, sheet.width - 12, height);
        Fill(strip, new Color(0.04f, 0.03f, 0.02f, 0.86f * alpha));
        Typeset(strip, note, 25, Ivory, alpha, false, TextAnchor.MiddleCenter, true);
    }

    void DrawDocument()
    {
        var alpha = Mathf.Clamp01((Time.unscaledTime - leafAt) / 0.2f);
        Fill(new Rect(0, 0, width, 720), new Color(0.02f, 0.02f, 0.03f, 0.82f * alpha));
        if (Papered(leaf.kind))
        {
            DrawPaperWindow(alpha);
            return;
        }
        var old = GUI.matrix;
        GUI.matrix = Fit(InventoryLayout.Frame(Screen.width, Screen.height));
        var sheet = LeafRect;
        var noted = leaf.note != "" ? TextHeight(leaf.note, 25, sheet.width - 40) + 30 : 0;
        DrawLeaf(leaf, new Rect(sheet.x, sheet.y, sheet.width, sheet.height - noted), alpha);
        DrawNote(leaf.note, sheet, alpha);
        BookButton(LeafClose, "Закрыть", 39, alpha, true, CloseDocument);
        Typeset(new Rect(970, 872, 560, 34), "или щёлкните мимо листа", 23, Ivory, alpha * 0.6f, false, TextAnchor.MiddleLeft);
        if (ClickedOutside(sheet, leafAt)) CloseDocument();
        GUI.matrix = old;
    }

    // ---------- рабочий стол ----------

    Interactable desk;
    float deskAt;

    public void OpenDesk(Interactable table)
    {
        desk = table;
        deskAt = Time.unscaledTime;
        // Выбрана сразу та вещь, за которой пришли: ещё одно E берёт её.
        var wanted = S.Quests.Current()?.stages.FirstOrDefault(s => !S.Has(s[0]));
        deskPick = Mathf.Max(0, DeskThings().FindIndex(t => wanted != null && t.flag == wanted[0]));
        Panel = "desk";
        Sounds.Play(Sfx.Paper);
    }

    // Что сейчас лежит на столе. Взятое остаётся в списке с пометкой.
    public List<Interactable> DeskThings() => !desk ? new List<Interactable>()
        : desk.GetComponentsInChildren<Interactable>(true).Where(t => t != desk && (t.gameObject.activeSelf || Taken(t))).ToList();

    static bool Taken(Interactable thing)
    {
        var rule = thing.GetComponent<FlagSwitch>();
        return thing.flag != "" && S.Has(thing.flag) && (!rule || rule.showWhen == "" || S.Has(rule.showWhen));
    }

    static string DeskIcon(Interactable thing) => thing.item != "" ? thing.item
        : thing.title == "Фотография" ? "photo_emily" : "doc_chronology";

    public bool DeskTake(string title)
    {
        var thing = DeskThings().FirstOrDefault(t => t.title == title);
        if (Panel != "desk" || !thing) return false;
        if (thing.target == "journal") Open("journal");
        else Director.Run(thing);
        return true;
    }

    int deskPick;

    static readonly Dictionary<string, string> DeskAbout = new Dictionary<string, string>
    {
        ["Письмо"] = "Запечатанное письмо с вашим именем. Возможно, здесь есть ответы.",
        ["Карманные часы"] = "Старые часы на цепочке. Стрелки идут назад.",
        ["Револьвер"] = "Шестизарядный револьвер. Из одной каморы пахнет свежим порохом.",
        ["Фотография"] = "Фотография девочки. Имя на обороте стёрто.",
        ["Записная книжка"] = "Ваши записи: всё найденное попадает в журнал расследования.",
        ["Папка с делом"] = "Дело о пропавшем ребёнке, закрытое вашей рукой.",
    };

    string DeskVerb(Interactable thing) => thing.target == "journal" ? "Открыть" : Taken(thing) ? "Рассмотреть" : "Взять";

    // «E» и Enter берут выбранную вещь, стрелки и A/D переводят выбор.
    void UpdateDesk()
    {
        bool Key(KeyCode a, KeyCode b) => Input.GetKeyDown(a) || Input.GetKeyDown(b);
        var things = DeskThings();
        if (things.Count == 0 || Time.unscaledTime - deskAt < 0.25f) return;
        deskPick = Mathf.Clamp(deskPick, 0, things.Count - 1);
        var step = Key(KeyCode.RightArrow, KeyCode.D) ? 1 : Key(KeyCode.LeftArrow, KeyCode.A) ? -1 : Key(KeyCode.DownArrow, KeyCode.S) ? 4 : Key(KeyCode.UpArrow, KeyCode.W) ? -4 : 0;
        if (step != 0)
        {
            deskPick = Mathf.Clamp(deskPick + step, 0, things.Count - 1);
            M.Sounds.Press();
        }
        if (Controls.Down("interact") || Key(KeyCode.Return, KeyCode.KeypadEnter)) DeskTake(things[deskPick].title);
    }

    void DrawDesk()
    {
        var alpha = Mathf.Clamp01((Time.unscaledTime - deskAt) / 0.2f);
        Fill(new Rect(0, 0, width, 720), new Color(0.02f, 0.02f, 0.03f, 0.82f * alpha));
        var old = GUI.matrix;
        GUI.matrix = Fit(InventoryLayout.Frame(Screen.width, Screen.height));
        var window = new Rect(119, 66, 1434, 776);
        Fill(window, new Color(0.065f, 0.047f, 0.032f, 0.98f * alpha));
        Border(window, PaperGold, alpha * 0.85f);
        Border(new Rect(window.x + 11, window.y + 11, window.width - 22, window.height - 22), PaperDim, alpha * 0.45f);
        foreach (var corner in new[] { new Vector2(window.x, window.y), new Vector2(window.xMax, window.y), new Vector2(window.x, window.yMax), new Vector2(window.xMax, window.yMax) })
            Picture(HudArt("ornament_diamond"), new Rect(corner.x - 22, corner.y - 22, 44, 44), alpha);
        Words(new Rect(151, 84, 790, 70), "Предметы на столе", 46, PaperCream, alpha);
        Rule(250, 168, 590, alpha);
        Fill(new Rect(963, 92, 2, 630), new Color(PaperDim.r, PaperDim.g, PaperDim.b, 0.6f * alpha));
        Rule(150, 722, 1370, alpha);

        var things = DeskThings();
        deskPick = Mathf.Clamp(deskPick, 0, Mathf.Max(0, things.Count - 1));
        for (var i = 0; i < things.Count; i++)
        {
            var thing = things[i];
            var card = new Rect(151 + i % 4 * 199, 204 + i / 4 * 236, 189, 220);
            var over = card.Contains(Event.current.mousePosition);
            if (i == deskPick) HudGlow(card.center, 330, PaperGold, 0.55f * alpha);
            Fill(card, new Color(0.14f, 0.095f, 0.058f, alpha));
            Border(card, i == deskPick || over ? PaperGold : PaperDim, alpha * (i == deskPick ? 1f : 0.65f), i == deskPick ? 4f : 2f);
            Lying(thing.target == "journal" ? BookArt("book") : ItemIcon(DeskIcon(thing)), new Rect(card.x + 18, card.y + 18, card.width - 36, card.height - 52), alpha, 7f);
            if (Taken(thing)) Typeset(new Rect(card.x, card.yMax - 34, card.width, 28), "✓ взято", 20, Hex("9FD8A0"), alpha);
            if (Hit(card, true))
            {
                M.Sounds.Press();
                if (deskPick != i) deskPick = i;
                else DeskTake(thing.title); // второй щелчок по выбранной вещи берёт её
                break;
            }
        }
        if (things.Count > 0)
        {
            var thing = things[deskPick];
            Lying(thing.target == "journal" ? BookArt("book") : ItemIcon(DeskIcon(thing)), new Rect(1090, 150, 360, 290), alpha, 12f);
            Typeset(new Rect(985, 456, 550, 52), thing.title, 40, PaperCream, alpha);
            Rule(1060, 522, 400, alpha);
            var about = DeskAbout.TryGetValue(thing.title, out var told) ? told
                : ItemDb.Items.TryGetValue(thing.item, out var item) ? item.description.Split('\n')[0] : "";
            Fitted(new Rect(1060, 548, 410, 160), about, 29, PaperCream, alpha, TextAnchor.UpperCenter);
            KeyButton(new Vector2(640, 781), HudKey("interact"), DeskVerb(thing), alpha, () => DeskTake(thing.title), 34);
        }
        KeyButton(new Vector2(1050, 781), "Esc", "Закрыть", alpha, Close, 34);
        if (ClickedOutside(window, deskAt)) Close();
        GUI.matrix = old;
    }

    // ---------- что Артур только что взял ----------

    readonly List<(string id, float since)> pickups = new List<(string, float)>();

    // Показания свидетеля сразу после разговора раскрываются досье.
    string dossier = "";

    public void ShowPickup(string id)
    {
        pickups.Add((id, -1f));
        if (id.StartsWith("testimony_")) dossier = id;
    }

    void ForgetPickups()
    {
        pickups.Clear();
        dossier = "";
    }

    bool OpenDossier()
    {
        if (Panel != "" || dossier == "" || !ItemDb.Items.TryGetValue(dossier, out var told)) return false;
        var id = dossier;
        dossier = "";
        Read(id, told.name, told.description, true);
        return true;
    }

    // Картинка вещи всплывает над нижней кромкой, пока игрок снова управляет героем.
    void DrawPickups()
    {
        if (pickups.Count == 0 || Event.current.type != EventType.Repaint) return;
        var (id, since) = pickups[0];
        if (since < 0) pickups[0] = (id, since = Time.unscaledTime);
        var t = Time.unscaledTime - since;
        if (t > 3.2f || !ItemDb.Items.ContainsKey(id))
        {
            pickups.RemoveAt(0);
            return;
        }
        var alpha = Mathf.Min(Mathf.Clamp01(t / 0.25f), Mathf.Clamp01((3.2f - t) / 0.4f));
        var up = Mathf.SmoothStep(0, 1, t / 0.45f);
        var box = new Rect(width - 330 + (1 - up) * 120, 442, 306, 92);
        Fill(box, new Color(0.055f, 0.04f, 0.028f, 0.92f * alpha));
        Border(box, PaperDim, alpha * 0.9f);
        Lying(ItemIcon(id), new Rect(box.x + 10, box.y + 8, 78, 76), alpha, 4f);
        var heard = id.StartsWith("testimony_") || id.StartsWith("echo_"); // это не вещь: взять в руки нечего
        Typeset(new Rect(box.x + 100, box.y + 10, 196, 26), heard ? "Записано в журнал:" : "Получено:", 19, PaperCream, alpha, false, TextAnchor.MiddleLeft);
        Fitted(new Rect(box.x + 100, box.y + 40, 196, 46), ItemDb.Items[id].name, 21, PaperDim, alpha, TextAnchor.UpperLeft, true);
    }

    // ---------- журнал расследования ----------

    static readonly string[] JournalTabs = { "Документы", "Улики", "Свидетели", "Хронология", "Воспоминания", "Достижения" };
    static readonly Rect JournalBook = new Rect(125, 150, 1450, 750);
    string journalPick = "";
    float journalAt;

    List<string> JournalItems() => S.Inventory.Items.Keys.Where(id => tab == 0 ? ItemDb.Items[id].type == "document"
        : tab == 2 ? id.StartsWith("testimony_") : ItemDb.Items[id].type == "evidence" && !id.StartsWith("testimony_")).ToList();

    public void JournalTab(int index)
    {
        tab = index;
        journalPick = "";
        scroll = Vector2.zero;
    }

    // Строки разделов, где показывать нечего кроме текста.
    List<string> JournalLines() => tab == 3 ? Chronology()
        : tab == 4 ? S.Inventory.Fates.Select(f => $"{ItemDb.Items.GetValueOrDefault(f.Key)?.name ?? f.Key}: {FateName(f.Value)}")
            .Concat(S.Inventory.Items.Keys.Where(id => ItemDb.Items[id].type == "memory").Select(id => $"{ItemDb.Items[id].name} × {S.Inventory.Count(id)}")).ToList()
        : Achievements.All.Select(a => (S.Unlocked.Contains(a.flag) ? "<b>● " + a.title + "</b>" : "○ " + a.title) + " — " + a.description).ToList();

    void DrawJournal()
    {
        Fill(new Rect(0, 0, width, 720), new Color(0.02f, 0.025f, 0.03f, 0.9f));
        var old = GUI.matrix;
        GUI.matrix = Fit(InventoryLayout.Frame(Screen.width, Screen.height));
        Words(new Rect(336, -2, 1000, 94), "Журнал расследования", 70, Cream, 1f);
        for (var i = 0; i < JournalTabs.Length; i++)
        {
            var rect = new Rect(140 + i * 233, 104, 227, 48);
            var over = rect.Contains(Event.current.mousePosition);
            if (tab == i) Nine("tab_active", new Rect(rect.x - 12, rect.y - 12, rect.width + 24, rect.height + 24), 24, 1f);
            else Nine("tab", rect, 12, 1f);
            Words(new Rect(rect.x - 10, rect.y - 4, rect.width + 20, rect.height), JournalTabs[i], 31, tab == i || over ? Color.white : Cream, 1f);
            if (Hit(rect, true))
            {
                M.Sounds.Press();
                JournalTab(i);
            }
        }
        Picture(BookArt("book"), JournalBook, 1f);
        var left = new Rect(232, 212, 560, 590);
        var right = new Rect(896, 212, 575, 590);
        if (tab < 3) JournalShelf(left, right);
        else JournalText(JournalLines(), left, right);
        if (tab == 3)
        {
            GUILayout.BeginArea(new Rect(left.x, left.yMax - 52, left.width, 52));
            ChronologyButtons();
            GUILayout.EndArea();
        }
        BookButton(LeafClose, "Закрыть", 39, 1f, true, Close);
        if (ClickedOutside(new Rect(125, 90, 1450, 840), journalAt)) Close();
        GUI.matrix = old;
    }

    // Слева список находок с картинками, справа выбранная.
    void JournalShelf(Rect left, Rect right)
    {
        var ids = JournalItems();
        if (ids.Count == 0)
        {
            Typeset(left, "Пока пусто. Всё найденное появится здесь.", 29, Soft, 1f, false, TextAnchor.MiddleCenter, true);
            return;
        }
        if (!ids.Contains(journalPick)) journalPick = ids[0];
        scroll = GUI.BeginScrollView(left, scroll, new Rect(0, 0, left.width - 22, ids.Count * 78));
        for (var i = 0; i < ids.Count; i++)
        {
            var row = new Rect(0, i * 78, left.width - 24, 72);
            var picked = ids[i] == journalPick;
            if (picked || row.Contains(Event.current.mousePosition)) Fill(row, new Color(0.35f, 0.22f, 0.09f, picked ? 0.24f : 0.12f));
            Lying(ItemIcon(ids[i]), new Rect(row.x + 8, row.y + 6, 60, 60), 1f, 3f);
            Typeset(new Rect(row.x + 84, row.y, row.width - 90, row.height), ItemDb.Items[ids[i]].name, 27, Print, 1f, picked, TextAnchor.MiddleLeft, true);
            Fill(new Rect(row.x + 84, row.yMax + 2, row.width - 100, 1), new Color(Soft.r, Soft.g, Soft.b, 0.35f));
            if (Hit(row, true))
            {
                M.Sounds.Press();
                journalPick = ids[i];
            }
        }
        GUI.EndScrollView();

        var item = ItemDb.Items[journalPick];
        Lying(ItemIcon(journalPick), new Rect(right.x + 150, right.y, right.width - 300, 230), 1f, 6f);
        Typeset(new Rect(right.x, right.y + 244, right.width, 70), item.name, 34, Print, 1f, true, TextAnchor.MiddleCenter, true);
        var area = new Rect(right.x + 20, right.y + 326, right.width - 40, item.type == "document" || journalPick.StartsWith("testimony_") ? 190 : 260);
        Write(area, item.description, Fitting(item.description, area, 24), Print, 1f, TextAnchor.UpperCenter);
        if (item.type == "document" || journalPick.StartsWith("testimony_")) BookButton(new Rect(right.center.x - 130, right.yMax - 54, 260, 50), "Развернуть лист", 29, 1f, true, () => Read(journalPick, item.name, item.description));
    }

    // Две страницы книги — две колонки: строка не пересекает корешок. Не поместилось — обе листаются вместе.
    void JournalText(List<string> lines, Rect left, Rect right)
    {
        if (lines.Count == 0) lines = new List<string> { "Пока пусто." };
        var column = Mathf.Min(left.width, right.width) - 34;
        var heights = lines.Select(l => TextHeight(l, 25, column) + 12).ToList();
        var half = Mathf.Max(left.height - 66, heights.Sum() / 2f);
        var split = 0;
        for (var filled = 0f; split < lines.Count && filled + heights[split] <= half; split++) filled += heights[split];
        split = Mathf.Max(split, 1);
        var tall = Mathf.Max(heights.Take(split).Sum(), heights.Skip(split).Sum());
        var view = new Rect(left.x, left.y, right.xMax - left.x, left.height - 66);
        scroll = GUI.BeginScrollView(view, scroll, new Rect(0, 0, view.width - 22, tall));
        float x = 0, y = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            if (i == split) (x, y) = (right.x - left.x, 0);
            Typeset(new Rect(x, y, column, heights[i] - 12), lines[i], 25, Print, 1f, false, TextAnchor.UpperLeft, true);
            y += heights[i];
        }
        GUI.EndScrollView();
    }
}

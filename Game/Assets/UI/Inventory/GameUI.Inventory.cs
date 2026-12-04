using System.Collections.Generic;
using UnityEngine;

// Инвентарь по image/inventory.png: раскрытая книга детектива поверх игры. Предметы берутся из S.Inventory.
public partial class GameUI
{
    const float BookLeaves = 0.28f;
    static readonly Color Print = Hex("251D13"), Soft = Hex("5A4630");

    readonly float[] tabGlow = new float[5];
    readonly Dictionary<string, GUIStyle> sliced = new Dictionary<string, GUIStyle>();
    int invTab = 3, invHover = -1, invTurnWay = 1;
    string invPick = "", invFrom = "", invSheet = ""; // лист поверх книги: "read" — документ, "memory" — воспоминание
    float invOpened = -9f, invLeaving = -1f, invPicked = -9f, invTurned = -9f;
    Vector2 sheetScroll;

    public int InventoryCategory => invTab;
    public string InventorySelected => invPick;
    public string InventorySheet => invSheet;
    public bool InventorySettled => Panel == "inventory" && invLeaving < 0 && Time.unscaledTime - invOpened >= 0.65f;

    List<string> Shelf => InventoryLayout.Items(S.Inventory, InventoryLayout.Categories[invTab].type);
    int InventoryPage => Mathf.Max(0, Shelf.IndexOf(invPick)) / InventoryLayout.PerPage;

    void InventoryOpened()
    {
        invOpened = Time.unscaledTime;
        invLeaving = -1f;
        invPicked = invTurned = -9f;
        invSheet = "";
        invHover = -1;
        invPick = InventoryLayout.Keep(Shelf, invPick);
        for (var i = 0; i < tabGlow.Length; i++) tabGlow[i] = i == invTab ? 1 : 0;
        Sounds.Play(Sfx.BookOpen);
    }

    bool InventoryLive => Panel == "inventory" && invLeaving < 0;

    public void InventoryTab(int index)
    {
        if (!InventoryLive || invSheet != "" || index == invTab || index < 0 || index >= InventoryLayout.Categories.Length) return;
        invTurnWay = index > invTab ? 1 : -1;
        invTab = index;
        invPick = InventoryLayout.Keep(Shelf, "");
        invPicked = -9f;
        invTurned = Time.unscaledTime;
        Sounds.Play(Sfx.Paper);
    }

    public void InventoryPick(string id)
    {
        if (!InventoryLive || invSheet != "" || id == invPick || !Shelf.Contains(id)) return;
        invFrom = invPick;
        invPick = id;
        invPicked = Time.unscaledTime;
        var type = ItemDb.Items[id].type;
        if (type == "key") Sounds.Play(Sfx.Metal);
        else if (type == "magic" || type == "memory") Sounds.Play(Sfx.Mystic);
        else M.Sounds.Press();
    }

    public void InventoryFlip(int pages)
    {
        var items = Shelf;
        var next = Mathf.Clamp(InventoryPage + pages, 0, InventoryLayout.Pages(items.Count) - 1);
        if (!InventoryLive || invSheet != "" || next == InventoryPage) return;
        invTurnWay = pages > 0 ? 1 : -1;
        invPick = items[next * InventoryLayout.PerPage];
        invPicked = -9f;
        invTurned = Time.unscaledTime;
        Sounds.Play(Sfx.Paper);
    }

    // Какое действие есть у предмета: документ читают, судьбу уникального воспоминания решают. Остальное только осматривают.
    string ActionOf(string id) =>
        id == "" || S.Inventory.Count(id) == 0 ? "" : ItemDb.Items[id].type == "document" ? "read" : S.Inventory.ActionsFor(id).Count > 0 ? "memory" : "";

    public void InventoryAct()
    {
        if (!InventoryLive || invSheet != "" || ActionOf(invPick) == "") return;
        invSheet = ActionOf(invPick);
        sheetScroll = Vector2.zero;
        Sounds.Play(Sfx.Paper);
    }

    public void InventoryDecide(string action)
    {
        if (!InventoryLive || invSheet != "memory") return;
        invSheet = "";
        if (!S.UseMemory(invPick, action)) return;
        M.Sounds.Press();
        invPick = InventoryLayout.Keep(Shelf, invPick); // поглощённое воспоминание исчезает из книги
        invPicked = -9f;
    }

    // Esc, Tab и «Назад»: сначала закрывается лист поверх книги, потом сама книга.
    public void InventoryBack()
    {
        if (!InventoryLive) return;
        if (invSheet != "")
        {
            invSheet = "";
            Sounds.Play(Sfx.Paper);
            return;
        }
        invLeaving = Time.unscaledTime;
        Sounds.Play(Sfx.BookClose);
    }

    void UpdateInventory()
    {
        if (invLeaving >= 0)
        {
            if (Time.unscaledTime - invLeaving >= BookLeaves) Close(); // пока книга гаснет, управление ещё у неё
            return;
        }
        if (Controls.Down("pause") || Controls.Down("inventory"))
        {
            InventoryBack();
            return;
        }
        if (invSheet != "") return;
        bool Key(KeyCode a, KeyCode b) => Input.GetKeyDown(a) || Input.GetKeyDown(b);
        if (Input.GetKeyDown(KeyCode.Q)) InventoryTab((invTab + 4) % 5);
        if (Input.GetKeyDown(KeyCode.E)) InventoryTab((invTab + 1) % 5);
        if (Input.GetKeyDown(KeyCode.PageUp)) InventoryFlip(-1);
        if (Input.GetKeyDown(KeyCode.PageDown)) InventoryFlip(1);
        var step = Key(KeyCode.RightArrow, KeyCode.D) ? 1 : Key(KeyCode.LeftArrow, KeyCode.A) ? -1 : Key(KeyCode.DownArrow, KeyCode.S) ? 4 : Key(KeyCode.UpArrow, KeyCode.W) ? -4 : 0;
        var items = Shelf;
        if (step != 0 && items.Count > 0) InventoryPick(items[Mathf.Clamp(items.IndexOf(invPick) + step, 0, items.Count - 1)]);
        if (Key(KeyCode.Return, KeyCode.KeypadEnter)) InventoryAct();
    }

    static Texture2D BookArt(string name)
    {
        var key = "inventory/" + name;
        if (!sprites.TryGetValue(key, out var t) || !t) sprites[key] = t = Resources.Load<Texture2D>("Inventory/" + name);
        return t;
    }

    // Своя картинка предмета: Resources/Inventory/Icons/<id>.png. Нет картинки — запечатанный лист.
    public static Texture2D ItemIcon(string id)
    {
        var icon = BookArt("Icons/" + id);
        return icon ? icon : BookArt("Icons/unknown");
    }

    void Nine(string name, Rect rect, int border, float alpha)
    {
        if (!sliced.TryGetValue(name, out var style))
        {
            style = sliced[name] = new GUIStyle { border = new RectOffset(border, border, border, border) };
        }
        if (!style.normal.background) style.normal.background = BookArt(name);
        Stamp(style, rect, alpha);
    }

    static void Tinted(Texture2D texture, Rect rect, Color tint)
    {
        if (!texture || tint.a <= 0 || Event.current.type != EventType.Repaint) return;
        var old = GUI.color;
        GUI.color = tint * new Color(1, 1, 1, old.a);
        GUI.DrawTexture(rect, texture);
        GUI.color = old;
    }

    static Rect Fitted(Texture2D texture, Rect area)
    {
        var scale = Mathf.Min(area.width / texture.width, area.height / texture.height);
        var size = new Vector2(texture.width, texture.height) * scale;
        return new Rect(area.center - size / 2f, size);
    }

    // Предмет лежит на бумаге: мягкая тень из двух смещённых силуэтов.
    static void Lying(Texture2D icon, Rect area, float alpha, float depth, float light = 1f)
    {
        if (!icon) return;
        var rect = Fitted(icon, area);
        Tinted(icon, new Rect(rect.x + depth * 0.5f, rect.y + depth * 0.8f, rect.width, rect.height), new Color(0.16f, 0.09f, 0.02f, alpha * 0.26f));
        Tinted(icon, new Rect(rect.x + depth, rect.y + depth * 1.6f, rect.width, rect.height), new Color(0.16f, 0.09f, 0.02f, alpha * 0.13f));
        Picture(icon, rect, alpha, light);
    }

    // Печать на бумаге: без тени, жирность — повторной печатью со сдвигом.
    void Typeset(Rect rect, string content, int size, Color color, float alpha, bool bold = false, TextAnchor anchor = TextAnchor.MiddleCenter, bool wrap = false)
    {
        if (alpha <= 0 || Event.current.type != EventType.Repaint) return;
        var style = Serif(size, anchor, wrap);
        var old = GUI.color;
        var kept = style.normal.textColor;
        style.normal.textColor = QualitySettings.activeColorSpace == ColorSpace.Linear ? color.gamma : color;
        GUI.color = new Color(1, 1, 1, alpha * old.a);
        GUI.Label(rect, content, style);
        if (bold)
        {
            GUI.Label(new Rect(rect.x + 0.8f, rect.y, rect.width, rect.height), content, style);
            GUI.Label(new Rect(rect.x - 0.6f, rect.y, rect.width, rect.height), content, style);
        }
        style.normal.textColor = kept;
        GUI.color = old;
    }

    float TextHeight(string content, int size, float width) =>
        content == "" ? 0 : Serif(size, TextAnchor.UpperCenter, true).CalcHeight(new GUIContent(content), width);

    bool Hit(Rect rect, bool enabled)
    {
        var was = GUI.enabled;
        GUI.enabled = enabled;
        var pressed = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        GUI.enabled = was;
        return pressed;
    }

    // Тёмная кнопка с бронзовой рамкой: «Назад» и действия с предметом.
    void BookButton(Rect rect, string label, int size, float alpha, bool enabled, System.Action press)
    {
        var over = enabled && rect.Contains(Event.current.mousePosition);
        var pad = new Vector2(12f * rect.width / 247f, 12f * rect.height / 52f);
        var whole = new Rect(rect.x - pad.x, rect.y - pad.y, rect.width + pad.x * 2, rect.height + pad.y * 2);
        Picture(BookArt("back"), whole, alpha);
        if (over)
        {
            Picture(BookArt("tab_active"), new Rect(rect.x - 12, rect.y - 12, rect.width + 24, rect.height + 24), alpha * 0.55f);
        }
        Words(new Rect(rect.x, rect.y - 2, rect.width, rect.height), label, size, over ? Color.Lerp(Cream, Color.white, 0.6f) : Cream, alpha);
        if (Hit(rect, enabled))
        {
            M.Sounds.Press();
            press();
        }
    }

    void DrawInventory()
    {
        var now = Time.unscaledTime;
        var since = now - invOpened;
        var stay = invLeaving < 0 ? 1f : 1f - Mathf.Clamp01((now - invLeaving) / BookLeaves);
        float At(float from, float to) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from / 1000f, to / 1000f, since)) * stay;
        var live = invLeaving < 0 && since >= 0.45f;
        var plain = live && invSheet == "";
        var old = GUI.matrix;

        GUI.matrix = Matrix4x4.identity;
        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.02f, 0.025f, 0.03f, 0.92f * At(0, 100)));
        if (Event.current.type == EventType.Repaint) DrawLibrary(At(100, 250));

        var frame = Fit(InventoryLayout.Frame(Screen.width, Screen.height));
        GUI.matrix = frame;
        var head = At(110, 260);
        Picture(BookArt("line_left"), new Rect(338, 38, 274, 24), head);
        Picture(BookArt("line_right"), new Rect(1060, 38, 274, 24), head);
        Words(new Rect(536, -2, 600, 94), "Инвентарь", 84, Cream, head);

        // Книга приближается и поднимается на место, потом проступает всё остальное.
        var rise = At(250, 450);
        var settle = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.25f, 0.45f, since));
        var middle = new Vector3(InventoryLayout.Book.center.x, InventoryLayout.Book.center.y);
        var size = Mathf.Lerp(0.96f, 1f, settle);
        GUI.matrix = frame * Matrix4x4.TRS(middle + new Vector3(0, (1 - settle) * 22f), Quaternion.identity, new Vector3(size, size, 1)) * Matrix4x4.Translate(-middle);
        Picture(BookArt("book"), InventoryLayout.Book, rise);
        GUI.matrix = frame;

        var shown = At(450, 650);
        DrawTabs(shown, plain);
        var turn = Mathf.Clamp01((now - invTurned) / BookLeaves);
        var items = Shelf;
        DrawShelf(items, shown * turn, plain);
        var change = Mathf.Clamp01((now - invPicked) / 0.18f);
        if (items.Count == 0) DrawNothing(shown * turn);
        else if (change < 1f)
        {
            DrawDetails(invFrom, shown * (1 - change), false);
            DrawDetails(invPick, shown * change, plain);
        }
        else DrawDetails(invPick, shown * turn, plain);

        if (turn < 1f)
        {
            // Тень переворачиваемого листа проходит по развороту.
            var x = Mathf.Lerp(invTurnWay > 0 ? 1440 : 260, invTurnWay > 0 ? 260 : 1440, Mathf.SmoothStep(0, 1, turn));
            Tinted(MenuArt("glow"), new Rect(x - 90, 130, 180, 770), new Color(0, 0, 0, Mathf.Sin(Mathf.PI * turn) * 0.75f * shown));
        }

        if (invSheet != "")
        {
            GUI.matrix = Matrix4x4.identity;
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.7f * stay));
            GUI.matrix = frame;
            DrawSheet(stay, live);
        }
        BookButton(InventoryLayout.Back, "Назад", 39, At(450, 600), live, InventoryBack);
        GUI.matrix = old;
    }

    // Ночной Лондон за книгой: тот же живой фон, что в меню, плюс медленная шестерня часового механизма.
    static readonly Vector4[] InventoryLamps =
    {
        new Vector4(116, 226, 62, 0.8f), new Vector4(57, 527, 38, 0.6f), new Vector4(1612, 222, 46, 0.45f), new Vector4(1627, 537, 22, 0.8f),
        new Vector4(1628, 640, 20, 0.5f), new Vector4(140, 900, 50, 0.4f), Vector4.zero, Vector4.zero, Vector4.zero, Vector4.zero,
    };

    void DrawLibrary(float alpha)
    {
        if (alpha <= 0) return;
        if (!SceneReady())
        {
            Tinted(BookArt("background"), MenuLayout.Centred(Screen.width, Screen.height), new Color(1, 1, 1, alpha));
            return;
        }
        Pass(BookArt("background"), InventoryLamps, false, alpha, new Vector4(249.5f, 48.8f, Time.unscaledTime % 3600f * 0.045f, 1));
    }

    void DrawTabs(float alpha, bool live)
    {
        for (var i = 0; i < InventoryLayout.Categories.Length; i++)
        {
            var (_, label, rect) = InventoryLayout.Categories[i];
            if (Event.current.type == EventType.Repaint) tabGlow[i] = Mathf.MoveTowards(tabGlow[i], invTab == i ? 1 : 0, Time.unscaledDeltaTime / 0.2f);
            var lit = tabGlow[i];
            var over = live && rect.Contains(Event.current.mousePosition) ? 1f : 0f;
            Nine("tab", rect, 12, alpha * (1 - lit));
            var wide = new Rect(rect.x - 12, rect.y - 12, rect.width + 24, rect.height + 24);
            Nine("tab_active", wide, 24, alpha * Mathf.Max(lit, over * 0.35f));
            Words(new Rect(rect.x - 20, rect.y - 4, rect.width + 40, rect.height), label, 34, Color.Lerp(Cream, Color.white, Mathf.Max(lit * 0.35f, over * 0.5f)), alpha);
            if (Hit(rect, live)) InventoryTab(i);
        }
    }

    void DrawShelf(List<string> items, float alpha, bool live)
    {
        var first = InventoryPage * InventoryLayout.PerPage;
        var change = Mathf.Clamp01((Time.unscaledTime - invPicked) / 0.18f);
        var hover = -1;
        for (var i = 0; i < 12; i++)
        {
            var rect = InventoryLayout.Slot(i);
            var id = i < InventoryLayout.PerPage && first + i < items.Count ? items[first + i] : "";
            var picked = id != "" && id == invPick ? change : id != "" && id == invFrom && change < 1f ? 1f - change : 0f;
            var over = id != "" && live && rect.Contains(Event.current.mousePosition);
            if (over) hover = i;
            Nine(over ? "slot_hover" : "slot", new Rect(rect.x - 3, rect.y - 3, rect.width + 6, rect.height + 6), 12, alpha);
            if (picked > 0) Nine("slot_selected", new Rect(rect.x - 14, rect.y - 14, rect.width + 28, rect.height + 28), 30, alpha * picked);
            if (id == "") continue;
            Lying(ItemIcon(id), new Rect(rect.x + 9, rect.y + 9, rect.width - 18, rect.height - 18), alpha, 4f, over ? 1.12f : 1f);
            if (ItemDb.Items[id].stack)
                Typeset(new Rect(rect.x, rect.yMax - 36, rect.width - 9, 34), "×" + S.Inventory.Count(id), 30, Print, alpha, true, TextAnchor.LowerRight);
            if (Hit(rect, live)) InventoryPick(id);
        }
        if (Event.current.type == EventType.Repaint && hover != invHover)
        {
            invHover = hover;
            if (hover >= 0) M.Sounds.Hover(); // один щелчок при заходе на предмет
        }

        var pages = InventoryLayout.Pages(items.Count);
        if (pages < 2) return;
        var page = InventoryPage;
        Rect back = new Rect(462, 766, 32, 40), next = new Rect(594, 766, 32, 40);
        Picture(BookArt("arrow"), back, alpha * (page > 0 ? 1 : 0.3f));
        if (Event.current.type == EventType.Repaint)
        {
            var kept = GUI.color;
            GUI.color = new Color(1, 1, 1, alpha * (page < pages - 1 ? 1 : 0.3f));
            GUI.DrawTextureWithTexCoords(next, BookArt("arrow"), new Rect(1, 0, -1, 1));
            GUI.color = kept;
        }
        Typeset(new Rect(494, 765, 100, 40), $"{page + 1} / {pages}", 30, Print, alpha);
        if (Hit(back, live && page > 0)) InventoryFlip(-1);
        if (Hit(next, live && page < pages - 1)) InventoryFlip(1);
        var e = Event.current;
        if (live && e.type == EventType.ScrollWheel && new Rect(240, 225, 600, 590).Contains(e.mousePosition) && e.delta.y != 0)
        {
            InventoryFlip(e.delta.y > 0 ? 1 : -1);
            e.Use();
        }
    }

    // Правая страница: крупная картинка, название, описание и, если есть, одно действие.
    void DrawDetails(string id, float alpha, bool live)
    {
        if (!ItemDb.Items.TryGetValue(id, out var item) || S.Inventory.Count(id) == 0) return;
        var action = ActionOf(id);
        var note = item.sacrificable ? "Судьбу этого воспоминания можно решить только у человека в петле." : "";
        var textHeight = TextHeight(item.description, 34, InventoryLayout.TextWidth);
        var noteHeight = TextHeight(note, 25, InventoryLayout.TextWidth);
        var buttonHeight = action != "" ? 52f : 0f;
        // Длинное описание поднимает название и уменьшает картинку: всё остаётся на странице без прокрутки.
        var lift = Mathf.Clamp(textHeight + noteHeight + buttonHeight - (InventoryLayout.TextBottom - InventoryLayout.TextTop), 0, 230);
        var x = InventoryLayout.PageCentre;
        var preview = new Rect(x - InventoryLayout.PreviewWidth / 2, InventoryLayout.PreviewTop, InventoryLayout.PreviewWidth, InventoryLayout.PreviewHeight - lift);
        if (item.type == "magic" || item.type == "memory") // обычные ключи, бумаги и улики не светятся
            Tinted(MenuArt("glow"), new Rect(preview.center.x - 210, preview.center.y - 210, 420, 420),
                new Color(1, 0.92f, 0.75f, alpha * (0.3f + 0.12f * Mathf.Sin(Time.unscaledTime * 1.7f))));
        Lying(ItemIcon(id), preview, alpha, 9f);
        Picture(BookArt("rule"), new Rect(940, 609 - lift, 480, 7), alpha);
        var nameSize = item.name.Length > 20 ? 40 : 51;
        Typeset(new Rect(x - 260, 614 - lift, 520, 66), item.name, nameSize, Print, alpha, true);
        Picture(BookArt("rule"), new Rect(940, 683 - lift, 480, 7), alpha);
        var y = InventoryLayout.TextTop - lift;
        Typeset(new Rect(x - InventoryLayout.TextWidth / 2, y, InventoryLayout.TextWidth, textHeight), item.description, 34, Print, alpha, false, TextAnchor.UpperCenter, true);
        y += textHeight;
        if (note != "") Typeset(new Rect(x - InventoryLayout.TextWidth / 2, y, InventoryLayout.TextWidth, noteHeight), note, 25, Soft, alpha, false, TextAnchor.UpperCenter, true);
        y += noteHeight;
        if (action == "") return;
        var label = action == "read" ? "Прочитать" : "Решить судьбу";
        BookButton(new Rect(x - 120, Mathf.Min(y + 8, InventoryLayout.TextBottom - 42), 240, 42), label, 31, alpha, live, InventoryAct);
    }

    void DrawNothing(float alpha)
    {
        var x = InventoryLayout.PageCentre;
        Typeset(new Rect(x - 260, 420, 520, 70), "Пока ничего не найдено", 44, Soft, alpha, true);
        Picture(BookArt("rule"), new Rect(940, 497, 480, 7), alpha * 0.7f);
        Typeset(new Rect(x - 220, 516, 440, 110), "Продолжайте расследование, чтобы обнаружить новые предметы.", 29, Soft, alpha, false, TextAnchor.UpperCenter, true);
    }

    // Увеличенный лист: текст документа или выбор судьбы воспоминания.
    void DrawSheet(float alpha, bool live)
    {
        if (S.Inventory.Count(invPick) == 0)
        {
            invSheet = "";
            return;
        }
        var item = ItemDb.Items[invPick];
        var sheet = InventoryLayout.Sheet;
        var memory = invSheet == "memory";
        if (!memory)
        {
            // Документ в руках выглядит так же, как там, где его нашли.
            var page = Leaves.Of(invPick, item.name, item.description);
            var noted = page.note != "" ? TextHeight(page.note, 25, sheet.width - 40) + 30 : 0;
            DrawLeaf(page, new Rect(sheet.x, sheet.y, sheet.width, sheet.height - noted), alpha);
            DrawNote(page.note, sheet, alpha);
            return;
        }
        Picture(BookArt("sheet"), new Rect(sheet.x - 24, sheet.y - 24, sheet.width + 48, sheet.height + 48), alpha);
        Typeset(new Rect(sheet.x + 50, sheet.y + 42, sheet.width - 100, 110), item.name, 46, Print, alpha, true, TextAnchor.MiddleCenter, true);
        Picture(BookArt("rule"), new Rect(sheet.x + 90, sheet.y + 160, sheet.width - 180, 7), alpha);
        var body = MemoryText(item);
        var view = new Rect(sheet.x + 70, sheet.y + 190, sheet.width - 140, 420);
        var height = TextHeight(body, 33, view.width - 24);
        sheetScroll = GUI.BeginScrollView(view, sheetScroll, new Rect(0, 0, view.width - 24, height));
        Typeset(new Rect(0, 0, view.width - 24, height), body, 33, Print, alpha, false, TextAnchor.UpperCenter, true);
        GUI.EndScrollView();
        var choices = new[] { ("Поглотить", "absorb"), ("Сохранить", "keep") };
        for (var i = 0; i < choices.Length; i++)
        {
            var (label, action) = choices[i];
            BookButton(new Rect(sheet.x + 156 + i * 200, sheet.y + 652, 188, 54), label, 31, alpha, live, () => InventoryDecide(action));
        }
    }
}

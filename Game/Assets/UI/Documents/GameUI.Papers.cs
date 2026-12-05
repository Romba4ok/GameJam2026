using System.Collections.Generic;
using UnityEngine;

// Окна документов по макетам (tools/menu/prepare_papers.py): тёмная рамка с шестернями, пергаменты,
// газета, история болезни и досье. Рисуются в координатах своего макета и вписываются в любое место.
public partial class GameUI
{
    static readonly Color PaperGold = Hex("D9A35C"), PaperCream = Hex("EBD3A5"), PaperDim = Hex("A88A5E"), PaperInk = Hex("24160A");
    static readonly Dictionary<string, Texture2D> papers = new Dictionary<string, Texture2D>();

    static Texture2D PaperArt(string name)
    {
        if (!papers.TryGetValue(name, out var t) || !t) papers[name] = t = Resources.Load<Texture2D>("Papers/" + name);
        return t;
    }

    static bool Papered(LeafKind kind) => kind != LeafKind.Form && kind != LeafKind.Page && kind != LeafKind.Thing;
    static bool OnParchment(LeafKind kind) => kind == LeafKind.News || kind == LeafKind.Tomorrow || kind == LeafKind.Note || kind == LeafKind.Order;

    // Размер макета, в котором задана разметка, и место самого окна в нём.
    static Vector2 PaperSpace(LeafKind kind) => OnParchment(kind) ? new Vector2(1672, 941) : new Vector2(1536, 1024);

    static Rect PaperBounds(LeafKind kind) => kind == LeafKind.News || kind == LeafKind.Tomorrow ? new Rect(52, 24, 1570, 844)
        : kind == LeafKind.Note ? new Rect(108, 20, 1424, 836) : kind == LeafKind.Order ? new Rect(108, 20, 1444, 836)
        : kind == LeafKind.Case ? new Rect(22, 12, 1500, 1000) : new Rect(48, 70, 1466, 902);

    static void Art(string name, float x, float y, float alpha, float scale = 1f)
    {
        var t = PaperArt(name);
        if (t) Picture(t, new Rect(x, y, t.width * scale, t.height * scale), alpha);
    }

    static Texture2D Portraits(string name) => Resources.Load<Texture2D>("Investigation/" + name);

    // Крупнейший кегль печатного шрифта, при котором текст помещается.
    int Sized(string content, Rect area, int largest)
    {
        var size = largest;
        while (size > 14 && Serif(size, TextAnchor.UpperLeft, true).CalcHeight(new GUIContent(content), area.width) > area.height) size -= 2;
        return size;
    }

    void Fitted(Rect area, string content, int largest, Color color, float alpha, TextAnchor anchor = TextAnchor.UpperLeft, bool bold = false) =>
        Typeset(area, content, Sized(content, area, largest), color, alpha, bold, anchor, true);

    void WindowHead(string heading, float alpha)
    {
        Art("window", 0, 0, alpha);
        Typeset(new Rect(300, 136, 936, 80), heading, 62, PaperGold, alpha, true);
        Art("rule_title", 130, 220, alpha);
    }

    void Rule(float x, float y, float width, float alpha)
    {
        Fill(new Rect(x, y, width, 2), new Color(PaperDim.r, PaperDim.g, PaperDim.b, 0.55f * alpha));
        Picture(HudArt("ornament_diamond"), new Rect(x + width / 2 - 12, y - 11, 24, 24), alpha);
    }

    void Badge(string content, float alpha)
    {
        var box = new Rect(1070, 262, 350, 44);
        Fill(box, new Color(0.05f, 0.04f, 0.03f, 0.9f * alpha));
        Border(box, PaperGold, alpha * 0.8f);
        Typeset(box, content, Sized(content, new Rect(0, 0, 330, 30), 21), PaperCream, alpha);
    }

    // Содержимое листа в координатах его макета. fresh — вещь только что взята.
    void PaperBody(Leaf page, float alpha, bool fresh)
    {
        switch (page.kind)
        {
            case LeafKind.Photo:
                WindowHead(page.head, alpha);
                Art("flower", 975, 480, alpha);
                Art("photo_girl", 148, 214, alpha);
                Fill(new Rect(675, 322, 2, 380), new Color(PaperDim.r, PaperDim.g, PaperDim.b, 0.7f * alpha));
                Fitted(new Rect(725, 330, 680, 160), page.body, 38, PaperCream, alpha);
                Art("ornament", 750, 488, alpha);
                break;
            case LeafKind.Letter:
                WindowHead(page.head, alpha);
                Art("flower", 975, 480, alpha * 0.7f);
                Lying(ItemIcon("doc_letter"), new Rect(170, 320, 460, 420), alpha, 12f);
                Fill(new Rect(675, 300, 2, 480), new Color(PaperDim.r, PaperDim.g, PaperDim.b, 0.7f * alpha));
                Typeset(new Rect(725, 262, 680, 40), page.sub, 28, PaperDim, alpha, false, TextAnchor.MiddleRight);
                var letter = new Rect(725, 320, 680, 270);
                Write(letter, page.body, Fitting(page.body, letter, page.more != null ? 54 : 40), PaperCream, alpha);
                Write(new Rect(725, 592, 680, 60), page.sign, 36, PaperCream, alpha, TextAnchor.UpperRight);
                Art("ornament", 790, page.more != null ? 545 : 650, alpha);
                Fitted(new Rect(725, page.more != null ? 630 : 715, 680, 80), page.note, 28, PaperDim, alpha, TextAnchor.UpperCenter);
                break;
            case LeafKind.Medical:
                WindowHead(page.head, alpha);
                Art("caduceus", 1180, 330, alpha);
                Art("portrait_arthur", 128, 258, alpha);
                Rule(540, 292, 780, alpha);
                Typeset(new Rect(565, 312, 210, 46), "Пациент:", 36, PaperGold, alpha, false, TextAnchor.MiddleLeft);
                Typeset(new Rect(780, 312, 460, 46), page.rows[0].value, 36, PaperCream, alpha, false, TextAnchor.MiddleLeft);
                Rule(540, 372, 700, alpha);
                Typeset(new Rect(565, 400, 240, 46), "Даты смерти:", 33, PaperGold, alpha, false, TextAnchor.MiddleLeft);
                for (var i = 1; i < page.rows.Length; i++)
                {
                    var y = 394 + i * 60;
                    Typeset(new Rect(750, y, 36, 44), "†", 40, PaperGold, alpha, true);
                    Typeset(new Rect(805, y, 420, 44), page.rows[i].value, 33, PaperCream, alpha, false, TextAnchor.MiddleLeft);
                    Fill(new Rect(755, y + 50, 470, 1.5f), new Color(PaperDim.r, PaperDim.g, PaperDim.b, 0.45f * alpha));
                }
                Rule(540, 650, 780, alpha);
                Fitted(new Rect(565, 668, 760, 72), page.note, 27, PaperCream, alpha, TextAnchor.MiddleCenter);
                if (fresh) Typeset(new Rect(1080, 140, 340, 40), "Получено", 22, PaperDim, alpha, false, TextAnchor.MiddleRight);
                break;
            case LeafKind.Lab:
                WindowHead(page.head, alpha);
                Art("lab_book", 72, 240, alpha);
                Art("lab_brain", 1136, 470, alpha);
                Art("ornament", 690, 258, alpha);
                var quote = new Rect(580, 325, 830, 190);
                Fitted(quote, "<i>" + page.body + "</i>", 36, PaperCream, alpha);
                Art("ornament", 690, 520, alpha);
                Fitted(new Rect(610, 590, 500, 200), page.note, 26, PaperDim, alpha);
                break;
            case LeafKind.Dossier:
                WindowHead(page.head, alpha);
                const float k = 0.88f;
                Art("dossier", 269, 244, alpha, k);
                Fitted(new Rect(269 + 424 * k, 244 + 108 * k, 650 * k, 128 * k), "<i>" + page.body + "</i>", 30, PaperInk, alpha);
                Typeset(new Rect(269 + 424 * k, 244 + 236 * k, 650 * k, 30), "— " + page.sub, 21, PaperInk, alpha * 0.75f, false, TextAnchor.MiddleRight);
                break;
            case LeafKind.Case:
                Art("case", 22, 12, alpha);
                Typeset(new Rect(300, 128, 940, 38), page.body, Sized(page.body, new Rect(0, 0, 940, 38), 28), PaperCream, alpha);
                Typeset(new Rect(847, 304, 400, 28), "(≈ 60 сек.). Подозрение на нарушение", 20, PaperCream, alpha, false, TextAnchor.MiddleLeft);
                Typeset(new Rect(151, 510, 400, 28), "временного отрезка (≈ 60 сек.).", 20, PaperCream, alpha, false, TextAnchor.MiddleLeft);
                Typeset(new Rect(487, 353, 270, 28), "Неврология (камера 13)", 20, PaperCream, alpha, false, TextAnchor.MiddleLeft);
                break;
            case LeafKind.News:
                Art("news", 52, 24, alpha);
                Typeset(new Rect(560, 192, 570, 30), page.sub, 23, PaperInk, alpha);
                Fitted(new Rect(524, 262, 308, 176), page.head.ToUpper(), 44, PaperInk, alpha, TextAnchor.MiddleLeft, true);
                Fitted(new Rect(520, 472, 312, 180), page.body, 24, PaperInk, alpha);
                Fitted(new Rect(915, 310, 510, 160), "«" + page.fresh + "».", 40, PaperInk, alpha, TextAnchor.MiddleCenter);
                break;
            case LeafKind.Tomorrow:
                Art("news", 52, 24, alpha);
                var red = Hex("7A1A14");
                Typeset(new Rect(560, 192, 570, 30), page.sub, 23, PaperInk, alpha);
                Typeset(new Rect(520, 262, 316, 62), "ЗАВТРА", 56, red, alpha, true);
                Fill(new Rect(540, 326, 276, 4), new Color(red.r, red.g, red.b, 0.9f * alpha));
                Typeset(new Rect(520, 340, 316, 30), "дата ещё не наступила", 22, red, alpha);
                Fitted(new Rect(520, 392, 316, 70), page.head.ToUpper(), 46, PaperInk, alpha, TextAnchor.MiddleCenter, true);
                Fitted(new Rect(520, 480, 316, 150), page.body, 26, PaperInk, alpha, TextAnchor.UpperCenter);
                Fill(new Rect(146, 262, 340, 424), new Color(PaperInk.r, PaperInk.g, PaperInk.b, 0.92f * alpha));
                Picture(Portraits("portrait_eleanor"), new Rect(152, 268, 328, 362), alpha);
                Typeset(new Rect(150, 636, 332, 44), "Элеонора Уорд", 30, PaperCream, alpha);
                Fitted(new Rect(915, 296, 510, 180), "«" + page.fresh + "».", 40, PaperInk, alpha, TextAnchor.MiddleCenter);
                // Снимок: констебль проступает на глазах, пока лист в руках впервые.
                var there = S.Has("photo_changed") ? 1f : Mathf.Clamp01((Time.unscaledTime - leafAt - 1.6f) / 2.2f);
                Fill(new Rect(915, 506, 510, 300), new Color(PaperInk.r, PaperInk.g, PaperInk.b, 0.94f * alpha));
                Picture(PaperArt("portrait_arthur"), new Rect(955, 514, 190, 220), alpha);
                Picture(Portraits("portrait_constable"), new Rect(1195, 514, 200, 220), alpha * there);
                Fitted(new Rect(927, 738, 486, 64), there < 1f ? "Снимок у собора: из переулка выходите вы. Один." : "Рядом с вами проступил констебль. Минуту назад его не было.", 25, PaperCream, alpha, TextAnchor.MiddleCenter);
                break;
            case LeafKind.Note:
            case LeafKind.Order:
                var note = page.kind == LeafKind.Note;
                Art(note ? "note" : "order", 108, 20, alpha);
                Write(new Rect(440, 165, 800, 95), page.head, OneLine(page.head, 760, 58), PaperInk, alpha, TextAnchor.MiddleCenter);
                var text = note ? new Rect(495, 325, 740, 270) : new Rect(525, 350, 860, 160);
                Write(text, page.body, Fitting(page.body, text, 44), PaperInk, alpha, note ? TextAnchor.UpperCenter : TextAnchor.UpperLeft);
                if (!note)
                {
                    Write(new Rect(1075, 505, 320, 76), page.sign, OneLine(page.sign, 300, 44), PaperInk, alpha, TextAnchor.LowerCenter);
                    Fill(new Rect(1075, 586, 320, 2.5f), new Color(PaperInk.r, PaperInk.g, PaperInk.b, 0.85f * alpha));
                }
                Fitted(new Rect(525, note ? 612 : 625, 700, 80), page.note, 27, PaperInk, alpha * 0.85f, TextAnchor.UpperCenter);
                break;
        }
        if (OnParchment(page.kind)) return;
        // У истории болезни кнопка уже нарисована в макете.
        if (page.kind != LeafKind.Case)
        {
            var low = page.kind == LeafKind.Medical ? 750 : 832;
            Art("button", 172, low, alpha);
            Typeset(new Rect(172, low, 1194, 74), "Закрыть", 36, PaperCream, alpha);
        }
    }

    // Вписывает лист в место target (инвентарь) — те же координаты, что и в большом окне.
    void DrawPaper(Leaf page, Rect target, float alpha, bool fresh)
    {
        var bounds = PaperBounds(page.kind);
        var scale = Mathf.Min(target.width / bounds.width, target.height / bounds.height);
        var offset = target.center - bounds.center * scale;
        var old = GUI.matrix;
        GUI.matrix = old * Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(scale, scale, 1));
        PaperBody(page, alpha, fresh);
        GUI.matrix = old;
    }

    static Matrix4x4 Centred(Vector2 space)
    {
        var scale = Mathf.Min(Screen.width / space.x, Screen.height / space.y);
        return Matrix4x4.TRS(new Vector3((Screen.width - space.x * scale) / 2, (Screen.height - space.y * scale) / 2), Quaternion.identity, new Vector3(scale, scale, 1));
    }

    void DrawPaperWindow(float alpha)
    {
        var old = GUI.matrix;
        GUI.matrix = Centred(PaperSpace(leaf.kind));
        PaperBody(leaf, alpha, leafNew);
        if (leaf.more != null) KeyButton(new Vector2(1065, 756), "Пробел", "Читать целиком", alpha, Unfold);
        if (OnParchment(leaf.kind))
        {
            if (leafNew) KeyButton(new Vector2(720, 895), "E", "Взять", alpha, CloseDocument);
            KeyButton(new Vector2(leafNew ? 945 : 836, 895), "Esc", "Закрыть", alpha, CloseDocument);
            Art("ornament", 120, 868, alpha * 0.7f, 0.9f);
            Art("ornament", 1060, 868, alpha * 0.7f, 0.9f);
        }
        else
        {
            var hot = leaf.kind == LeafKind.Case ? new Rect(142, 910, 1253, 50) : new Rect(172, leaf.kind == LeafKind.Medical ? 750 : 832, 1194, 74);
            if (hot.Contains(Event.current.mousePosition)) Fill(hot, new Color(1f, 0.8f, 0.45f, 0.1f * alpha));
            if (Hit(hot, true))
            {
                M.Sounds.Press();
                CloseDocument();
            }
        }
        if (ClickedOutside(PaperBounds(leaf.kind), leafAt)) CloseDocument();
        GUI.matrix = old;
    }

    // Клавиша в рамке и подпись действия; по ним можно и щёлкнуть.
    void KeyButton(Vector2 centre, string key, string label, float alpha, System.Action press, int size = 28)
    {
        var cap = key.Length > 3 ? 108f : key.Length > 1 ? 66f : 48f;
        var wide = cap + 14 + Serif(size, TextAnchor.MiddleLeft).CalcSize(new GUIContent(label)).x;
        var all = new Rect(centre.x - wide / 2 - 12, centre.y - 30, wide + 24, 60);
        var over = all.Contains(Event.current.mousePosition);
        if (over) Fill(all, new Color(1f, 0.8f, 0.45f, 0.12f * alpha));
        var box = new Rect(centre.x - wide / 2, centre.y - 22, cap, 44);
        Fill(box, new Color(0.07f, 0.05f, 0.03f, 0.9f * alpha));
        Border(box, PaperGold, alpha * 0.9f);
        Typeset(box, key, size - 4, PaperCream, alpha, true);
        Typeset(new Rect(box.xMax + 14, centre.y - 24, wide, 48), label, size, over ? Color.white : PaperCream, alpha, false, TextAnchor.MiddleLeft);
        if (Hit(all, true))
        {
            M.Sounds.Press();
            press();
        }
    }
}

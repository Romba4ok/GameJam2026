using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Доска расследования: улики из инвентаря на деревянной доске, красные нити предположений, изучение и вывод.
public partial class GameUI
{
    const float BoardLeaves = 0.28f;

    string boardPick = "", boardFrom = "", boardView = ""; // окно поверх доски: "details", "choose", "result"
    string boardHeld = "", boardOver = "", boardSaid = "";
    float boardOpened = -9f, boardLeaving = -1f, boardViewAt = -9f, boardSolvedAt = -99f, boardSaidUntil;
    bool boardDragged, boardPulling;
    Vector2 boardPressed, boardGrab, boardMouse, boardScroll;
    (string a, string b, bool confirmed) boardNear;
    ConclusionResult boardResult;
    string boardNews = "";
    GUIStyle boardShade;
    static Material boardInk;
    readonly HashSet<string> boardChecked = new HashSet<string>();
    readonly Dictionary<string, float> boardFresh = new Dictionary<string, float>(), boardTied = new Dictionary<string, float>();
    readonly List<string> boardUnheard = new List<string>();

    public string BoardSelected => boardPick;
    public string BoardLinking => boardFrom;
    public string BoardView => boardView;
    public ICollection<string> BoardChecked => boardChecked;
    public bool BoardSettled => Panel == "board" && boardLeaving < 0 && Time.unscaledTime - boardOpened >= 0.65f;
    public List<string> BoardCards => BoardNotes.Cards(S.Inventory);
    public bool BoardCanConclude
    {
        get
        {
            var open = Investigation.All.Where(c => !S.Has(c.flag)).ToList();
            return open.Count > 0 && BoardCards.Count(BoardNotes.Proof) >= open.Min(c => c.evidence.Length);
        }
    }
    bool BoardLive => Panel == "board" && boardLeaving < 0;
    bool BoardFree => BoardLive && boardView == "";

    public Rect BoardCardRect(string id) => BoardRects(BoardCards)[id];

    Dictionary<string, Rect> BoardRects(List<string> cards)
    {
        var rects = BoardLayout.Arrange(cards);
        foreach (var id in cards)
            if (S.Board.Places.TryGetValue(id, out var share)) rects[id] = BoardLayout.Clamped(BoardLayout.Point(share), rects[id].size);
        return rects;
    }

    void BoardOpened()
    {
        var now = Time.unscaledTime;
        boardOpened = now;
        boardLeaving = -1f;
        boardSolvedAt = -99f;
        boardFrom = boardView = boardHeld = boardOver = "";
        boardDragged = boardPulling = false;
        boardNear = default;
        boardFresh.Clear();
        boardTied.Clear();
        boardUnheard.Clear();
        var cards = BoardCards;
        foreach (var id in cards.Where(id => !S.Board.Seen.Contains(id)).ToList())
        {
            boardFresh[id] = now + 0.45f + 0.14f * boardFresh.Count; // новые улики ложатся на доску по одной
            boardUnheard.Add(id);
            S.Board.Seen.Add(id);
        }
        if (boardFresh.Count > 0) S.BoardChanged();
        if (!cards.Contains(boardPick)) boardPick = cards.Contains("pocket_watch") ? "pocket_watch" : cards.FirstOrDefault() ?? "";
        Sounds.Play(Sfx.BookOpen);
    }

    public void BoardSelect(string id)
    {
        if (!BoardFree || id == boardPick || !BoardCards.Contains(id)) return;
        boardPick = id;
        M.Sounds.Press();
    }

    // Щелчок по кнопке: начать нить, отменить на той же кнопке или закрепить на другой.
    public void BoardPin(string id)
    {
        if (!BoardFree || !BoardCards.Contains(id)) return;
        if (boardFrom == "")
        {
            boardFrom = boardPick = id;
            Sounds.Play(Sfx.Pin);
        }
        else if (boardFrom == id) boardFrom = "";
        else BoardTie(boardFrom, id);
    }

    public bool BoardTie(string a, string b)
    {
        if (!BoardFree) return false;
        boardFrom = "";
        if (!S.Board.Link(a, b, S.Inventory, S.Flags))
        {
            BoardSay("Эти улики уже связаны.");
            return false;
        }
        boardTied[BoardNotes.Key(a, b)] = Time.unscaledTime;
        boardPick = b;
        S.BoardChanged();
        Sounds.Play(Sfx.Thread);
        return true;
    }

    public bool BoardCut(string a, string b)
    {
        if (!BoardFree) return false;
        if (!S.Board.Unlink(a, b, S.Flags))
        {
            BoardSay("Подтверждённую связь не снять.");
            return false;
        }
        S.BoardChanged();
        Sounds.Play(Sfx.Creak);
        return true;
    }

    public void BoardMove(string id, Vector2 centre)
    {
        if (!BoardFree || !BoardCards.Contains(id)) return;
        S.Board.Places[id] = BoardLayout.Share(BoardLayout.Clamped(centre, BoardCardRect(id).size).center);
        S.BoardChanged();
    }

    public void BoardInspect(string id)
    {
        if (!BoardFree || !BoardCards.Contains(id)) return;
        boardPick = id;
        boardFrom = "";
        BoardShow("details");
    }

    void BoardShow(string view)
    {
        boardView = view;
        boardViewAt = Time.unscaledTime;
        boardScroll = Vector2.zero;
        Sounds.Play(Sfx.Paper);
    }

    // Окно вывода: заранее отмечены выбранная улика и всё, что игрок связал с ней нитями.
    public void BoardAskConclusion()
    {
        if (!BoardFree || !BoardCanConclude) return;
        boardFrom = "";
        boardChecked.Clear();
        boardChecked.UnionWith(S.Board.Group(boardPick, S.Inventory, S.Flags).Where(BoardNotes.Proof));
        BoardShow("choose");
    }

    public void BoardCheck(string id)
    {
        if (!BoardLive || boardView != "choose" || !BoardNotes.Proof(id) || S.Inventory.Count(id) == 0) return;
        if (!boardChecked.Remove(id)) boardChecked.Add(id);
        M.Sounds.Press();
    }

    public bool BoardSubmit()
    {
        if (!BoardLive || boardView != "choose" || boardChecked.Count < 2) return false;
        var before = Time.unscaledTime;
        boardResult = S.Conclude(boardChecked.ToList());
        // Уведомления на доске не рисуются, поэтому полученное за вывод показывается в самом окне.
        boardNews = string.Join("\n", notices.Where(n => n.until >= before + 4.9f).Select(n => n.text));
        BoardShow("result");
        Sounds.Play(boardResult.ok ? Sfx.Toll : Sfx.Empty);
        return boardResult.ok;
    }

    // Esc и «Назад»: сначала отменяется нить, потом закрывается окно, потом сама доска.
    public void BoardBack()
    {
        if (!BoardLive) return;
        if (boardFrom != "")
        {
            boardFrom = "";
            return;
        }
        if (boardView != "")
        {
            if (boardView == "result" && boardResult.ok) boardSolvedAt = Time.unscaledTime;
            boardView = "";
            Sounds.Play(Sfx.Paper);
            return;
        }
        boardLeaving = Time.unscaledTime;
        Sounds.Play(Sfx.BookClose);
    }

    void BoardSay(string text)
    {
        boardSaid = text;
        boardSaidUntil = Time.unscaledTime + 2.5f;
    }

    void UpdateBoard()
    {
        var now = Time.unscaledTime;
        if (boardLeaving >= 0)
        {
            if (now - boardLeaving >= BoardLeaves) Close(); // пока доска гаснет, управление ещё у неё
            return;
        }
        for (var i = boardUnheard.Count - 1; i >= 0; i--)
            if (now >= boardFresh[boardUnheard[i]])
            {
                boardUnheard.RemoveAt(i);
                Sounds.Play(Sfx.Pin);
            }
        if (Controls.Down("pause"))
        {
            BoardBack();
            return;
        }
        if (boardView != "") return;
        var cards = BoardCards;
        if (cards.Count == 0) return;
        bool Key(KeyCode a, KeyCode b) => Input.GetKeyDown(a) || Input.GetKeyDown(b);
        var step = Key(KeyCode.RightArrow, KeyCode.D) || Key(KeyCode.DownArrow, KeyCode.S) ? 1 : Key(KeyCode.LeftArrow, KeyCode.A) || Key(KeyCode.UpArrow, KeyCode.W) ? -1 : 0;
        if (step != 0)
        {
            // Порядок обхода — как лежат карточки: столбцами слева направо.
            var rects = BoardRects(cards);
            var order = cards.OrderBy(id => rects[id].center.x).ThenBy(id => rects[id].center.y).ToList();
            BoardSelect(order[(order.IndexOf(boardPick) + step + order.Count) % order.Count]);
        }
        if (Key(KeyCode.Return, KeyCode.KeypadEnter)) BoardInspect(boardPick);
        if (Input.GetKeyDown(KeyCode.Space)) BoardPin(boardPick);
    }

    static Texture2D BoardArt(string name)
    {
        var key = "investigation/" + name;
        if (!sprites.TryGetValue(key, out var t) || !t) sprites[key] = t = Resources.Load<Texture2D>("Investigation/" + name);
        return t;
    }

    static float BoardAngle(string id) => id == "pocket_watch" ? 0f : (id.Sum(c => c) % 7 - 3) * 0.7f;
    static Vector2 BoardPinAt(string id, Rect rect) => rect.center + (Vector2)(Quaternion.Euler(0, 0, BoardAngle(id)) * new Vector3(0, 13f - rect.height / 2f));
    static Rect Grown(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + by * 2, r.height + by * 2);

    // Мышь на самой доске: выбор, перетаскивание, нити. Окна и нижние кнопки обрабатываются отдельно.
    void BoardInput(List<string> cards, Dictionary<string, Rect> rects, List<(string a, string b, bool confirmed)> threads)
    {
        var control = GUIUtility.GetControlID(FocusType.Passive);
        var e = Event.current;
        var type = e.GetTypeForControl(control);
        var mouse = e.mousePosition;
        if (type == EventType.Repaint || e.isMouse) boardMouse = mouse;
        var pin = cards.LastOrDefault(id => Vector2.Distance(BoardPinAt(id, rects[id]), mouse) < 24f) ?? "";
        var card = pin != "" ? pin : cards.LastOrDefault(id => rects[id].Contains(mouse)) ?? "";
        var near = default((string a, string b, bool confirmed));
        if (pin == "" && BoardFree && boardFrom == "" && boardHeld == "")
        {
            var closest = 10f;
            foreach (var t in threads)
            {
                var distance = BoardLayout.Distance(mouse, BoardLayout.Thread(BoardPinAt(t.a, rects[t.a]), BoardPinAt(t.b, rects[t.b])));
                if (distance >= closest) continue;
                closest = distance;
                near = t;
            }
        }
        if (type == EventType.Repaint)
        {
            boardNear = near;
            var over = BoardFree && boardHeld == "" ? card : "";
            if (over != boardOver && over != "") M.Sounds.Hover(); // один щелчок при заходе на карточку
            boardOver = over;
        }
        else if (type == EventType.MouseDown && BoardFree && e.button == 1)
        {
            if (boardFrom != "") boardFrom = "";
            else if (near.a != null) BoardCut(near.a, near.b);
            e.Use();
        }
        else if (type == EventType.MouseDown && BoardFree && e.button == 0)
        {
            if (card == "")
            {
                boardFrom = "";
                return; // щелчок мимо карточек отдаётся кнопкам
            }
            if (pin != "" || boardFrom != "")
            {
                boardPulling = boardFrom == "";
                BoardPin(card);
                GUIUtility.hotControl = control;
            }
            else if (e.clickCount == 2 && card == boardPick) BoardInspect(card);
            else
            {
                BoardSelect(card);
                boardHeld = card;
                boardPressed = mouse;
                boardGrab = rects[card].center - mouse;
                GUIUtility.hotControl = control;
            }
            e.Use();
        }
        else if (type == EventType.MouseDrag && GUIUtility.hotControl == control)
        {
            if (boardHeld != "" && BoardFree && rects.ContainsKey(boardHeld))
            {
                if (!boardDragged && Vector2.Distance(mouse, boardPressed) > 8f)
                {
                    boardDragged = true;
                    Sounds.Play(Sfx.Paper);
                }
                if (boardDragged) S.Board.Places[boardHeld] = BoardLayout.Share(BoardLayout.Clamped(mouse + boardGrab, rects[boardHeld].size).center);
            }
            e.Use();
        }
        else if (type == EventType.MouseUp && GUIUtility.hotControl == control)
        {
            if (boardPulling && boardFrom != "" && card != "" && card != boardFrom) BoardTie(boardFrom, card); // нить можно и протянуть, не отпуская
            if (boardDragged)
            {
                S.BoardChanged();
                Sounds.Play(Sfx.Pin);
            }
            boardHeld = "";
            boardDragged = boardPulling = false;
            GUIUtility.hotControl = 0;
            e.Use();
        }
    }

    void DrawBoard()
    {
        var now = Time.unscaledTime;
        var since = now - boardOpened;
        var stay = boardLeaving < 0 ? 1f : 1f - Mathf.Clamp01((now - boardLeaving) / BoardLeaves);
        float At(float from, float to) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from / 1000f, to / 1000f, since)) * stay;
        var live = boardLeaving < 0 && since >= 0.45f;
        var plain = live && boardView == "";
        var old = GUI.matrix;

        GUI.matrix = Matrix4x4.identity;
        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.02f, 0.025f, 0.03f, 0.92f * At(0, 100)));
        if (Event.current.type == EventType.Repaint) DrawLibrary(At(100, 250));
        var fit = BoardLayout.Frame(Screen.width, Screen.height);
        var frame = Matrix4x4.TRS(new Vector3(fit.x, fit.y), Quaternion.identity, new Vector3(fit.width / BoardLayout.Width, fit.height / BoardLayout.Height, 1));
        GUI.matrix = frame;

        var cards = BoardCards;
        var rects = BoardRects(cards);
        if (boardHeld != "" && cards.Remove(boardHeld)) cards.Add(boardHeld); // поднятая карточка лежит поверх
        var threads = S.Board.Threads(S.Inventory, S.Flags);
        if (live || boardHeld != "" || boardPulling) BoardInput(cards, rects, threads);

        var head = At(110, 260);
        Picture(BookArt("line_left"), new Rect(262, 50, 274, 24), head);
        Picture(BookArt("line_right"), new Rect(1384, 50, 274, 24), head);
        Words(new Rect(460, 12, 1000, 90), "Доска расследования", 78, Cream, head);
        Picture(BoardArt("title_rule"), new Rect(650, 105, 620, 20), head);

        // Доска приближается, затем проступают карточки, нити и кнопки.
        var board = At(200, 400);
        var settle = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.2f, 0.4f, since));
        var middle = new Vector3(BoardLayout.Board.center.x, BoardLayout.Board.center.y);
        var size = Mathf.Lerp(0.97f, 1f, settle);
        var seat = frame * Matrix4x4.TRS(middle + new Vector3(0, (1 - settle) * 18f), Quaternion.identity, new Vector3(size, size, 1)) * Matrix4x4.Translate(-middle);
        GUI.matrix = seat;
        Picture(BoardArt("board"), Grown(BoardLayout.Board, 30), board);

        var solved = boardView == "result" && boardResult.ok || now - boardSolvedAt < 3.5f ? Investigation.All.FirstOrDefault(c => c.id == boardResult.id) : null;
        var shown = new Dictionary<string, float>();
        for (var i = 0; i < cards.Count; i++)
        {
            var id = cards[i];
            var alpha = At(300 + i * 12, 440 + i * 12);
            var arrive = boardFresh.TryGetValue(id, out var when) ? Mathf.SmoothStep(0, 1, (now - when) / 0.35f) : 1f;
            shown[id] = alpha * arrive;
            if (shown[id] <= 0) continue;
            var rect = rects[id];
            var lift = id == boardHeld && boardDragged ? 1f : 1f - arrive;
            var turned = seat * Matrix4x4.TRS(rect.center - new Vector2(0, lift * 12f), Quaternion.Euler(0, 0, BoardAngle(id)), Vector3.one * (1f + lift * 0.035f)) * Matrix4x4.Translate(-rect.center);
            GUI.matrix = turned;
            var picked = id == boardPick;
            var over = plain && id == boardOver;
            if (picked) Tinted(MenuArt("glow"), Grown(rect, rect.width * 0.28f), new Color(1f, 0.72f, 0.32f, shown[id] * (0.42f + 0.06f * Mathf.Sin(now * 2.1f))));
            BoardFace(id, rect, shown[id], lift, true, over ? 1.09f : 1f);
            if (over && !picked) Nine("slot_hover", Grown(rect, 4), 12, shown[id] * (boardFrom != "" ? 1f : 0.75f));
            var flare = solved != null && solved.evidence.Contains(id) ? 0.75f + 0.25f * Mathf.Sin(now * 6f) : 0f;
            if (boardFresh.TryGetValue(id, out when)) flare = Mathf.Max(flare, Mathf.Clamp01(1f - (now - when - 0.35f) / 1.6f) * arrive);
            if (over && boardFrom != "" && id != boardFrom) flare = Mathf.Max(flare, 0.7f);
            if (picked) flare = 1f;
            if (flare > 0) Nine("slot_selected", Grown(rect, 13), 30, shown[id] * flare);
        }

        GUI.matrix = seat;
        if (Event.current.type == EventType.Repaint) BoardThreads(seat, rects, threads, shown, At(400, 600), solved);
        if (boardFrom != "" && rects.ContainsKey(boardFrom) && Event.current.type == EventType.Repaint)
            BoardRope(seat, BoardLayout.Thread(BoardPinAt(boardFrom, rects[boardFrom]), boardMouse), 1f, 11f, Color.white);
        foreach (var id in cards)
        {
            var point = BoardPinAt(id, rects[id]);
            var big = plain && Vector2.Distance(boardMouse, point) < 24f || id == boardFrom ? 44f : 36f;
            if (id == boardFrom) Tinted(MenuArt("glow"), new Rect(point.x - 40, point.y - 40, 80, 80), new Color(1f, 0.75f, 0.35f, 0.9f * shown[id]));
            Picture(BoardArt("pin"), new Rect(point.x - big * 30f / 64f, point.y - big * 28f / 64f, big, big), shown[id]);
        }
        if (cards.Count == 0)
        {
            var note = At(350, 550);
            Picture(BookArt("sheet"), new Rect(610, 385, 700, 310), note);
            Typeset(new Rect(660, 440, 600, 60), "Расследование только начинается", 42, Print, note, true);
            Picture(BookArt("rule"), new Rect(720, 513, 480, 7), note);
            Typeset(new Rect(700, 540, 520, 100), "Исследуйте окружение, разговаривайте со свидетелями и собирайте улики.", 30, Soft, note, false, TextAnchor.UpperCenter, true);
        }
        GUI.matrix = frame;

        var buttons = At(400, 600);
        BookButton(BoardLayout.Back, "Назад", 42, buttons, plain, BoardBack);
        var ready = BoardCanConclude;
        if (ready) Picture(BookArt("tab_active"), Grown(BoardLayout.Conclude, 17), buttons);
        BookButton(BoardLayout.Conclude, "Сделать вывод", 46, buttons * (ready ? 1f : 0.5f), plain && ready, BoardAskConclusion);

        var hint = boardSaidUntil > now ? boardSaid : boardFrom != "" ? "Выберите вторую улику. Правая кнопка или Esc — отмена."
            : cards.Count > 0 ? "Двойной щелчок — изучить. Кнопка на карточке — нить. Карточки можно переставлять." : "";
        Words(new Rect(300, 988, 1120, 48), hint, 26, Faded, buttons * (boardSaidUntil > now || boardFrom != "" ? 1f : 0.75f));
        if (plain && boardHeld == "" && boardFrom == "")
        {
            if (!ready && BoardLayout.Conclude.Contains(boardMouse))
                BoardTip(Investigation.All.All(c => S.Has(c.flag)) ? "Все выводы уже сделаны" : "Необходимо собрать больше улик", new Vector2(1688, 925));
            else if (boardNear.a != null) BoardTip(boardNear.confirmed ? "Подтверждённая связь" : "Правая кнопка — снять нить", boardMouse - new Vector2(0, 34));
        }

        if (boardView != "")
        {
            var open = Mathf.SmoothStep(0, 1, (now - boardViewAt) / 0.2f) * stay;
            GUI.matrix = Matrix4x4.identity;
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, (boardView == "result" ? 0.45f : 0.68f) * open));
            GUI.matrix = frame * Matrix4x4.Translate(new Vector3(0, (1 - open) * 22f));
            if (boardView == "details") BoardDetails(open, live);
            else if (boardView == "choose") BoardChoose(open, live);
            else BoardVerdict(open, live);
        }
        GUI.matrix = old;
    }

    void BoardThreads(Matrix4x4 seat, Dictionary<string, Rect> rects, List<(string a, string b, bool confirmed)> threads, Dictionary<string, float> shown, float drawn, Conclusion solved)
    {
        var now = Time.unscaledTime;
        foreach (var (a, b, confirmed) in threads)
        {
            var alpha = Mathf.Min(shown[a], shown[b]);
            if (alpha <= 0) continue;
            var age = boardTied.TryGetValue(BoardNotes.Key(a, b), out var tied) ? now - tied : 9f;
            var wobble = Mathf.Sin(age * 46f) * Mathf.Exp(-13f * age) * 15f;
            var line = BoardLayout.Thread(BoardPinAt(a, rects[a]), BoardPinAt(b, rects[b]), wobble);
            var length = Mathf.Min(drawn, Mathf.Clamp01(age / 0.15f));
            var over = boardNear.a == a && boardNear.b == b;
            var proven = solved != null && solved.evidence.Contains(a) && solved.evidence.Contains(b);
            if (confirmed || over)
                BoardRope(seat, line, length, proven ? 30f : 22f, new Color(1f, 0.82f, 0.42f, alpha * (over ? 0.6f : proven ? 0.5f + 0.2f * Mathf.Sin(now * 6f) : 0.28f)));
            BoardRope(seat, line, length, confirmed ? 13f : 11f, new Color(1, 1, 1, alpha));
        }
    }

    // Шнур — одна лента вдоль ломаной: у отрезков общие вершины, поэтому нет ни щелей, ни тёмных стыков. Под ним такая же тень.
    void BoardRope(Matrix4x4 seat, Vector2[] line, float share, float width, Color tint)
    {
        if (!boardInk)
        {
            var shader = Resources.Load<Shader>("Investigation/BoardRope");
            if (shader) boardInk = new Material(shader) { mainTexture = BoardArt("thread"), hideFlags = HideFlags.HideAndDontSave };
        }
        if (!boardInk || share <= 0) return;
        var count = Mathf.Min(share, 1f) * (line.Length - 1);
        var points = new List<Vector2>();
        for (var i = 0; i < count; i++)
        {
            if (i == 0) points.Add(line[0]);
            points.Add(Vector2.Lerp(line[i], line[i + 1], Mathf.Min(1f, count - i)));
        }
        if (points.Count < 2) return;
        var plain = tint.r == 1f && tint.g == 1f && tint.b == 1f;
        GL.PushMatrix();
        GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
        boardInk.SetPass(0);
        for (var pass = plain ? 0 : 1; pass < 2; pass++)
        {
            var offset = pass == 0 ? new Vector2(3f, 7f) : Vector2.zero;
            var run = 0f;
            GL.Begin(GL.TRIANGLE_STRIP);
            GL.Color(pass == 0 ? new Color(0, 0, 0, tint.a * 0.42f) : tint);
            for (var i = 0; i < points.Count; i++)
            {
                if (i > 0) run += Vector2.Distance(points[i - 1], points[i]);
                var along = (points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)]).normalized;
                var side = new Vector2(-along.y, along.x) * width / 2f;
                for (var edge = 0; edge < 2; edge++)
                {
                    GL.TexCoord2(run / 40f, edge);
                    GL.Vertex(seat.MultiplyPoint3x4(points[i] + offset + (edge == 0 ? side : -side)));
                }
            }
            GL.End();
        }
        GL.PopMatrix();
    }

    static (string name, string note) BoardCaption(string id) =>
        id == "testimony_constable" ? ("Констебль Хейл", "показания") : id == "testimony_eleanor" ? ("Элеонора", "показания") :
        id == "testimony_witness" ? ("Свидетель из петли", "показания") : id == "photo_emily" ? ("Эмили", "фотография") : (ItemDb.Items[id].name, "");

    static string BoardPortrait(string id) =>
        id == "testimony_constable" ? "portrait_constable" : id == "testimony_eleanor" ? "portrait_eleanor" :
        id == "testimony_witness" ? "portrait_witness" : id == "photo_emily" ? "portrait_emily" : "";

    // Текст газеты в кавычках — её настоящий заголовок.
    static string BoardHeadline(string text)
    {
        int from = text.IndexOf('«'), to = text.LastIndexOf('»');
        return from >= 0 && to > from ? text.Substring(from + 1, to - from - 1) : "";
    }

    // Снимок заполняет рамку целиком без растяжения: лишнее обрезается по бокам или снизу.
    static void BoardCover(Texture2D texture, Rect area, float alpha, float light)
    {
        if (!texture || alpha <= 0 || Event.current.type != EventType.Repaint) return;
        var ratio = area.width / area.height / ((float)texture.width / texture.height);
        var part = ratio > 1 ? new Rect(0, 1 - 1 / ratio - (1 - 1 / ratio) * 0.2f, 1, 1 / ratio) : new Rect((1 - ratio) / 2, 0, ratio, 1);
        var old = GUI.color;
        GUI.color = new Color(light, light, light, alpha * old.a);
        GUI.DrawTextureWithTexCoords(area, texture, part);
        GUI.color = old;
    }

    // Одна карточка: бумага, изображение улики и подпись. Её же показывает окно изучения.
    void BoardFace(string id, Rect rect, float alpha, float lift, bool captioned, float light)
    {
        if (boardShade == null || !boardShade.normal.background)
            boardShade = new GUIStyle { border = new RectOffset(32, 32, 32, 32), normal = { background = BoardArt("shadow") } };
        var shade = Grown(rect, 15);
        shade.position += new Vector2(5 + lift * 10, 9 + lift * 18);
        Stamp(boardShade, shade, alpha * (0.85f - lift * 0.25f));
        var portrait = BoardPortrait(id);
        var item = ItemDb.Items[id];
        var paper = id == "doc_newspaper" ? "news" : portrait != "" || id == "pocket_watch" || id.StartsWith("echo_") ? "photo" : "paper";
        Picture(BoardArt(paper), Grown(rect, 4), alpha, light);

        var caption = captioned ? Mathf.Clamp(rect.height * 0.23f, 54f, 80f) : 18f;
        var area = new Rect(rect.x + rect.width * 0.065f, rect.y + 30, rect.width * 0.87f, rect.height - 30 - caption);
        if (portrait != "")
        {
            BoardCover(BoardArt(portrait), area, alpha, light);
            Border(area, new Color(0.16f, 0.1f, 0.05f), alpha * 0.85f);
        }
        else if (id == "doc_newspaper") BoardNewspaper(BoardHeadline(item.description), area, alpha);
        else if (id == "doc_commission") Picture(BoardArt("blueprint"), Fitted(BoardArt("blueprint"), Grown(area, 4)), alpha);
        else Lying(ItemIcon(id), area, alpha, 4f, light);

        if (!captioned) return;
        var (name, note) = BoardCaption(id);
        var size = rect.width >= 380 ? 34 : rect.width >= 300 ? 31 : rect.width >= 250 ? 27 : 21;
        if (note != "")
        {
            Typeset(new Rect(rect.x + 6, area.yMax + 2, rect.width - 12, size + 6), name, size, Print, alpha, true);
            Typeset(new Rect(rect.x + 6, area.yMax + size + 4, rect.width - 12, caption - size - 8), note, size - 6, Soft, alpha);
        }
        else Typeset(new Rect(rect.x + 8, area.yMax, rect.width - 16, caption - 6), name, size, Print, alpha, true, TextAnchor.MiddleCenter, true);
    }

    void BoardNewspaper(string headline, Rect area, float alpha)
    {
        var size = area.width >= 330 ? 29 : area.width >= 210 ? 22 : 17;
        var tall = TextHeight(headline, size, area.width);
        Typeset(new Rect(area.x, area.y, area.width, tall), headline, size, Print, alpha, true, TextAnchor.UpperCenter, true);
        var below = new Rect(area.x, area.y + tall + 4, area.width, area.height - tall - 4);
        Picture(BookArt("rule"), new Rect(below.x, below.y - 3, below.width, 6), alpha);
        below.yMin += 7;
        var wide = below.width > below.height * 1.25f;
        var picture = wide ? new Rect(below.x, below.y, below.width * 0.56f, below.height) : new Rect(below.x, below.y, below.width, below.height * 0.62f);
        var columns = wide ? new Rect(picture.xMax + 8, below.y, below.xMax - picture.xMax - 8, below.height) : new Rect(below.x, picture.yMax + 5, below.width, below.yMax - picture.yMax - 5);
        BoardCover(BoardArt("engraving"), picture, alpha, 1f);
        BoardCover(BoardArt("columns"), columns, alpha, 1f);
    }

    void BoardTip(string text, Vector2 at)
    {
        var style = Serif(24, TextAnchor.MiddleCenter);
        var w = style.CalcSize(new GUIContent(text)).x + 32;
        var box = new Rect(Mathf.Clamp(at.x - w / 2, 10, BoardLayout.Width - w - 10), at.y - 22, w, 44);
        Fill(box, new Color(0.06f, 0.07f, 0.07f, 0.95f));
        Border(box, Hex("98704A"), 1f);
        Words(box, text, 24, Cream, 1f);
    }

    static string BoardKind(string id) =>
        id.StartsWith("testimony_") ? "Показания" : id.StartsWith("echo_") ? "Эхо прошлого" : id.StartsWith("photo_") ? "Фотография" :
        ItemDb.Items[id].type == "document" ? "Документ" : ItemDb.Items[id].type == "magic" ? "Магический предмет" : "Улика";

    // Что игрок уже знает об улике: вид, настоящий текст, свои нити и доказанные выводы.
    string BoardFacts(string id)
    {
        var text = ItemDb.Items[id].description + "\n\nВид: " + BoardKind(id).ToLowerInvariant() + ".";
        var tied = S.Board.Threads(S.Inventory, S.Flags).Where(t => t.a == id || t.b == id)
            .Select(t => ItemDb.Items[t.a == id ? t.b : t.a].name).ToList();
        if (tied.Count > 0) text += "\nСвязано нитями: " + string.Join(", ", tied) + ".";
        foreach (var c in Investigation.All.Where(c => S.Has(c.flag) && c.evidence.Contains(id))) text += "\nПодтверждает вывод: " + c.title + ".";
        return text;
    }

    void BoardDetails(float alpha, bool live)
    {
        if (S.Inventory.Count(boardPick) == 0)
        {
            boardView = "";
            return;
        }
        var item = ItemDb.Items[boardPick];
        Picture(BookArt("sheet"), new Rect(500, 30, 920, 1025), alpha);
        BoardFace(boardPick, new Rect(735, 82, 450, 430), alpha, 1f, false, 1f);
        Typeset(new Rect(580, 535, 760, 70), item.name, item.name.Length > 22 ? 44 : 52, Print, alpha, true);
        Picture(BookArt("rule"), new Rect(720, 610, 480, 7), alpha);
        var body = BoardFacts(boardPick);
        var view = new Rect(610, 630, 700, 268);
        var height = TextHeight(body, 31, view.width - 24);
        boardScroll = GUI.BeginScrollView(view, boardScroll, new Rect(0, 0, view.width - 24, height));
        Typeset(new Rect(0, 0, view.width - 24, height), body, 31, Print, alpha, false, TextAnchor.UpperCenter, true);
        GUI.EndScrollView();
        BookButton(new Rect(835, 925, 250, 60), "Закрыть", 36, alpha, live, BoardBack);
    }

    void BoardChoose(float alpha, bool live)
    {
        Picture(BookArt("sheet"), new Rect(370, 25, 1180, 1035), alpha);
        Typeset(new Rect(460, 80, 1000, 80), "Сделать вывод", 58, Print, alpha, true);
        Picture(BoardArt("title_rule"), new Rect(650, 165, 620, 20), alpha);
        Typeset(new Rect(460, 192, 1000, 44), "Отметьте улики, которые вместе складываются в один вывод.", 30, Soft, alpha);
        var proofs = BoardCards.Where(BoardNotes.Proof).ToList();
        for (var i = 0; i < proofs.Count; i++)
        {
            var id = proofs[i];
            var rows = (proofs.Count + 1) / 2;
            var row = new Rect(475 + i / rows * 495, 262 + i % rows * 66, 475, 56);
            var on = boardChecked.Contains(id);
            var over = live && row.Contains(Event.current.mousePosition);
            Nine("tab", row, 12, alpha);
            if (on) Nine("tab_active", Grown(row, 12), 24, alpha);
            Words(new Rect(row.x, row.y - 3, row.width, row.height), ItemDb.Items[id].name, 28, on || over ? Color.Lerp(Cream, Color.white, 0.6f) : Faded, alpha);
            if (Hit(row, live)) BoardCheck(id);
        }
        var proven = string.Join("; ", Investigation.All.Where(c => S.Has(c.flag)).Select(c => c.title));
        if (proven != "") Typeset(new Rect(480, 800, 960, 70), "Уже доказано: " + proven + ".", 24, Soft, alpha, false, TextAnchor.MiddleCenter, true);
        var enough = boardChecked.Count >= 2;
        BookButton(new Rect(520, 895, 390, 66), "Подтвердить вывод", 36, alpha * (enough ? 1f : 0.5f), live && enough, () => BoardSubmit());
        BookButton(new Rect(950, 895, 450, 66), "Продолжить расследование", 34, alpha, live, BoardBack);
    }

    void BoardVerdict(float alpha, bool live)
    {
        if (boardResult.ok) Tinted(MenuArt("glow"), new Rect(430, 160, 1060, 760), new Color(1f, 0.72f, 0.34f, alpha * 0.55f));
        Picture(BookArt("sheet"), new Rect(535, 250, 850, 590), alpha);
        Typeset(new Rect(590, 300, 740, 70), boardResult.ok ? "Вывод" : "Расследование продолжается", boardResult.ok ? 58 : 46, Print, alpha, true);
        Picture(BoardArt("title_rule"), new Rect(650, 378, 620, 20), alpha);
        Typeset(new Rect(620, 405, 680, 150), boardResult.message, 38, Print, alpha, false, TextAnchor.MiddleCenter, true);
        Typeset(new Rect(620, 565, 680, 130), boardNews, 27, Soft, alpha, false, TextAnchor.MiddleCenter, true);
        BookButton(new Rect(735, 715, 450, 66), "Продолжить расследование", 34, alpha, live, BoardBack);
    }
}

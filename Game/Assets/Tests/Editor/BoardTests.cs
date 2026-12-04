using System;
using System.Linq;
using UnityEngine;
using static TestRunner;

public static class BoardTests
{
    public static (string, Action)[] Suites => new (string, Action)[] { ("board", NotesSuite), ("board-ui", LayoutSuite) };

    static void NotesSuite()
    {
        var s = new GameState();
        var board = s.Board;
        bool Link(string a, string b) => board.Link(a, b, s.Inventory, s.Flags);
        Check(BoardNotes.Cards(s.Inventory).Count == 0, "доска пуста, пока нет находок");
        s.Give("pocket_watch");
        s.Give("revolver");
        s.Give("testimony_constable");
        s.Give("testimony_eleanor");
        s.Give("testimony_eleanor");
        s.Inventory.Add("fragment", 3);
        Check(BoardNotes.Cards(s.Inventory).Count == 3, "на доске только найденные улики, по одной карточке");
        Check(!Link("testimony_constable", "testimony_constable"), "нельзя связать улику с самой собой");
        Check(!Link("testimony_constable", "echo_alley") && !Link("testimony_constable", "revolver") && !Link("testimony_constable", "нет"),
            "ненайденные и посторонние предметы не связываются");
        Check(Link("testimony_constable", "testimony_eleanor") && !Link("testimony_eleanor", "testimony_constable") && board.Links.Count == 1, "одна нить на пару");
        Check(board.Unlink("testimony_eleanor", "testimony_constable", s.Flags) && board.Links.Count == 0, "свою нить можно снять");

        s.Give("echo_alley");
        s.Give("doc_letter");
        Link("testimony_constable", "testimony_eleanor");
        Link("echo_alley", "testimony_eleanor");
        Link("doc_letter", "pocket_watch");
        var group = board.Group("testimony_constable", s.Inventory, s.Flags);
        Check(group.Count == 3 && !group.Contains("doc_letter"), "предположение — все улики, связанные нитями");
        var fragments = s.Inventory.Count("fragment");
        Check(!s.Conclude(new[] { "testimony_constable", "doc_letter" }).ok && s.Inventory.Count("fragment") == fragments && !s.Has("alibi_solved"), "ошибочный вывод ничего не меняет");
        Check(s.Conclude(group).ok && s.Inventory.Count("key_workshop") == 1, "вывод по связанным уликам принят");
        var rewarded = s.Inventory.Count("fragment");
        Check(!s.Conclude(group).ok && s.Inventory.Count("fragment") == rewarded, "повторный вывод не даёт награду");
        var threads = board.Threads(s.Inventory, s.Flags);
        Check(threads.Count(t => t.confirmed) == 2 && threads.Count == 3, "улики раскрытого вывода соединены подтверждёнными нитями");
        Check(!board.Unlink("testimony_constable", "testimony_eleanor", s.Flags) && !Link("testimony_constable", "echo_alley"), "подтверждённую связь не снять и не повторить");
        Check(board.Group("testimony_constable", s.Inventory, s.Flags).Count == 1, "доказанные нити не входят в новое предположение");

        board.Places["doc_letter"] = new Vector2(0.25f, 0.75f);
        board.Seen.Add("doc_letter");
        s.Inherit();
        Check(board.Links.Count == 3 && board.Places.Count == 1, "новый цикл не стирает доску");
        var copy = new GameState();
        copy.FromData(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.ToData())));
        Check(copy.Board.Threads(copy.Inventory, copy.Flags).Count == 3 && copy.Board.Links.Contains(BoardNotes.Key("pocket_watch", "doc_letter"))
            && Vector2.Distance(copy.Board.Places["doc_letter"], new Vector2(0.25f, 0.75f)) < 0.001f && copy.Board.Seen.Contains("doc_letter"),
            "нити и положение карточек восстанавливаются после загрузки");

        var old = new GameState();
        old.FromData(JsonUtility.FromJson<SaveData>("{\"version\":1,\"itemIds\":[\"doc_letter\"],\"itemCounts\":[1]}"));
        Check(old.Inventory.Count("doc_letter") == 1 && old.Board.Links.Count == 0 && old.Board.Places.Count == 0, "старое сохранение без доски грузится");
        old.FromData(JsonUtility.FromJson<SaveData>("{\"version\":1,\"itemIds\":[\"doc_letter\"],\"itemCounts\":[1],\"links\":[\"doc_letter\",\"a|b\",\"doc_letter|doc_letter\",null],"
            + "\"pinned\":[\"doc_letter\",\"fake\"],\"pinX\":[7,0.5],\"pinY\":[-3]}"));
        Check(old.Board.Links.Count == 0 && old.Board.Places.Count == 1 && old.Board.Places["doc_letter"] == new Vector2(1, 0), "испорченные записи доски отброшены или прижаты к краю");
        s.Reset();
        Check(board.Links.Count == 0 && board.Places.Count == 0 && board.Seen.Count == 0, "новая игра очищает доску");
    }

    static void LayoutSuite()
    {
        var art = new[] { "board", "paper", "photo", "news", "columns", "engraving", "blueprint", "pin", "thread", "shadow", "title_rule",
            "portrait_constable", "portrait_eleanor", "portrait_witness", "portrait_emily" };
        var lost = art.Where(n => !Resources.Load<Texture2D>("Investigation/" + n)).ToList();
        Check(lost.Count == 0, "все картинки доски на месте: " + string.Join(", ", lost));
        Check(Resources.Load<Shader>("Investigation/BoardRope"), "шейдер нити на месте");

        var all = ItemDb.Items.Keys.Where(BoardNotes.Belongs).ToList();
        all.Remove("pocket_watch");
        all.Insert(0, "pocket_watch");
        var area = BoardLayout.Inside;
        var clean = true;
        for (var n = 1; n <= all.Count; n++)
        {
            var rects = BoardLayout.Arrange(all.Take(n).ToList()).Values.ToList();
            clean &= rects.Count == n && rects.All(r => r.xMin >= area.xMin && r.xMax <= area.xMax && r.yMin >= area.yMin && r.yMax <= area.yMax)
                && rects.All(r => rects.Count(o => o.Overlaps(r)) == 1);
        }
        Check(clean, $"от 1 до {all.Count} карточек лежат внутри рамки без наложений");
        var papers = all.Where(id => id != "pocket_watch").Take(8).ToList();
        var without = BoardLayout.Arrange(papers.Take(3).ToList());
        Check(without.Count == 3 && without.Values.Distinct().Count() == 3, "раскладка без часов тоже не накладывается");
        var first = BoardLayout.Arrange(new[] { "pocket_watch", "testimony_constable", "doc_newspaper" });
        var more = BoardLayout.Arrange(new[] { "pocket_watch", "testimony_constable", "doc_newspaper", "testimony_eleanor" });
        Check(first.All(p => more[p.Key] == p.Value) && first["testimony_constable"].x < first["pocket_watch"].x && first["doc_newspaper"].x > first["pocket_watch"].x,
            "новая улика не двигает прежние; портреты слева, бумаги справа");

        var far = BoardLayout.Clamped(new Vector2(9000, -9000), new Vector2(290, 335));
        Check(far.xMax <= area.xMax && far.yMin >= area.yMin, "карточку не унести за рамку");
        Check(Vector2.Distance(BoardLayout.Point(BoardLayout.Share(new Vector2(700, 500))), new Vector2(700, 500)) < 0.01f, "положение в долях доски обратимо");
        var rope = BoardLayout.Thread(new Vector2(300, 200), new Vector2(900, 260));
        Check(rope[0] == new Vector2(300, 200) && Vector2.Distance(rope[rope.Length - 1], new Vector2(900, 260)) < 0.01f && rope[rope.Length / 2].y > 230
            && BoardLayout.Distance(rope[7], rope) < 0.01f && BoardLayout.Distance(new Vector2(600, 100), rope) > 50, "нить крепится к обеим кнопкам и провисает");

        foreach (var (w, h) in new[] { (1280, 720), (1366, 768), (1920, 1080), (2560, 1440), (3840, 2160), (1280, 1024), (2560, 1080) })
        {
            var frame = BoardLayout.Frame(w, h);
            var scale = frame.width / BoardLayout.Width;
            var screen = new Rect(-0.5f, -0.5f, w + 1, h + 1);
            bool Visible(Rect r) => screen.Contains(frame.position + r.min * scale) && screen.Contains(frame.position + r.max * scale);
            Check(Visible(BoardLayout.Board) && Visible(BoardLayout.Back) && Visible(BoardLayout.Conclude) && Visible(new Rect(650, 12, 620, 112)),
                $"{w}x{h}: заголовок, доска и кнопки в кадре");
        }
    }
}

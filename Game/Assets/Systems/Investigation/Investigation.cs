using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class Conclusion
{
    public string id, title, flag;
    public string[] evidence;
}

public struct ConclusionResult
{
    public bool ok;
    public string id, flag, message;
}

public static class Investigation
{
    public static readonly Conclusion[] All =
    {
        new Conclusion { id = "alibi", title = "Оба свидетеля правы: Хейл помнит прошлую петлю, Элеонора — эту ночь", flag = "alibi_reconstructed",
            evidence = new[] { "testimony_hale", "testimony_eleanor", "doc_chronology" } },
        new Conclusion { id = "newspapers", title = "Остановить машину и вернуть память — разные действия", flag = "emergency_protocol_understood",
            evidence = new[] { "doc_news_dead", "doc_news_fire", "doc_news_dawn" } },
    };

    // Только точное совпадение набора улик: никакой случайности.
    public static ConclusionResult Submit(ICollection<string> selected, Inventory inventory, ICollection<string> flags)
    {
        if (selected.Any(id => inventory.Count(id) == 0))
            return new ConclusionResult { message = "Этой улики у вас нет." };
        var best = 0;
        foreach (var c in All)
        {
            if (flags.Contains(c.flag)) continue;
            var matched = c.evidence.Count(selected.Contains);
            if (matched == c.evidence.Length && selected.Count == matched)
                return new ConclusionResult { ok = true, id = c.id, flag = c.flag, message = c.title };
            if (matched > best) best = matched;
        }
        return new ConclusionResult
        {
            message = best >= 2 ? "Связь есть, но набор неполон или в нём лишнее." : "Эти улики не складываются в вывод. Попробуйте иначе."
        };
    }
}

// Заметки сыщика на доске: нити, переставленные карточки и уже показанные улики. Сами улики лежат в инвентаре.
public class BoardNotes
{
    public readonly List<string> Links = new List<string>(); // "a|b", id по алфавиту
    public readonly Dictionary<string, Vector2> Places = new Dictionary<string, Vector2>(); // центр карточки в долях доски
    public readonly HashSet<string> Seen = new HashSet<string>();

    // На доску попадают документы, улики и карманные часы; к выводу прикладываются только первые два вида.
    public static bool Proof(string id) => id != null && ItemDb.Items.TryGetValue(id, out var item) && (item.type == "document" || item.type == "evidence");
    public static bool Belongs(string id) => id == "pocket_watch" || Proof(id);
    public static List<string> Cards(Inventory inventory) => inventory.Items.Keys.Where(Belongs).ToList();
    public static string Key(string a, string b) => string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a;

    // Улики одного раскрытого вывода связаны сюжетом: такую нить не снять и второй не натянуть.
    public static bool Confirmed(string a, string b, ICollection<string> flags) =>
        Investigation.All.Any(c => flags.Contains(c.flag) && c.evidence.Contains(a) && c.evidence.Contains(b));

    public bool Link(string a, string b, Inventory inventory, ICollection<string> flags)
    {
        if (a == b || !Belongs(a) || !Belongs(b) || inventory.Count(a) == 0 || inventory.Count(b) == 0 || Confirmed(a, b, flags) || Links.Contains(Key(a, b))) return false;
        Links.Add(Key(a, b));
        return true;
    }

    public bool Unlink(string a, string b, ICollection<string> flags) => !Confirmed(a, b, flags) && Links.Remove(Key(a, b));

    // Все видимые нити: подтверждённые сюжетом (цепочкой по уликам вывода) и предположения игрока.
    public List<(string a, string b, bool confirmed)> Threads(Inventory inventory, ICollection<string> flags)
    {
        var result = new List<(string, string, bool)>();
        var drawn = new HashSet<string>();
        void Add(string a, string b)
        {
            if (inventory.Count(a) > 0 && inventory.Count(b) > 0 && drawn.Add(Key(a, b))) result.Add((a, b, Confirmed(a, b, flags)));
        }
        foreach (var c in Investigation.All.Where(c => flags.Contains(c.flag)))
            for (var i = 1; i < c.evidence.Length; i++) Add(c.evidence[i - 1], c.evidence[i]);
        foreach (var key in Links) Add(key.Split('|')[0], key.Split('|')[1]);
        return result;
    }

    // Предположение игрока: улика и всё, что он сам связал с ней нитями.
    public List<string> Group(string id, Inventory inventory, ICollection<string> flags)
    {
        var group = new List<string>();
        if (inventory.Count(id) == 0) return group;
        group.Add(id);
        var own = Threads(inventory, flags).Where(t => !t.confirmed).ToList();
        for (var i = 0; i < group.Count; i++)
            foreach (var (a, b, _) in own)
            {
                var other = a == group[i] ? b : b == group[i] ? a : null;
                if (other != null && !group.Contains(other)) group.Add(other);
            }
        return group;
    }

    public void Clear()
    {
        Links.Clear();
        Places.Clear();
        Seen.Clear();
    }

    public void Write(SaveData d)
    {
        d.links.AddRange(Links);
        d.seen.AddRange(Seen);
        foreach (var p in Places)
        {
            d.pinned.Add(p.Key);
            d.pinX.Add(p.Value.x);
            d.pinY.Add(p.Value.y);
        }
    }

    // Файл сохранения мог быть изменён руками: берётся только то, что прошло бы и в игре.
    public void Read(SaveData d, Inventory inventory, ICollection<string> flags)
    {
        foreach (var key in d.links ?? new List<string>())
        {
            var ends = key?.Split('|');
            if (ends?.Length == 2) Link(ends[0], ends[1], inventory, flags);
        }
        Seen.UnionWith((d.seen ?? new List<string>()).Where(Belongs));
        var count = Mathf.Min(d.pinned?.Count ?? 0, Mathf.Min(d.pinX?.Count ?? 0, d.pinY?.Count ?? 0));
        for (var i = 0; i < count; i++)
            if (Belongs(d.pinned[i]) && !float.IsNaN(d.pinX[i] + d.pinY[i]))
                Places[d.pinned[i]] = new Vector2(Mathf.Clamp01(d.pinX[i]), Mathf.Clamp01(d.pinY[i]));
    }
}

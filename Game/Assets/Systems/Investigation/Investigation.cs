using System.Collections.Generic;
using System.Linq;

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
        new Conclusion { id = "alibi", title = "Констебль солгал о своём местонахождении", flag = "alibi_solved",
            evidence = new[] { "testimony_constable", "testimony_eleanor", "echo_alley" } },
        new Conclusion { id = "machine", title = "Артур связан с созданием временного механизма", flag = "machine_proven",
            evidence = new[] { "doc_commission", "doc_medical", "photo_emily" } },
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

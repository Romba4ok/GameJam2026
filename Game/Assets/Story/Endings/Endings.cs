using System.Collections.Generic;

public static class Endings
{
    public static readonly Dictionary<string, string[]> All = new Dictionary<string, string[]>
    {
        ["dawn"] = new[] { "Рассвет", "Артур тянет настоящий тормоз. Машина затихает, шестерни встают одна за другой.\n\nЛондон встречает рассвет. Дождь прекращается. Часы впервые за много ночей показывают обычное время." },
        ["last_sacrifice"] = new[] { "Последняя жертва", "Артур открывает аварийный протокол: колокол, песочные часы, луна, ключ. Машина отдаёт городу всё, что забрала.\n\nЦена — его собственное место в этой временной линии. Элеонора выходит из собора одна. В кабинете она находит его письмо и дописывает внизу: «На этот раз ты успел»." },
        ["midnight"] = new[] { "Снова полночь", "Артур позволяет Эмили договорить. «Папа, посмотри рисунок…»\n\nПрежде чем он успевает ответить, звучит тринадцатый удар. Экран темнеет. Снова дождь." },
    };

    // Рассвет и полночь доступны всегда после якорей: тупика без концовки не бывает.
    // Последняя жертва требует понять аварийный протокол: остановить машину и вернуть воспоминания — разные действия.
    public static List<string> Available(ICollection<string> flags)
    {
        var result = new List<string>();
        if (!flags.Contains("boss_defeated")) return result;
        result.Add("dawn");
        if (SacrificeKnown(flags)) result.Add("last_sacrifice");
        result.Add("midnight");
        return result;
    }

    public static bool SacrificeKnown(ICollection<string> flags) =>
        flags.Contains("emergency_protocol_understood") && flags.Contains("archive_cipher_complete");

    // Дополнительные события рассвета зависят от решений игрока.
    public static string Epilogue(string ending, ICollection<string> flags, Inventory inventory)
    {
        var text = All.TryGetValue(ending, out var e) ? e[1] : "";
        if (ending == "dawn")
        {
            text += flags.Contains("eleanor_warned")
                ? "\n\nЭлеонора сама распознала обман Первого Артура и успела перебраться на безопасную площадку."
                : "\n\nЭлеонора не знала, что правый рычаг ловушка. Артур успевает вытащить её из-под заслонки в последний миг.";
            if (flags.Contains("apprentice_saved"))
                text += "\n\nУтром приходит ученик часовщика с журналом опытов. Он согласен рассказать городу, что произошло.";
            if (inventory.Fate("memory_emily") == "keep" || inventory.Count("emily_drawing") > 0)
                text += "\n\nНа столе в кабинете лежит рисунок Эмили: человек в пальто и девочка держат огромные часы. «Папа, не опаздывай».";
        }
        if (ending == "last_sacrifice" && flags.Contains("final_message_selected"))
            text += "\n\nЗаписку, которую Артур оставил следующему себе, Элеонора забирает с собой.";
        return text;
    }
}

// Одно сообщение следующей версии Артура. Каждое меняет следующую ночь по-своему.
public static class Inheritance
{
    public static readonly (string id, string text, string effect)[] Messages =
    {
        ("msg_eleanor", "«Элеонора уже знает, что погибнет».", "Следующей ночью можно сразу показать ей первое письмо: она поверит и будет готова к обману в соборе."),
        ("msg_bell", "«Слушай колокол, а не смотри на часы».", "Следующий Артур начнёт с восстановленной хронологией первого расследования."),
        ("msg_drawing", "«Эмили оставила рисунок. Он на столе».", "Следующей ночью рисунок Эмили можно найти в кабинете до встречи с Первым Артуром."),
    };

    public static string Text(string id)
    {
        foreach (var m in Messages)
            if (m.id == id) return m.text;
        return "";
    }

    public static bool Exists(string id) => Text(id) != "";
}

using System.Collections.Generic;

public static class Endings
{
    public static readonly Dictionary<string, string[]> All = new Dictionary<string, string[]>
    {
        ["redemption"] = new[] { "Искупление", "Артур принимает прошлое и уничтожает механизм. Эмили остаётся в прошлом.\n\nРассвет. Дождь прекращается. Часы впервые показывают обычное время." },
        ["last_sacrifice"] = new[] { "Последняя жертва", "Артур отдаёт все воспоминания и способности и исчезает из истории.\n\nПропавшие возвращаются домой. Никто из них не помнит детектива." },
        ["time_lord"] = new[] { "Властелин времени", "Артур сохраняет механизм и поглощает силу Первого Артура.\n\nЧасы показывают бесконечность. Лондон остаётся в петле." },
        ["midnight"] = new[] { "Снова полночь", "Артур ещё раз пытается вернуть дочь. Тринадцать ударов.\n\nОн просыпается в кабинете. На письме новая строка: «Ты обещал, что больше не будешь этого делать»." },
    };

    // time_lord и midnight доступны всегда после босса: тупика без концовки не бывает.
    public static List<string> Available(ICollection<string> flags, Inventory inventory)
    {
        var result = new List<string>();
        if (!flags.Contains("boss_defeated")) return result;
        if (flags.Contains("alibi_solved") && flags.Contains("witness_saved") && flags.Contains("machine_proven"))
            result.Add("redemption");
        if (flags.Contains("witness_saved") && inventory.Fate("memory_clockmaker") == "restore" && inventory.Fate("memory_emily") == "restore")
            result.Add("last_sacrifice");
        result.Add("time_lord");
        result.Add("midnight");
        return result;
    }
}

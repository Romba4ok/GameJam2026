using System.Collections.Generic;

public class Item
{
    public string name, type, description, restoreEvidence; // type: memory, document, key, evidence, magic
    public bool stack, unique, sacrificable;
    public int value;
}

public static class ItemDb
{
    public static readonly Dictionary<string, Item> Items = new Dictionary<string, Item>
    {
        ["fragment"] = new Item { name = "Фрагмент воспоминания", type = "memory", stack = true, description = "Чужой миг. Часы принимают его как плату." },
        ["memory_clockmaker"] = Memory("Воспоминание часовщика", 4, "echo_customer", "Человек в длинном пальто заказывает механизм, возвращающий прошлое."),
        ["memory_lullaby"] = new Item { name = "Колыбельная", type = "memory", unique = true, sacrificable = true, value = 5, description = "Редкое воспоминание. Им можно вытащить человека из временной петли." },
        ["memory_emily"] = Memory("Смех Эмили", 4, "echo_emily", "Девочка с фотографии смеётся. Вы знаете её имя."),

        ["doc_letter"] = Doc("Письмо самому себе", "«Не пытайся найти убийцу. Попытайся вспомнить, почему ты им стал. У тебя осталось меньше времени, чем ты думаешь». Почерк ваш."),
        ["doc_address"] = Doc("Восстановленный документ", "Адрес происшествия: переулок у часовой мастерской."),
        ["doc_newspaper"] = Doc("Завтрашняя газета", "Газета с завтрашней датой: «Исчез детектив Артур Блэквуд»."),
        ["doc_second_letter"] = Doc("Второе письмо", "«Некоторые вещи нельзя вернуть. Но вы продолжаете пытаться». Адрес заброшенной лечебницы."),
        ["doc_clock_hint"] = Doc("Записка часовщика", "«Дверь помнит минуту, когда она родилась: без четверти двенадцать»."),
        ["doc_commission"] = Doc("Заказ на механизм", "Заказ на механизм возвращения прошлого. Подпись заказчика: А. Б."),
        ["doc_medical"] = Doc("Медицинская карта", "Пациент: Артур Блэквуд. Несколько разных дат смерти."),
        ["doc_experiments"] = Doc("Журнал опытов", "«Каждая попытка стирает другую линию. Те, кто пропал, стали тем, что бродит в подземельях»."),

        ["testimony_constable"] = Evidence("Показания констебля Хейла", "«Я дежурил на перекрёстке. Никто не заходил в мастерскую после одиннадцати»."),
        ["testimony_eleanor"] = Evidence("Показания Элеоноры", "«Человек в длинном пальто вошёл без четверти двенадцать. Он был похож на вас»."),
        ["testimony_witness"] = Evidence("Показания из петли", "«Он хотел вернуть дочь. Сначала исчезали минуты. Потом целые дни. Потом люди. Он не остановился»."),
        ["echo_alley"] = Evidence("Эхо 23:45", "В 23:45 констебль стоит у мастерской, а не на перекрёстке."),
        ["echo_customer"] = Evidence("Эхо заказчика", "Лицо заказчика на миг видно целиком. Это вы."),
        ["echo_emily"] = Evidence("Эхо Эмили", "«Папа, а часы можно попросить подождать?»"),
        ["photo_emily"] = Evidence("Фотография Эмили", "На обороте: «Эмили Блэквуд». Дата смерти зачёркнута."),

        ["key_workshop"] = new Item { name = "Ключ от мастерской", type = "key", description = "Констебль отдал его, когда ложь раскрылась." },
        ["pocket_watch"] = new Item { name = "Карманные часы", type = "magic", description = "Помнят больше, чем вы." },
        ["revolver"] = new Item { name = "Револьвер", type = "magic", description = "Шесть камор. Одна пахнет вчерашним выстрелом." },
    };

    static Item Doc(string name, string text) => new Item { name = name, type = "document", description = text };
    static Item Evidence(string name, string text) => new Item { name = name, type = "evidence", description = text };
    static Item Memory(string name, int value, string evidence, string text) =>
        new Item { name = name, type = "memory", unique = true, value = value, restoreEvidence = evidence, description = text };
}

public class Inventory
{
    public readonly Dictionary<string, int> Items = new Dictionary<string, int>();
    public readonly Dictionary<string, string> Fates = new Dictionary<string, string>(); // уникальное воспоминание -> действие

    public int Count(string id) => Items.TryGetValue(id, out var n) ? n : 0;
    public string Fate(string id) => Fates.TryGetValue(id, out var f) ? f : "";
    public bool IsSpent(string id) => Fate(id) != "" && Fate(id) != "keep";

    public bool Add(string id, int amount = 1)
    {
        if (amount <= 0 || !ItemDb.Items.TryGetValue(id, out var item)) return false;
        if (!item.stack)
        {
            // Уникальное и сюжетное не складывается и не возвращается после расхода.
            if (Count(id) > 0 || IsSpent(id)) return false;
            amount = 1;
        }
        Items[id] = Count(id) + amount;
        return true;
    }

    public bool Remove(string id, int amount = 1)
    {
        if (amount <= 0 || Count(id) < amount) return false;
        Items[id] -= amount;
        if (Items[id] == 0) Items.Remove(id);
        return true;
    }

    // Жертвенное воспоминание решается только в событии свидетеля.
    public List<string> ActionsFor(string id, bool witnessEvent = false)
    {
        var result = new List<string>();
        if (Count(id) == 0 || !ItemDb.Items[id].unique || ItemDb.Items[id].sacrificable != witnessEvent) return result;
        result.Add("absorb");
        result.Add(witnessEvent ? "sacrifice" : "restore");
        result.Add("keep");
        return result;
    }

    public bool Use(string id, string action, bool witnessEvent = false)
    {
        if (!ActionsFor(id, witnessEvent).Contains(action)) return false;
        Fates[id] = action;
        if (action == "keep") return true;
        var item = ItemDb.Items[id];
        Remove(id);
        if (action == "absorb") Add("fragment", item.value);
        else if (action == "restore") Add(item.restoreEvidence);
        return true;
    }

    public void Clear()
    {
        Items.Clear();
        Fates.Clear();
    }
}

using System.Collections.Generic;

// Достижения открываются сюжетными флагами и переживают новые циклы.
public static class Achievements
{
    public static readonly (string flag, string title, string description)[] All =
    {
        ("voice_heard", "Второй стук", "Услышать Элеонору за дверью"),
        ("future_newspaper_examined", "Газета из завтра", "Осмотреть будущий некролог"),
        ("alibi_reconstructed", "Два правдивых свидетеля", "Раскрыть противоречивое алиби"),
        ("street_echo_synchronized", "Слушай колокол", "Синхронизировать временные эхо"),
        ("workshop_platform_fixed", "Украденная секунда", "Остановить механизм в правильном положении"),
        ("asylum_bell_puzzle_solved", "Не верь своим глазам", "Раскрыть ложный звонок"),
        ("archive_cipher_complete", "Четвёртый символ", "Восстановить код"),
        ("rare_memory_sacrificed", "Цена спасения", "Пожертвовать воспоминанием"),
        ("altered_order_reconstructed", "Подлинная подпись", "Раскрыть подменённый приказ"),
        ("inherited_message_read", "Наследник", "Получить сообщение предыдущей версии"),
        ("emily_memory_preserved", "Рисунок Эмили", "Сохранить воспоминание дочери"),
        ("ending_dawn", "Рассвет", "Остановить машину"),
        ("ending_last_sacrifice", "Последняя жертва", "Вернуть воспоминания"),
        ("ending_midnight", "Снова полночь", "Начать новый цикл"),
    };

    public static string Title(string flag)
    {
        foreach (var a in All)
            if (a.flag == flag) return a.title;
        return null;
    }
}

// Минимальное сюжетное состояние для каждой точки проверки (меню F10 и тесты).
public static class Checkpoints
{
    public static readonly (string id, string title, string location, string[] flags)[] All =
    {
        ("prologue", "Пролог", "Office", new string[0]),
        ("street", "Улица: расследование", "London", Chapter(1)),
        ("gate", "Улица: решётка", "London", Chapter(2)),
        ("workshop", "Мастерская", "Clockmaker", Chapter(3)),
        ("lift", "Мастерская: противовес", "Clockmaker", Join(Chapter(3), "workshop_entered", "faceless_defeated", "blades_passed", "gear_passed", "armored_defeated", "drive_manual_read")),
        ("asylum", "Лечебница", "Asylum", Chapter(4)),
        ("apprentice", "Лечебница: ученик", "Asylum", Join(Chapter(4), "asylum_reached", "asylum_bell_puzzle_solved", "bridge_restored", "rare_memory_found")),
        ("archive", "Архив", "Archive", Chapter(5)),
        ("cathedral", "Собор", "Cathedral", Chapter(6)),
        ("boss", "Собор: бой", "Cathedral", Join(Chapter(6), "cathedral_entered", "trial_gear_stopped", "right_lever_identified", "true_brake_found")),
    };

    static string[] Join(string[] a, params string[] b)
    {
        var list = new List<string>(a);
        list.AddRange(b);
        return list.ToArray();
    }

    // Все этапы глав до номера count.
    static string[] Chapter(int count)
    {
        var flags = new List<string>();
        for (var i = 0; i < count && i < Quests.All.Length; i++)
            foreach (var stage in Quests.All[i].stages) flags.Add(stage[0]);
        return flags.ToArray();
    }

    // Предметы, без которых следующий шаг невозможен.
    static readonly (string flag, string item)[] Items =
    {
        ("watch_taken", "pocket_watch"), ("revolver_taken", "revolver"), ("letter_read", "doc_letter"),
        ("hale_testimony_collected", "testimony_hale"), ("eleanor_testimony_collected", "testimony_eleanor"),
        ("workshop_key_found", "keys_bundle"), ("archive_cipher_partial", "doc_protocol_partial"),
        ("apprentice_echo_synchronized", "doc_apprentice_sheet"), ("archive_key_found", "key_archive"),
        ("first_launch_heard", "doc_first_launch"), ("street_echo_synchronized", "doc_chronology"),
    };

    public static string Prepare(GameState s, string id)
    {
        var cp = System.Array.Find(All, c => c.id == id);
        if (cp.id == null) return null;
        foreach (var f in cp.flags) s.SetFlag(f);
        foreach (var (flag, item) in Items)
            if (s.Has(flag)) s.Inventory.Add(item);
        if (s.Has("bridge_restored")) s.Restored.Add("asylum_bridge");
        if (s.Has("apprentice_echo_synchronized")) s.SetFlag("archive_cipher_complete");
        if (s.Has("emily_memory_resolved") && s.Inventory.Fate("memory_emily") == "") s.Inventory.Fates["memory_emily"] = "keep";
        if (id == "apprentice" && s.Inventory.Count("memory_lullaby") == 0 && !s.Inventory.IsSpent("memory_lullaby")) s.Inventory.Add("memory_lullaby");
        return cp.location;
    }
}

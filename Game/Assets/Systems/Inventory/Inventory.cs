using System.Collections.Generic;

public class Item
{
    public string name, type, description; // type: memory, document, key, evidence, magic
    public string upgrade; // уникальное воспоминание: какое улучшение часов даёт поглощение
    public bool stack, unique, sacrificable;
    public int value;
}

public static class ItemDb
{
    public static readonly Dictionary<string, Item> Items = new Dictionary<string, Item>
    {
        ["fragment"] = new Item { name = "Фрагмент воспоминания", type = "memory", stack = true, description = "Чужой миг. Часы принимают его как плату." },
        ["memory_lullaby"] = new Item { name = "Колыбельная", type = "memory", unique = true, sacrificable = true, value = 5, upgrade = "stop_duration_1",
            description = "Редкое воспоминание: кто-то поёт ребёнку. Им можно вытащить человека из временной петли или усилить часы." },
        ["memory_emily"] = new Item { name = "Последнее воспоминание Эмили", type = "memory", unique = true, value = 5, upgrade = "capacity_1",
            description = "Девочка за столом рисует что-то и прикрывает лист ладонью: «Не подглядывай, папа. Это сюрприз»." },

        ["doc_letter"] = Doc("Письмо самому себе", "«Впусти Элеонору, когда она постучит. Когда услышишь её снова, спроси через дверь, который час». Почерк ваш."),
        ["doc_future_newspaper"] = Doc("Завтрашняя газета", "Дата завтрашняя. Некролог: «Элеонора Уорд, Блекфраерс-лейн, погибла под собором в ночь тринадцатого удара». Рядом снимок: вы выходите из переулка у собора."),
        ["card_eleanor"] = Evidence("Карточка пропавшей", "Доска пропавших. Имя зачёркнуто, но эхо показало: вы сами вписали «Элеонора Уорд». Та же ошибка, что в некрологе: «Блекфраерс-лейн»."),
        ["testimony_hale"] = Evidence("Показания констебля Хейла", "«Я слышал два выстрела. После первого побежал к площади. После второго увидел вас у северных ворот»."),
        ["testimony_eleanor"] = Evidence("Показания Элеоноры", "«В это время Артур был со мной у соборной арки. Мы слышали колокол вместе»."),
        ["echo_lamp"] = Evidence("Эхо у фонаря", "Дорожка прошлой ночи: выстрел, звон стекла, удар колокола, шаги Хейла к площади."),
        ["echo_arch"] = Evidence("Эхо у арки", "Дорожка этой ночи: удар колокола, скрип правого рычага, глухой хлопок под собором."),
        ["doc_chronology"] = Doc("Восстановленная хронология", "Первый выстрел разбил фонарь. Между ударами колокола Элеонора дёрнула правый рычаг. Второй звук — не выстрел, а заслонка под собором. Хейл помнит прошлую петлю, Элеонора — эту. Оба говорят правду."),
        ["keys_bundle"] = new Item { name = "Связка ключей двойника", type = "key", description = "Бирка 1: адрес часовой мастерской. Бирка 2: «Лечебница, камера 13»." },
        ["doc_drive_manual"] = Doc("Записка о приводе", "«Привод платформы можно отмотать назад, не трогая остального мира. Часы умеют перематывать один механизм: нажмите E у привода — он поднимет платформу, а средний фиксатор её закрепит»."),
        ["doc_clockmaker_journal"] = Doc("Журнал часовщика", "«Полный сброс возвращает его в кабинет. Локальная перемотка восстанавливает только выбранный механизм. Некоторые вещи существуют независимо от общего времени: письма, тормоз, он сам»."),
        ["doc_order_arthur"] = Doc("Заказ с вашей подписью", "«Удержать один голос после полуночи». Подпись: А. Блэквуд. Почерк ваш."),
        ["doc_protocol_partial"] = Doc("Аварийный протокол (неполный)", "Привод на четырёх ударах показывает: КЛЮЧ, ЛУНА, (пусто), КОЛОКОЛ. Протокол читается в обратном порядке. Третью пластину вырвал двойник; копия ушла ученику в лечебницу."),
        ["doc_duty_log"] = Doc("Дежурный журнал лечебницы", "«Северное крыло запирают на втором звонке, южное — на третьем»."),
        ["doc_apprentice_sheet"] = Doc("Листок ученика", "Копия третьей пластины протокола: ПЕСОЧНЫЕ ЧАСЫ. Полный обратный код: КОЛОКОЛ → ПЕСОЧНЫЕ ЧАСЫ → ЛУНА → КЛЮЧ."),
        ["doc_altered_order"] = Doc("Подменённый приказ", "Подпись Артура настоящая. Исходный текст: «Запереть камеру после моего ухода». Свежими чернилами дописано: «…ученика до моего возвращения». Первый Артур изменил смысл чужого приказа."),
        ["key_archive"] = new Item { name = "Ключ от архива", type = "key", description = "Тяжёлый ключ с биркой «Архив разрушенных линий»." },
        ["doc_news_dead"] = Doc("Газета: Элеонора погибла", "Та же дата. «Элеонора Уорд погибла под собором». Протокол запуска: машину остановили правым рычагом."),
        ["doc_news_fire"] = Doc("Газета: собор сгорел", "Та же дата. «Собор сгорел дотла». Протокол запуска: машину разбили, не открыв аварийный протокол."),
        ["doc_news_dawn"] = Doc("Газета: рассвет без памяти", "Та же дата. «Город встретил рассвет, но люди не вспомнили своих близких». Протокол: машину остановили тормозом, воспоминания остались внутри."),
        ["doc_first_launch"] = Doc("Запись первого запуска", "Ваш голос: «Эмили умерла. Машина должна сохранить её последние слова. Одна ночь, повторённая столько раз, сколько нужно, — и я найду, как вернуть её целиком». Каждый запуск забирает воспоминания людей у собора. Первый Артур остался у машины. Вы — одна из его следующих версий."),
        ["emily_drawing"] = new Item { name = "Рисунок Эмили", type = "evidence", unique = true, description = "Детский рисунок: человек в длинном пальто и девочка держат огромные часы. Подпись: «Папа, не опаздывай»." },
        ["note_inherited"] = Doc("Записка из прошлой ночи", "Ваш почерк. Вы оставили её себе перед тринадцатым ударом."),

        ["pocket_watch"] = new Item { name = "Карманные часы", type = "magic", description = "Идут назад. Помнят больше, чем вы." },
        ["revolver"] = new Item { name = "Револьвер", type = "magic", description = "Шесть камор. Одна пахнет вчерашним выстрелом." },
    };

    static Item Doc(string name, string text) => new Item { name = name, type = "document", description = text };
    static Item Evidence(string name, string text) => new Item { name = name, type = "evidence", description = text };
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

    // Жертвенное воспоминание решается только в событии ученика.
    public List<string> ActionsFor(string id, bool rescueEvent = false)
    {
        var result = new List<string>();
        if (Count(id) == 0 || !ItemDb.Items[id].unique || ItemDb.Items[id].type != "memory" || ItemDb.Items[id].sacrificable != rescueEvent) return result;
        result.Add("absorb");
        if (rescueEvent) result.Add("sacrifice");
        result.Add("keep");
        return result;
    }

    // Только списание и судьба предмета. Награду за поглощение выдаёт GameState.
    public bool Use(string id, string action, bool rescueEvent = false)
    {
        if (!ActionsFor(id, rescueEvent).Contains(action)) return false;
        Fates[id] = action;
        if (action != "keep") Remove(id);
        return true;
    }

    public void Clear()
    {
        Items.Clear();
        Fates.Clear();
    }
}

public enum LeafKind { Letter, Photo, Form, News, Page, Thing, Note, Order, Medical, Case, Lab, Dossier, Tomorrow }

// Что нарисовано на листе. note — слова рассказчика под листом, fresh — приписка другими чернилами.
public class Leaf
{
    public LeafKind kind;
    public string head = "", sub = "", body = "", fresh = "", sign = "", stamp = "", note = "", icon = "";
    public (string label, string value, bool struck)[] rows = new (string, string, bool)[0];
    public Leaf more; // лист, показанный кратко: здесь он целиком
}

// Вид каждого документа и предмета. Ключ — id предмета, а у надписей без предмета — название объекта.
public static class Leaves
{
    public const string PhotoCaption = "«Девочка лет семи. Имя на обороте стёрто, но пальцы сами ищут это место»";

    public static Leaf Glance(Leaf whole) => new Leaf { kind = LeafKind.Letter, head = whole.head, sub = whole.sub, body = "«Впусти Элеонору,\nкогда она постучит…»", note = "Почерк ваш. Чернила ещё не высохли.", more = whole };

    public static Leaf Of(string key, string title, string text)
    {
        // Первый абзац — то, что написано на листе, остальное — наблюдения Артура.
        var parts = text.Split(new[] { "\n\n" }, 2, System.StringSplitOptions.None);
        var written = parts[0];
        var seen = parts.Length > 1 ? parts[1] : "";
        (string, string, bool) Row(string label, string value, bool struck = false) => (label, value, struck);
        switch (key)
        {
            case "doc_letter":
                return new Leaf { kind = LeafKind.Letter, head = "Письмо", sub = "Полночь", body = "Впусти Элеонору, когда она постучит.\n\nКогда услышишь её снова, спроси через дверь, который час.",
                    sign = "Артур Блэквуд", note = "Почерк ваш. Чернила ещё не высохли." };
            case "note_inherited":
                return new Leaf { kind = LeafKind.Note, head = "Записка из прошлой ночи", body = written, sign = "А. Б.",
                    note = seen != "" ? seen : "Ваш почерк. Вы оставили её себе перед тринадцатым ударом." };
            case "Письма самому себе":
                return new Leaf { kind = LeafKind.Letter, head = "Письма самому себе", sub = "Без даты", body = "Впусти Элеонору…\n\nВпусти Элеонору, когда она постучит…\n\nВпусти Элеонору. И спроси, который час.",
                    sign = "Артур", note = text };
            case "Фотография":
                return new Leaf { kind = LeafKind.Photo, head = "Фотография", body = PhotoCaption };
            case "doc_order_arthur":
                return new Leaf { kind = LeafKind.Order, head = "Заказ на механизм", body = "Задание: «Удержать один голос после полуночи».\nПодпись заказчика: А. Б.",
                    sign = "А. Блэквуд", note = "Подпись ваша. И почерк ваш." };
            case "doc_drive_manual":
            case "doc_apprentice_sheet":
                return new Leaf { kind = LeafKind.Note, head = key == "doc_drive_manual" ? "Записка о приводе" : "Листок ученика", body = written, note = seen };
            case "doc_clockmaker_journal":
                return new Leaf { kind = LeafKind.Lab, head = "Журнал опытов", body = written, note = seen };
            case "Приказ о заключении":
            case "doc_altered_order":
                return new Leaf { kind = LeafKind.Form, head = "Заброшенная лечебница", sub = "Приказ о заключении",
                    rows = new[] { Row("Камера", "13"), Row("Составил", "А. Блэквуд") }, body = "«Запереть камеру после моего ухода…", fresh = "…ученика до моего возвращения».",
                    sign = "А. Блэквуд", stamp = "ИСПОЛНЕНО", note = key == "doc_altered_order" ? "Подпись настоящая. Нижняя строка дописана свежими чернилами." : "Подпись настоящая — ваша." };
            case "История болезни":
                return new Leaf { kind = LeafKind.Case, head = "История болезни", body = "«Камера 13. Ученик часовщика повторяет одну минуту. Приёмные часы: вчера»." };
            case "Медицинская карта":
                return new Leaf { kind = LeafKind.Medical, head = "Медицинская карта",
                    rows = new[] { Row("Пациент", "Артур Блэквуд"), Row("Дата смерти", "20 ноября 1899 г."), Row("Дата смерти", "3 мая 1901 г."), Row("Дата смерти", "16 августа 1902 г.") },
                    note = "Дат смерти несколько, и все разные. Последняя запись: «Дочь — Эмили, 7 лет. Скарлатина»." };
        }
        if (key.StartsWith("testimony_"))
            return new Leaf { kind = LeafKind.Dossier, head = "Свидетель", sub = ItemDb.Items.TryGetValue(key, out var told) ? told.name : title, body = written };
        // Завтрашняя газета читается одним взглядом: дата, её портрет, некролог и снимок.
        if (key == "doc_future_newspaper")
            return new Leaf { kind = LeafKind.Tomorrow, head = "Некролог", sub = "Лондон. Завтрашний выпуск",
                body = "Элеонора Уорд стоит рядом с вами. Живая.", fresh = "Элеонора Уорд, Блекфраерс-лейн, погибла под собором в ночь тринадцатого удара" };
        if (key == "doc_future_newspaper" || key.StartsWith("doc_news_"))
        {
            // Первая цитата крупно в рамке, остальной текст колонкой под заголовком.
            var story = text.StartsWith("Дата") ? written : text.Replace("\n\n", " ");
            var open = story.IndexOf('«');
            var close = story.IndexOf('»');
            var quoted = open >= 0 && close > open;
            var before = quoted ? story.Substring(0, open).TrimEnd() : "";
            if (before.EndsWith(":")) before = before.Substring(0, before.LastIndexOf('.') + 1); // подпись уехавшей в рамку цитаты
            var rest = quoted ? (before + " " + story.Substring(close + 1).TrimStart('.', ' ')).Trim() : story;
            if (seen != "" && text.StartsWith("Дата")) rest += " " + seen;
            var colon = title.IndexOf(':');
            return new Leaf { kind = LeafKind.News, head = colon >= 0 ? title.Substring(colon + 1).Trim() : "Некролог",
                sub = key == "doc_future_newspaper" ? "Лондон. Завтрашний выпуск" : "Лондон. Один и тот же день",
                body = rest, fresh = quoted ? story.Substring(open + 1, close - open - 1).TrimEnd('.') : title };
        }
        var item = ItemDb.Items.TryGetValue(key, out var found) ? found : null;
        if (item != null && item.type != "document")
            return new Leaf { kind = LeafKind.Thing, head = item.name, body = text, icon = key };
        return new Leaf { kind = LeafKind.Page, head = item?.name ?? title, body = written, note = seen };
    }

    public static bool IsDocument(string id) => ItemDb.Items.TryGetValue(id, out var item) && item.type == "document";
}

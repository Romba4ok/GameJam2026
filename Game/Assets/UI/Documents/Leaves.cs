public enum LeafKind { Letter, Photo, Form, News, Page, Thing }

// Что нарисовано на листе. note — слова рассказчика под листом, fresh — приписка другими чернилами.
public class Leaf
{
    public LeafKind kind;
    public string head = "", sub = "", body = "", fresh = "", sign = "", stamp = "", note = "", icon = "";
    public (string label, string value, bool struck)[] rows = new (string, string, bool)[0];
}

// Вид каждого документа и предмета. Ключ — id предмета, а у надписей без предмета — название объекта.
public static class Leaves
{
    public const string PhotoCaption = "«Девочка лет семи. Имя на обороте стёрто, но пальцы сами ищут это место»";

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
                return new Leaf { kind = LeafKind.Letter, sub = "Полночь", body = "Впусти Элеонору, когда она постучит.\n\nКогда услышишь её снова, спроси через дверь, который час.",
                    sign = "Артур Блэквуд", note = "Почерк ваш. Чернила ещё не высохли." };
            case "note_inherited":
                return new Leaf { kind = LeafKind.Letter, sub = "Прошлая ночь", body = written, sign = "А. Б.",
                    note = seen != "" ? seen : "Ваш почерк. Вы оставили её себе перед тринадцатым ударом." };
            case "Письма самому себе":
                return new Leaf { kind = LeafKind.Letter, sub = "Без даты", body = "Впусти Элеонору…\n\nВпусти Элеонору, когда она постучит…\n\nВпусти Элеонору. И спроси, который час.",
                    sign = "Артур", note = text };
            case "Фотография":
                return new Leaf { kind = LeafKind.Photo, body = PhotoCaption };
            case "doc_order_arthur":
                return new Leaf { kind = LeafKind.Form, head = "Мастерская часовщика", sub = "Заказ на механизм № 13",
                    rows = new[] { Row("Заказчик", "А. Блэквуд"), Row("Изделие", "особая машина"), Row("Срок", "до тринадцатого удара"), Row("Оплата", "внесена вперёд") },
                    body = "Задание: «Удержать один голос после полуночи».", sign = "А. Блэквуд", stamp = "ПРИНЯТО", note = "Подпись ваша. И почерк ваш." };
            case "Приказ о заключении":
            case "doc_altered_order":
                return new Leaf { kind = LeafKind.Form, head = "Заброшенная лечебница", sub = "Приказ о заключении",
                    rows = new[] { Row("Камера", "13"), Row("Составил", "А. Блэквуд") }, body = "«Запереть камеру после моего ухода…", fresh = "…ученика до моего возвращения».",
                    sign = "А. Блэквуд", stamp = "ИСПОЛНЕНО", note = key == "doc_altered_order" ? "Подпись настоящая. Нижняя строка дописана свежими чернилами." : "Подпись настоящая — ваша." };
            case "История болезни":
                return new Leaf { kind = LeafKind.Form, head = "Заброшенная лечебница", sub = "История болезни",
                    rows = new[] { Row("Палата", "камера 13"), Row("Пациент", "ученик часовщика"), Row("Состояние", "повторяет одну минуту"), Row("Приёмные часы", "вчера") },
                    body = "Прячет листок под матрас. Вздрагивает от шагов. Бросает листок в печь. И всё сначала.", sign = "Дежурный врач", stamp = "АРХИВ" };
            case "Медицинская карта":
                return new Leaf { kind = LeafKind.Form, head = "Заброшенная лечебница", sub = "Медицинская карта",
                    rows = new[] { Row("Пациент", "Артур Блэквуд"), Row("Дата смерти", "3 марта 1897", true), Row("Дата смерти", "14 июня 1897", true), Row("Дата смерти", "13 ноября 1897", true) },
                    body = "Последняя запись: «Дочь — Эмили, 7 лет. Скарлатина».", sign = "Дежурный врач", stamp = "АРХИВ", note = "Дат смерти несколько, и все разные." };
        }
        if (key == "doc_future_newspaper" || key.StartsWith("doc_news_"))
        {
            var story = text.StartsWith("Дата") ? written : text;
            var quote = story.IndexOf('«');
            var end = story.IndexOf('»');
            return new Leaf { kind = LeafKind.News, head = "Лондонский вестник", sub = key == "doc_future_newspaper" ? "Завтрашний выпуск" : "Один и тот же день",
                body = story, fresh = quote >= 0 && end > quote ? story.Substring(quote + 1, end - quote - 1).TrimEnd('.') : title, note = seen };
        }
        var item = ItemDb.Items.TryGetValue(key, out var found) ? found : null;
        if (item != null && item.type != "document")
            return new Leaf { kind = LeafKind.Thing, head = item.name, body = text, icon = key };
        return new Leaf { kind = LeafKind.Page, head = item?.name ?? title, body = written, note = seen };
    }

    public static bool IsDocument(string id) => ItemDb.Items.TryGetValue(id, out var item) && item.type == "document";
}

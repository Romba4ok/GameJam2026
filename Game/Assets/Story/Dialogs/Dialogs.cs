using System.Collections.Generic;
using System.Linq;

public class DialogOption
{
    public string label, next = "", need = "", hide = "", flag = "", item = "", action = "";
}

public class DialogNode
{
    public string speaker, text, flag = "", item = "", action = "";
    public (string need, string node)[] route = new (string, string)[0]; // первая подходящая ветка заменяет узел
    public DialogOption[] options = new DialogOption[0];
}

// Разговоры как данные: условия (need/hide через запятую), флаги, предметы и действия.
// Логика без интерфейса, поэтому проверяется тестами.
public static class Dialogs
{
    static DialogNode N(string speaker, string text, string flag = "", string item = "", string action = "", params DialogOption[] options) =>
        new DialogNode { speaker = speaker, text = text, flag = flag, item = item, action = action, options = options };
    static DialogOption O(string label, string next = "", string need = "", string hide = "", string flag = "", string item = "", string action = "") =>
        new DialogOption { label = label, next = next, need = need, hide = hide, flag = flag, item = item, action = action };
    static DialogNode R(params (string, string)[] route) => new DialogNode { route = route };

    public static readonly Dictionary<string, DialogNode> Nodes = new Dictionary<string, DialogNode>
    {
        // ---------- Пролог ----------
        ["door_knock1"] = N("Дверь", "Стук. Тихий, настойчивый. За матовым стеклом — женский силуэт.", "", "", "",
            O("Открыть дверь", "eleanor_arrive", flag: "eleanor_met")),
        ["eleanor_office"] = R(("photo_changed", "eleanor_idle"), ("future_newspaper_examined", "eleanor_photo"), ("", "eleanor_arrive")),
        ["eleanor_arrive"] = N("Элеонора Уорд", "Элеонора снимает мокрые перчатки и кладёт на стол газету.\n\n«Артур, посмотри на дату. Она завтрашняя. Я купила её у мальчишки, которого потом не нашла на той же улице. Посмотри на первую полосу… и на снимок».",
            "eleanor_greeted"),
        ["eleanor_photo"] = N("Элеонора Уорд", "«Пока я шла сюда, на снимке никого, кроме тебя, не было. Потом я решила, что мы пойдём туда вместе. Смотри».\n\nНа фотографии у переулка медленно проступает фигура констебля.\n\nВ дверь снова стучат. Элеонора стоит рядом с вами.",
            "photo_changed", "", "knock2"),
        ["eleanor_idle"] = N("Элеонора Уорд", "«Ты снова слушаешь часы, а не меня. Что будем делать?»", "", "", "",
            O("Показать карточку с доски пропавших", "eleanor_card", need: "missing_card_found", hide: "eleanor_card_shown"),
            O("Показать ей первое письмо", "eleanor_knows", need: "inherit_eleanor", hide: "eleanor_knows"),
            O("Что нам делать?", "eleanor_plan"),
            O("Закрыть")),
        ["eleanor_card"] = N("Элеонора Уорд", "Она долго смотрит на карточку со своим именем.\n\n«Блекфраерс-лейн… с той же ошибкой. Газету мне сунули у северных ворот собора. А снимали с крыши мастерской часовщика — оттуда виден переулок. Значит, ты уже искал меня. И не нашёл».",
            "eleanor_card_shown"),
        ["eleanor_knows"] = N("Элеонора Уорд", "Она читает письмо, потом вашу новую записку, и бледнеет.\n\n«Я знаю. Мне снилось: собор, машина и правый рычаг под рукой. Хорошо. Когда придёт время, я буду смотреть не на рычаг, а на тебя».",
            "eleanor_knows", "", "warn_eleanor"),
        ["eleanor_plan"] = N("Элеонора Уорд", "«Снимок сделан у собора. Констебль Хейл дежурит там каждую ночь. Начнём с него. И возьми револьвер, Артур: этот город по ночам не наш».\n\nЧасы в кармане идут назад. Если что-то пойдёт не так, они вернут вас сюда, в кабинет."),
        ["door_knock2"] = N("Дверь", "Снова стук. Элеонора стоит у стола, рядом с вами. Она тоже слышит.", "", "", "",
            O("Спросить через дверь, который час", "door_answer"),
            O("Сразу открыть", "door_empty")),
        ["door_answer"] = N("Голос Элеоноры за дверью", "«Здесь уже тринадцать. Скажи ей, чтобы держалась подальше от правого рычага».\n\nВы открываете дверь. В коридоре никого. На запотевшем стекле — отпечаток узкой ладони. Часы в кармане идут назад быстрее.",
            "second_knock_answered", "", "voice_heard"),
        ["door_empty"] = N("Дверь", "В коридоре никого. Только на запотевшем стекле — отпечаток ладони. Вы не успели спросить. Может быть, эхо помнит больше?",
            "second_knock_answered"),

        // ---------- Глава I ----------
        ["hale"] = R(("alibi_reconstructed", "hale_after"), ("hale_testimony_collected", "hale_again"), ("", "hale_first")),
        ["hale_first"] = N("Констебль Эдвард Хейл", "Хейл проверяет ворота, гонит прохожих из-под навеса и только у разбитого фонаря оборачивается.\n\n«Мистер Блэквуд. Я слышал два выстрела. После первого побежал к площади. После второго увидел вас у северных ворот. Вас, сэр, — я бы поклялся на Библии».",
            "hale_testimony_collected", "testimony_hale"),
        ["hale_again"] = N("Констебль Эдвард Хейл", "«Я знаю, как это звучит. Но я помню эту ночь… будто уже стоял здесь. Фонарь разбит, как тогда»."),
        ["hale_after"] = N("Констебль Эдвард Хейл", "«Прошлая ночь? Сэр, вы говорите, как мой дед после войны. Но… да. Я помню, чего ещё не было. Ворота на севере, сэр. Там вы и были — тогда»."),
        ["street_witness"] = N("Свидетель из петли", "Он идёт, не поднимая глаз, и бормочет:\n\n«Выстрел. Стекло. Колокол… Человек в длинном пальто идёт на север. Я это уже видел. Или ещё увижу?»"),
        ["eleanor_london"] = R(("workshop_key_found", "eleanor_l3"), ("alibi_reconstructed", "eleanor_l2"), ("eleanor_testimony_collected", "eleanor_l1b"), ("", "eleanor_l1")),
        ["eleanor_l1"] = N("Элеонора Уорд", "«Хейл ошибается. В это время ты был со мной, у соборной арки. Мы оба слышали колокол. Я не лгу, Артур».\n\nОна не лжёт. И Хейл, кажется, тоже.",
            "eleanor_testimony_collected", "testimony_eleanor"),
        ["eleanor_l1b"] = N("Элеонора Уорд", "«Если мы оба правы, значит, мы правы о разных ночах. Твои часы видят прошлое: найди его у фонаря и у арки, и сравни»."),
        ["eleanor_l2"] = N("Элеонора Уорд", "«Правый рычаг… это была я? Я его не помню. Значит, я дёрну его в другой раз». Она смотрит на север. «Пройди маршрутом Хейла. Ворота там»."),
        ["eleanor_l3"] = N("Элеонора Уорд", "«Ключи от мастерской и от камеры в лечебнице. Он оставил их тебе нарочно, Артур. Как письмо»."),
        ["messenger"] = N("Человек в бордовом пальто", "Он поглядывает на констебля и прячет руку с часами.\n\n— Я здесь впервые. Вы в прошлый раз… Простите. Я принял вас за другого.\n— Откуда вы знаете, что я ищу ключ от камеры?\n— Потому что вы всегда начинаете с него.\n\nОн отступает в туман. В кулаке тикают часы, отсчитывающие время до рассвета.",
            "messenger_met"),

        // ---------- Глава II ----------
        ["eleanor_workshop"] = N("Элеонора Уорд", "Она догнала вас у привода и смотрит на пустое место третьей пластины.\n\n«Ты видел его часы? Твои всё время идут назад. Его часы считают, сколько осталось до запуска».",
            "eleanor_watch_remark"),

        // ---------- Глава III ----------
        ["apprentice"] = R(("apprentice_saved", "apprentice_free"), ("cell_door_held", "apprentice_choice"), ("", "apprentice_loop")),
        ["apprentice_loop"] = N("Ученик часовщика", "Он прячет листок под матрас. Вздрагивает от шагов. Бросает листок в печь. И всё сначала.\n\n«Сколько раз вы уже пришли слишком поздно?»\n\nДверь камеры распахивается и захлопывается вместе с петлёй. Чтобы вывести его, остановите дверь открытой (Q) и подоприте её (E).",
            "apprentice_met"),
        ["apprentice_choice"] = N("Ученик часовщика", "Дверь подпёрта. Петля дрожит. Чтобы вытащить ученика, часам нужно отдать что-то плотнее обычного мгновения.", "apprentice_met", "", "",
            O("Пожертвовать «Колыбельной» и спасти его", need: "has_lullaby", action: "rescue_sacrifice"),
            O("Поглотить «Колыбельную»: остановка времени дольше", need: "has_lullaby", action: "rescue_absorb"),
            O("Отложить решение", need: "has_lullaby"),
            O("Уйти: «Колыбельной» нет", hide: "has_lullaby")),
        ["apprentice_free"] = N("Ученик часовщика", "«Я снаружи? Я снаружи…»\n\n«В прошлой петле Элеонора умирала у машины. Она сама попросила вас перезапустить ночь. Я слышал». Он кивает на стол: «А приказ меня запереть подписали вы. Подпись ваша, я её знаю».", "", "", "",
            O("«Приказ подменён. Смотри»", "apprentice_key", need: "altered_order_reconstructed", hide: "archive_key_found"),
            O("Закрыть")),
        ["apprentice_key"] = N("Ученик часовщика", "Он долго смотрит на свежие чернила.\n\n«Значит, это были не вы. Тот, первый… Держите. Ключ от архива. Мастер велел отдать его тому, кто придёт без часов, идущих вперёд».",
            "archive_key_found", "key_archive"),
        ["eleanor_asylum"] = N("Элеонора Уорд", "«Я просила дать нам ещё одну попытку. Давай сделаем так, чтобы она стала последней».\n\nОна уходит в собор искать ручную заслонку. Вам — в архив, за протоколом.",
            "eleanor_to_cathedral"),

        // ---------- Финал ----------
        ["eleanor_cathedral"] = N("Элеонора Уорд", "«Я держу заслонку, когда скажешь. Только скажи, какую».", "", "", "",
            O("«Правый рычаг — ловушка. Тормоз за левой заслонкой»", "eleanor_warned_node", need: "right_lever_identified", hide: "eleanor_warned"),
            O("Закрыть")),
        ["eleanor_warned_node"] = N("Элеонора Уорд", "«Правый… Значит, тот голос за дверью был мой». Она отходит от рычага. «Я поверю тебе, а не ему. Что бы он ни сказал».",
            "eleanor_warned"),
    };

    public static bool Met(GameState s, string conditions) =>
        string.IsNullOrEmpty(conditions) || conditions.Split(',').All(c => Has(s, c));
    static bool Any(GameState s, string conditions) =>
        !string.IsNullOrEmpty(conditions) && conditions.Split(',').Any(c => Has(s, c));
    static bool Has(GameState s, string c) => c == "has_lullaby" ? s.Inventory.Count("memory_lullaby") > 0 : s.Has(c);

    // Узел после маршрутизации.
    public static string Resolve(string id, GameState s)
    {
        for (var guard = 0; guard < 8 && Nodes.TryGetValue(id, out var node) && node.route.Length > 0; guard++)
            id = node.route.First(r => Met(s, r.need)).node;
        return id;
    }

    public static List<DialogOption> Options(DialogNode node, GameState s) =>
        node.options.Where(o => Met(s, o.need) && !Any(s, o.hide)).ToList();
}

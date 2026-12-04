using System;
using System.Collections.Generic;
using System.Linq;

// Синхронизация эхо: две дорожки прошлого совмещаются по общему звуку.
public class EchoEvent
{
    public float t;
    public string label, kind; // kind: bell, shot, tray, move, mech
}

public class EchoTrack
{
    public string title;
    public EchoEvent[] events;
}

public class EchoPuzzle
{
    public string id, title, anchorKind, anchorName, flag, item, reveal;
    public string[] needs; // флаги обоих эхо
    public EchoTrack a, b;
    public float step = 0.5f, range = 8f;

    // Сдвиг дорожки B, при котором общий звук совпадает.
    public float Solution => Time(a, anchorKind) - Time(b, anchorKind);
    static float Time(EchoTrack track, string kind) => track.events.First(e => e.kind == kind).t;

    public bool Aligned(float shift) => Math.Abs(shift - Solution) < step * 0.5f;

    // Сведённая хронология: события обеих дорожек в общем времени.
    public List<(float t, string label, string track)> Merge(float shift) =>
        a.events.Select(e => (e.t, e.label, a.title)).Concat(b.events.Select(e => (e.t + shift, e.label, b.title)))
            .OrderBy(e => e.Item1).ToList();
}

public class AlibiQuestion
{
    public string question;
    public string[] answers;
    public int correct;
    public string flag, item;
}

public static class Timeline
{
    public static readonly EchoPuzzle Street = new EchoPuzzle
    {
        id = "street", title = "Синхронизация эхо: улица у собора", anchorKind = "bell", anchorName = "удар колокола",
        needs = new[] { "lamp_echo_seen", "arch_echo_seen" }, flag = "street_echo_synchronized", item = "doc_chronology",
        reveal = "Дорожки сошлись по одному удару колокола.\n• Первый выстрел разбил фонарь.\n• Между ударами Элеонора дёрнула правый рычаг.\n• Второй звук — не выстрел: хлопнула заслонка под собором.",
        a = new EchoTrack
        {
            title = "Фонарь (прошлая ночь, Хейл)",
            events = new[]
            {
                new EchoEvent { t = 1f, label = "Выстрел. Фонарь разбит", kind = "shot" },
                new EchoEvent { t = 2.5f, label = "Хейл бежит к площади", kind = "move" },
                new EchoEvent { t = 5f, label = "Удар колокола", kind = "bell" },
                new EchoEvent { t = 8f, label = "Второй «выстрел». Артур у северных ворот", kind = "mech" },
            }
        },
        b = new EchoTrack
        {
            title = "Арка (эта ночь, Элеонора)",
            events = new[]
            {
                new EchoEvent { t = 0.5f, label = "Хлопок вдалеке", kind = "move" },
                new EchoEvent { t = 2f, label = "Удар колокола", kind = "bell" },
                new EchoEvent { t = 3.5f, label = "Элеонора дёргает правый рычаг", kind = "lever" },
                new EchoEvent { t = 5f, label = "Хлопок заслонки под собором", kind = "mech" },
            }
        },
    };

    public static readonly EchoPuzzle Tray = new EchoPuzzle
    {
        id = "tray", title = "Синхронизация эхо: камера 13", anchorKind = "tray", anchorName = "звон упавшего подноса",
        needs = new[] { "cell_echo_mattress_seen", "cell_echo_glass_seen" }, flag = "apprentice_echo_synchronized", item = "doc_apprentice_sheet",
        reveal = "Звон подноса совпал. В отражении стеклянного шкафа виден рисунок, который в первом эхо закрывала рука ученика:\nПЕСОЧНЫЕ ЧАСЫ.\n\nПолный обратный код: КОЛОКОЛ → ПЕСОЧНЫЕ ЧАСЫ → ЛУНА → КЛЮЧ.",
        a = new EchoTrack
        {
            title = "Матрас (рука закрывает листок)",
            events = new[]
            {
                new EchoEvent { t = 1f, label = "Ученик прячет листок под матрас", kind = "move" },
                new EchoEvent { t = 3f, label = "Шаги в коридоре", kind = "steps" },
                new EchoEvent { t = 4f, label = "Звон упавшего подноса", kind = "tray" },
                new EchoEvent { t = 6f, label = "Листок летит в печь", kind = "fire" },
            }
        },
        b = new EchoTrack
        {
            title = "Стеклянный шкаф (отражение)",
            events = new[]
            {
                new EchoEvent { t = 0.5f, label = "Шаги в коридоре", kind = "steps2" },
                new EchoEvent { t = 1.5f, label = "Звон упавшего подноса", kind = "tray" },
                new EchoEvent { t = 2f, label = "В стекле: рисунок песочных часов", kind = "symbol" },
                new EchoEvent { t = 3.5f, label = "Отражение гаснет", kind = "move" },
            }
        },
    };

    public static readonly EchoPuzzle[] Puzzles = { Street, Tray };
    public static EchoPuzzle Find(string id) => Array.Find(Puzzles, p => p.id == id);

    public static readonly AlibiQuestion Alibi = new AlibiQuestion
    {
        question = "Хейл видел Артура у северных ворот. Элеонора говорит, что Артур был с ней. Что показала сведённая хронология?",
        answers = new[]
        {
            "Хейл лжёт: он выгораживает убийцу",
            "Элеонора лжёт: она покрывает Артура",
            "Оба правы: Хейл помнит прошлую петлю, Элеонора — эту ночь",
            "Стрелял двойник, а второй выстрел был настоящим",
        },
        correct = 2, flag = "alibi_reconstructed",
    };

    public static readonly AlibiQuestion Order = new AlibiQuestion
    {
        question = "Приказ о заключении ученика подписан вашей рукой. Эхо показало исходный лист. Что не так с приказом?",
        answers = new[]
        {
            "Подпись подделана",
            "Приказ настоящий, но свежими чернилами дописано «ученика до моего возвращения»",
            "Приказ написал сам ученик",
        },
        correct = 1, flag = "altered_order_reconstructed", item = "doc_altered_order",
    };

    public static readonly AlibiQuestion Newspapers = new AlibiQuestion
    {
        question = "Три газеты с одной датой и три протокола запуска. Что из этого следует?",
        answers = new[]
        {
            "Любая остановка машины возвращает людям память",
            "Остановить машину и вернуть украденные воспоминания — разные действия: второе требует аварийного протокола",
            "Газеты поддельные, машина ни при чём",
        },
        correct = 1, flag = "emergency_protocol_understood",
    };

    public static readonly AlibiQuestion[] Questions = { Alibi, Order, Newspapers };
}

// Аварийный протокол: привод показывает КЛЮЧ, ЛУНА, ?, КОЛОКОЛ; читается в обратном порядке.
public static class Cipher
{
    public static readonly string[] Symbols = { "Колокол", "Песочные часы", "Луна", "Ключ" };
    public static readonly string[] Code = { "Колокол", "Песочные часы", "Луна", "Ключ" };

    public static bool Check(IList<string> input) => input != null && input.Count == Code.Length && Code.SequenceEqual(input);
}

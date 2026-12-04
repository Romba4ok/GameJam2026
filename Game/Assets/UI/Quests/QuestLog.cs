using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Разметка журнала заданий в пикселях референса image/quests.new.png (1672x941) и то, что в нём показывается.
// Свои данные журнал не хранит: всё берётся из Quests и сюжетных флагов.
public static class QuestLog
{
    public static readonly Rect Panel = new Rect(92, 237, 522, 553), Current = new Rect(115, 346, 482, 69), Done = new Rect(100, 520, 508, 266),
        Back = new Rect(99, 810, 510, 75), Paper = new Rect(620, 200, 850, 706), Page = new Rect(680, 262, 718, 594);
    public const float RowHeight = 60, RowStep = 75, RowTop = 10, TitleWidth = 668, TextLeft = 714, TextWidth = 600;

    // Строка выполненного дела внутри списка (в координатах окна прокрутки).
    public static Rect DoneRow(int index) => new Rect(17, RowTop + index * RowStep, 479, RowHeight);
    public static float DoneHeight(int count) => count == 0 ? 0 : RowTop * 2 + count * RowStep - (RowStep - RowHeight);

    // Левая колонка и пергамент помещаются и на узких экранах; на 16:9 совпадает с макетом.
    public static Rect Frame(float width, float height)
    {
        var scale = Mathf.Min(Mathf.Max(width / MenuLayout.Width, height / MenuLayout.Height), width / 1540f, height / MenuLayout.Height);
        return new Rect((width - MenuLayout.Width * scale) / 2f, (height - MenuLayout.Height * scale) / 2f, MenuLayout.Width * scale, MenuLayout.Height * scale);
    }

    public static List<Quest> Closed(Quests quests) => Quests.All.Where(q => quests.Completed.Contains(q.id)).ToList();

    // Всё, что можно выбрать: текущее дело и выполненные. Ещё не начатые дела не показываются.
    public static List<Quest> Listed(Quests quests)
    {
        var list = Closed(quests);
        var current = quests.Current();
        if (current != null) list.Insert(0, current);
        return list;
    }

    // Выбранным остаётся прежнее дело, а если его нет в списке — текущее (или последнее выполненное).
    public static string Pick(Quests quests, string wanted)
    {
        var list = Listed(quests);
        if (list.Any(q => q.id == wanted)) return wanted;
        return quests.Current()?.id ?? list.LastOrDefault()?.id ?? "";
    }

    // Пройденные этапы; будущие не раскрываются.
    public static List<string> Passed(Quest quest, ICollection<string> flags, bool completed) =>
        quest.stages.Take(completed ? quest.stages.Length : Quests.Stage(quest, flags)).Select(s => s[1]).ToList();

    // Только то, что на самом деле выдаёт GameState.SetFlag при выполнении дела.
    public static List<string> Rewards(Quest quest)
    {
        var list = new List<string>();
        if (quest.reward > 0) list.Add(Fragments(quest.reward));
        if (quest.id == "q_workshop") list.Add("Способность: перемотка (F)");
        return list;
    }

    public static string Fragments(int count)
    {
        var tail = count % 100;
        var word = tail / 10 == 1 ? "фрагментов" : tail % 10 == 1 ? "фрагмент" : tail % 10 >= 2 && tail % 10 <= 4 ? "фрагмента" : "фрагментов";
        return $"{count} {word} времени";
    }
}

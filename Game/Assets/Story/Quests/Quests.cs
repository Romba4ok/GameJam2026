using System.Collections.Generic;

public class Quest
{
    public string id, name, description;
    public int reward;
    public string[][] stages; // { флаг, цель }
}

// Этапы закрываются сюжетными флагами, а не событиями: порядок действий игрока
// не может навсегда заблокировать сюжет. Необязательные решения (спасти ученика,
// сравнить газеты, предупредить Элеонору) этапами не являются.
public class Quests
{
    public static readonly Quest[] All =
    {
        Q("q_prologue", "Второй стук", "Кто-то уже прожил эту ночь. Письмо на столе написано вашей рукой.", 0,
            S("letter_read", "Осмотрите письмо на столе"), S("eleanor_met", "Откройте дверь: кто-то стучит"),
            S("future_newspaper_examined", "Осмотрите газету, которую принесла Элеонора"), S("photo_changed", "Поговорите с Элеонорой о снимке"),
            S("second_knock_answered", "Второй стук. Подойдите к двери и спросите, который час"), S("watch_taken", "Возьмите со стола карманные часы"),
            S("corridor_echo_seen", "Коснитесь отпечатка на стекле: часы покажут прошлое"), S("revolver_taken", "Возьмите револьвер"),
            S("london_reached", "Выйдите на улицу: найдите констебля Хейла")),
        Q("q_murder", "Убийство, которого ещё не было", "Два свидетеля. Два разных рассказа. Оба говорят правду?", 2,
            S("hale_testimony_collected", "Догоните констебля Хейла у разбитого фонаря"), S("eleanor_testimony_collected", "Выслушайте Элеонору"),
            S("lamp_echo_seen", "Эхо у разбитого фонаря (T)"), S("arch_echo_seen", "Эхо у соборной арки (T)"),
            S("street_echo_synchronized", "У арки совместите обе дорожки эха по удару колокола"), S("alibi_reconstructed", "Сделайте вывод об алиби")),
        Q("q_gate", "Проверка алиби", "Пройти маршрутом Хейла к северным воротам.", 2,
            S("gate_opened", "Поднимите решётку аварийной цепью (E)"), S("workshop_key_found", "Подберите ключи, которые обронил двойник"),
            S("messenger_met", "Человек в бордовом пальто у мастерской")),
        Q("q_workshop", "Мастерская потерянных секунд", "Найти аварийный протокол машины.", 3,
            S("workshop_entered", "Войдите в мастерскую часовщика"), S("faceless_defeated", "Расчистите вход в мастерскую"), S("blades_passed", "Замедлите лезвия (C) и пройдите"),
            S("gear_passed", "Остановите шестерню (Q), когда между зубьями откроется просвет"), S("armored_defeated", "Часовой слышит шаги: остановите время, когда откроется ядро"),
            S("drive_manual_read", "Записка у привода противовеса"), S("workshop_platform_fixed", "Запустите привод (E) и закрепите платформу средним фиксатором (E)"),
            S("clockmaker_journal_found", "Заберите журнал часовщика с платформы"), S("order_found", "Заказ с вашей подписью"),
            S("archive_cipher_partial", "Сверьте аварийный протокол на приводе"), S("doppel_plate_echo_seen", "Эхо: кто вырвал третью пластину (T)")),
        Q("q_asylum", "Лечебница забытых", "Копия протокола ушла ученику часовщика.", 3,
            S("asylum_reached", "С улицы отправляйтесь в лечебницу"), S("asylum_bell_puzzle_solved", "Прислушайтесь к звонкам и выберите открытое крыло"),
            S("bridge_restored", "Перемотайте разрушенный мост"), S("apprentice_met", "Найдите ученика в камере 13"),
            S("apprentice_echo_synchronized", "Совместите два эха по звуку упавшего подноса"), S("altered_order_reconstructed", "Сравните приказ о заключении с его эхом"),
            S("archive_key_found", "Получите ключ от архива: у ученика или в печи")),
        Q("q_archive", "Архив разрушенных линий", "Узнать, кто запустил машину.", 2,
            S("archive_entered", "Войдите в архив"), S("first_launch_heard", "Введите обратный код аварийного протокола"),
            S("emily_memory_resolved", "Решите судьбу последнего воспоминания Эмили")),
        Q("q_thirteen", "Тринадцатый удар", "Остановить машину под собором.", 0,
            S("cathedral_entered", "Спуститесь в собор"), S("trial_gear_stopped", "Пробный запуск: остановите шестерню левой заслонки (Q) и сверьте метки"),
            S("right_lever_identified", "Осмотрите правую защёлку"), S("true_brake_found", "Найдите настоящий тормоз"),
            S("anchor_1_destroyed", "Якорь I: остановите время, когда раскроется защита, и стреляйте"),
            S("anchor_2_destroyed", "Якорь II: перемотайте разрушенную площадку и отключите якорь (E)"),
            S("anchor_3_destroyed", "Якорь III: стреляйте, пока Элеонора держит заслонку"), S("ending_chosen", "Сделайте выбор у тормоза")),
    };

    public readonly HashSet<string> Completed = new HashSet<string>();

    static Quest Q(string id, string name, string description, int reward, params string[][] stages) =>
        new Quest { id = id, name = name, description = description, reward = reward, stages = stages };
    static string[] S(string flag, string objective) => new[] { flag, objective };

    // Квесты, завершённые этим вызовом (каждый ровно один раз).
    public List<Quest> Refresh(ICollection<string> flags)
    {
        var done = new List<Quest>();
        foreach (var q in All)
        {
            if (Completed.Contains(q.id)) continue;
            if (!Done(q, flags)) break;
            Completed.Add(q.id);
            done.Add(q);
        }
        return done;
    }

    public Quest Current() => System.Array.Find(All, q => !Completed.Contains(q.id));

    // Первый невыполненный этап (флаги могут ставиться не по порядку).
    public static int Stage(Quest q, ICollection<string> flags)
    {
        var i = 0;
        while (i < q.stages.Length && flags.Contains(q.stages[i][0])) i++;
        return i;
    }

    public static bool Done(Quest q, ICollection<string> flags) => System.Array.TrueForAll(q.stages, s => flags.Contains(s[0]));

    public string Objective(ICollection<string> flags)
    {
        var q = Current();
        if (q == null) return "";
        foreach (var stage in q.stages)
            if (!flags.Contains(stage[0])) return stage[1];
        return "";
    }
}

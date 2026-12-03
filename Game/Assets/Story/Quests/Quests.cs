using System.Collections.Generic;

public class Quest
{
    public string id, name, description;
    public int reward;
    public string[][] stages; // { флаг, цель }
}

// Этапы закрываются сюжетными флагами, а не событиями: порядок действий игрока
// не может навсегда заблокировать сюжет.
public class Quests
{
    public static readonly Quest[] All =
    {
        Q("q_letter", "Письмо самому себе", "Осмотреть кабинет и понять, кто написал письмо.", 0,
            S("desk_examined", "Прочитайте письмо на столе"), S("watch_taken", "Возьмите карманные часы"),
            S("revolver_taken", "Возьмите револьвер"), S("burnt_doc_restored", "У обгоревшего документа в углу нажмите T")),
        Q("q_murder", "Убийство, которого ещё не было", "Расследовать происшествие в переулке.", 1,
            S("body_found", "Выйдите на улицу и осмотрите тело в переулке"), S("constable_testimony", "Поговорите с констеблем"),
            S("eleanor_testimony", "Поговорите с Элеонорой"), S("alley_echo_seen", "Восстановите эхо в переулке (T)")),
        Q("q_alibi", "Ложное алиби", "Сопоставить показания с прошлым.", 2,
            S("alibi_solved", "Свяжите три улики на доске расследования в кабинете")),
        Q("q_workshop", "Мастерская потерянных секунд", "Пройти мастерскую часовщика.", 3,
            S("faceless_defeated", "Откройте мастерскую и победите Безликого"), S("mechanism_passed", "Подойдите к красной черте, остановите время (Q) и бегите"),
            S("armored_defeated", "Дождитесь, пока Часовой откроет ядро, и остановите время (Q)"), S("clock_puzzle_solved", "Откройте часовой замок"),
            S("clockmaker_memory_found", "Найдите воспоминание часовщика"), S("commission_read", "Заберите заказ на механизм")),
        Q("q_price", "Цена прошлого", "Вернуться в кабинет и узнать новый адрес.", 2,
            S("upgrades_seen", "В кабинете осмотрите стол улучшений"), S("second_letter_read", "Прочитайте новое письмо"),
            S("asylum_reached", "Отправляйтесь с улицы в лечебницу")),
        Q("q_witness", "Исчезнувший свидетель", "Найти человека, застрявшего в петле.", 2,
            S("bridge_restored", "Активируйте якорь и восстановите мост"), S("lullaby_found", "Найдите редкое воспоминание"),
            S("witness_resolved", "Решите судьбу свидетеля")),
        Q("q_man", "Человек, которого не существует", "Узнать правду в архиве разрушенных линий.", 2,
            S("medical_read", "Изучите медицинскую карту"), S("emily_photo_found", "Найдите фотографию девочки"),
            S("machine_proven", "На доске в архиве докажите связь Артура с механизмом")),
        Q("q_thirteen", "Тринадцатый час", "Положить конец временным циклам.", 0,
            S("cathedral_entered", "Спуститесь в подземный собор"), S("boss_defeated", "Победите Первого Артура"),
            S("ending_chosen", "Сделайте выбор у механизма")),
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
            if (Stage(q, flags) < q.stages.Length) break;
            Completed.Add(q.id);
            done.Add(q);
        }
        return done;
    }

    public Quest Current() => System.Array.Find(All, q => !Completed.Contains(q.id));

    public static int Stage(Quest q, ICollection<string> flags)
    {
        var i = 0;
        while (i < q.stages.Length && flags.Contains(q.stages[i][0])) i++;
        return i;
    }

    public string Objective(ICollection<string> flags)
    {
        var q = Current();
        if (q == null) return "";
        var i = Stage(q, flags);
        return i < q.stages.Length ? q.stages[i][1] : "";
    }
}

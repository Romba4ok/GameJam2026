using System.Linq;
using UnityEngine;

public class UpgradeNode
{
    public string name, text, icon;
    public int branch;
    public Vector2 at;
    public string[] ids; // уровни по порядку
}

// Разметка экрана «Улучшения» в пикселях референса 1672x941: три ветви вокруг циферблата.
public static class UpgradeTree
{
    public const float Radius = 64;
    public static readonly string[] Branches = { "Прошлое", "Настоящее", "Будущее" };
    public static readonly Rect[] Headers = { new Rect(196, 184, 353, 71), new Rect(1141, 184, 362, 71), new Rect(661, 545, 349, 70) };
    public static readonly Rect Clock = new Rect(672, 166, 320, 320), Panel = new Rect(1143, 505, 497, 340),
        Buy = new Rect(1167, 757, 254, 62), Back = new Rect(1438, 757, 182, 62);

    public static readonly UpgradeNode[] Nodes =
    {
        N(0, 285, 348, "Глубина перемотки", "Перемотка возвращает дальше в прошлое.", "icon_rewind", "rewind_depth_1", "rewind_depth_2"),
        N(0, 470, 348, "Наследование", "При гибели теряется меньше фрагментов: 10% вместо 30%.", "icon_time_fragment", "inheritance_1"),
        N(1, 1097, 348, "Остановка времени", "Остановка времени длится дольше.", "icon_time_stop", "stop_duration_1", "stop_duration_2"),
        N(1, 1247, 348, "Запас времени", "Больше энергии времени.", "icon_time_energy", "capacity_1"),
        N(1, 1397, 348, "Бережливость", "Способности тратят меньше энергии.", "icon_time_slow", "efficiency_1"),
        N(1, 1547, 348, "Сильнее жертва", "Жертва здоровья возвращает больше энергии.", "icon_sacrifice", "sacrifice_1"),
        N(2, 674, 706, "Временная пуля", "Особые патроны: сначала замедляющие, потом замораживающие.", "icon_revolver_ammo", "temporal_bullet_1", "temporal_bullet_2"),
        N(2, 833, 706, "Эхо выстрела", "Последний выстрел можно повторить.", "icon_echo_shot", "echo_shot_1"),
        N(2, 992, 706, "Лишний рикошет", "Пуля отскакивает ещё один раз.", "icon_time_vision", "ricochet_1"),
    };

    static UpgradeNode N(int branch, float x, float y, string name, string text, string icon, params string[] ids) =>
        new UpgradeNode { branch = branch, at = new Vector2(x, y), name = name, text = text, icon = icon, ids = ids };

    public static int Level(Progression p, UpgradeNode n) => n.ids.TakeWhile(p.Upgrades.Contains).Count();

    // Следующий уровень или null, когда куплено всё.
    public static Upgrade Next(Progression p, UpgradeNode n)
    {
        var level = Level(p, n);
        return level < n.ids.Length ? Progression.Find(n.ids[level]) : null;
    }

    public static string Fragments(int n) =>
        n + (n % 10 == 1 && n % 100 != 11 ? " фрагмент" : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14) ? " фрагмента" : " фрагментов");
}

using System.Collections.Generic;

public class Upgrade
{
    public string id, name, branch, requires;
    public int cost;
}

public class Progression
{
    // Цены балансируют тестировщики: менять только здесь.
    public static readonly Upgrade[] All =
    {
        U("rewind_depth_1", "Глубина перемотки I", "Прошлое", 3),
        U("rewind_depth_2", "Глубина перемотки II", "Прошлое", 6, "rewind_depth_1"),
        U("inheritance_1", "Наследование", "Прошлое", 5),
        U("stop_duration_1", "Остановка дольше I", "Настоящее", 3),
        U("stop_duration_2", "Остановка дольше II", "Настоящее", 6, "stop_duration_1"),
        U("capacity_1", "Запас времени", "Настоящее", 4),
        U("efficiency_1", "Дешевле способности", "Настоящее", 5),
        U("sacrifice_1", "Сильнее жертва", "Настоящее", 4),
        U("temporal_bullet_1", "Временная пуля I", "Будущее", 4),
        U("temporal_bullet_2", "Временная пуля II", "Будущее", 8, "temporal_bullet_1"),
        U("echo_shot_1", "Эхо выстрела", "Будущее", 6),
        U("ricochet_1", "Лишний рикошет", "Будущее", 5),
    };

    public readonly List<string> Abilities = new List<string> { "unlock_echo" };
    public readonly List<string> Upgrades = new List<string>();

    static Upgrade U(string id, string name, string branch, int cost, string requires = null) =>
        new Upgrade { id = id, name = name, branch = branch, cost = cost, requires = requires };

    // Обязательные способности по уже пройденному сюжету (отладочные переходы и проверки).
    public static List<string> Required(ICollection<string> flags)
    {
        var result = new List<string> { "unlock_echo" };
        if (flags.Contains("watch_taken")) result.Add("unlock_stop");
        if (flags.Contains("workshop_entered")) result.Add("unlock_slow");
        if (flags.Contains("faceless_defeated")) result.Add("unlock_rewind");
        if (flags.Contains("drive_manual_read")) result.Add("unlock_restore");
        return result;
    }

    public static Upgrade Find(string id) => System.Array.Find(All, u => u.id == id);

    public void Grant(string abilityId, IPlayer player)
    {
        if (!Abilities.Contains(abilityId)) Abilities.Add(abilityId);
        player?.UnlockAbility(abilityId);
    }

    public bool CanBuy(string id, Inventory inventory)
    {
        var u = Find(id);
        return u != null && !Upgrades.Contains(id) && (u.requires == null || Upgrades.Contains(u.requires))
            && inventory.Count("fragment") >= u.cost;
    }

    public bool Buy(string id, Inventory inventory, IPlayer player)
    {
        if (player == null || !CanBuy(id, inventory) || !player.ApplyUpgrade(id)) return false;
        inventory.Remove("fragment", Find(id).cost);
        Upgrades.Add(id);
        return true;
    }

    public void Reapply(IPlayer player)
    {
        if (player == null) return;
        player.ResetRun();
        foreach (var a in Abilities) player.UnlockAbility(a);
        foreach (var u in Upgrades) player.ApplyUpgrade(u);
    }

    public void Clear()
    {
        Abilities.Clear();
        Abilities.Add("unlock_echo");
        Upgrades.Clear();
    }
}

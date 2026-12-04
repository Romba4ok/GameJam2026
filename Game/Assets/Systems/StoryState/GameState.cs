using System;
using System.Collections.Generic;
using UnityEngine;

// Всё, что переживает смерть, переходы и сохранение. Персонаж сюда только подключается.
public class GameState
{
    public const float EchoCost = 8f;

    public readonly Inventory Inventory = new Inventory();
    public readonly Progression Progression = new Progression();
    public readonly Quests Quests = new Quests();
    public readonly BoardNotes Board = new BoardNotes();
    public readonly HashSet<string> Flags = new HashSet<string>();
    public readonly HashSet<string> Claimed = new HashSet<string>();
    public readonly HashSet<string> Restored = new HashSet<string>();
    public int Cycles;
    public string Location = "Office";
    public string Ending = "";
    public bool Dead;
    public IPlayer Player;
    public event Action Changed;
    public event Action<string> Notice;
    public event Action<Quest> QuestClosed;

    public bool Has(string flag) => Flags.Contains(flag);
    void Touch() => Changed?.Invoke();
    public void BoardChanged() => Touch(); // нить или карточка на доске: попадёт в автосохранение

    public void SetFlag(string flag)
    {
        if (string.IsNullOrEmpty(flag) || !Flags.Add(flag)) return;
        if (flag == "faceless_defeated") Grant("unlock_stop", "Открыта способность: остановка времени (Q)");
        if (flag == "asylum_reached") Grant("unlock_slow", "Открыта способность: замедление времени (C)");
        if (flag == "asylum_anchor") Grant("unlock_restore", "Открыта способность: восстановление прошлого");
        foreach (var q in Quests.Refresh(Flags))
        {
            Notice?.Invoke("Квест выполнен: " + q.name);
            if (q.reward > 0) Inventory.Add("fragment", q.reward);
            if (q.id == "q_workshop") Grant("unlock_rewind", "Открыта способность: перемотка (F)");
            QuestClosed?.Invoke(q);
        }
        Touch();
    }

    void Grant(string ability, string message)
    {
        Progression.Grant(ability, Player);
        Notice?.Invoke(message);
    }

    public bool Give(string id)
    {
        if (!Inventory.Add(id)) return false;
        Notice?.Invoke("Получено: " + ItemDb.Items[id].name);
        Touch();
        return true;
    }

    public bool Claim(string rewardId) => !string.IsNullOrEmpty(rewardId) && Claimed.Add(rewardId);

    public void CollectMemory(string kind, int amount, string rewardId)
    {
        if (amount <= 0 || !Claim(rewardId)) return;
        var id = ItemDb.Items.ContainsKey(kind) ? kind : "fragment";
        Inventory.Add(id, amount);
        Notice?.Invoke($"Получено: {ItemDb.Items[id].name} x{amount}");
        Touch();
    }

    // Сюжетные враги: идентификатор размещения начинается с типа.
    public void EnemyDefeated(string enemyId)
    {
        Claim(enemyId);
        if (enemyId.StartsWith("faceless")) SetFlag("faceless_defeated");
        else if (enemyId.StartsWith("clockwork")) SetFlag("armored_defeated");
        Touch();
    }

    public void BossDefeated(string bossId)
    {
        if (bossId == "doppelganger") SetFlag("boss_defeated");
    }

    public ConclusionResult Conclude(ICollection<string> selected)
    {
        var result = Investigation.Submit(selected, Inventory, Flags);
        if (!result.ok) return result;
        if (result.id == "alibi") Give("key_workshop");
        SetFlag(result.flag);
        return result;
    }

    // Энергия списывается только за новое эхо; повторный просмотр бесплатен и без награды.
    public bool ViewEcho(string echoId, string evidenceId, string flag, out bool isNew)
    {
        isNew = false;
        if (Player == null || !Player.HasAbility("unlock_echo")) return false;
        if (Has("seen_" + echoId)) return true;
        if (!Player.TrySpendTime(Player.Cost(EchoCost))) return false;
        isNew = true;
        SetFlag("seen_" + echoId);
        if (!string.IsNullOrEmpty(evidenceId)) Give(evidenceId);
        SetFlag(flag);
        return true;
    }

    public bool Restore(ITemporalObject target, float cost, string flag)
    {
        if (Player == null || !Player.HasAbility("unlock_restore") || !target.CanRestore()) return false;
        var before = Player.GetStats().energy;
        if (!Player.TrySpendTime(Player.Cost(cost))) return false;
        var spent = before - Player.GetStats().energy;
        if (!target.RestorePast())
        {
            Player.RestoreTime(spent);
            return false;
        }
        Restored.Add(target.ObjectId);
        SetFlag(flag);
        Touch();
        return true;
    }

    // sacrifice спасает свидетеля, absorb закрывает этот путь, keep позволяет вернуться.
    public bool ResolveWitness(string action)
    {
        if (Has("witness_saved") || !Inventory.Use("memory_lullaby", action, true)) return false;
        if (action == "sacrifice")
        {
            Give("testimony_witness");
            SetFlag("witness_saved");
        }
        SetFlag("witness_resolved");
        Touch();
        return true;
    }

    public bool UseMemory(string id, string action)
    {
        if (!Inventory.Use(id, action)) return false;
        Touch();
        return true;
    }

    public bool Buy(string upgradeId)
    {
        if (!Progression.Buy(upgradeId, Inventory, Player)) return false;
        Touch();
        return true;
    }

    // Наследование после смерти. Возвращает число потерянных фрагментов, -1 если смерть уже обрабатывается.
    public int Inherit()
    {
        if (Dead) return -1;
        Dead = true;
        Cycles++;
        var lost = Inventory.Count("fragment") * (Progression.Upgrades.Contains("inheritance_1") ? 10 : 30) / 100;
        if (lost > 0) Inventory.Remove("fragment", lost);
        Touch();
        return lost;
    }

    public void Respawn(Vector3 position, Quaternion rotation)
    {
        if (!Dead || Player == null) return;
        Player.SpawnAt(position, rotation, true);
        Player.SetControlsEnabled(true);
        Dead = false;
    }

    public List<string> AvailableEndings() => Endings.Available(Flags, Inventory);

    public bool ChooseEnding(string id)
    {
        if (Has("ending_chosen") || !AvailableEndings().Contains(id)) return false;
        Ending = id;
        SetFlag("ending_chosen");
        return true;
    }

    public void Reset()
    {
        Inventory.Clear();
        Progression.Clear();
        Quests.Completed.Clear();
        Board.Clear();
        Flags.Clear();
        Claimed.Clear();
        Restored.Clear();
        Cycles = 0;
        Location = "Office";
        Ending = "";
        Dead = false;
        Player?.ResetRun();
        Touch();
    }

    public SaveData ToData()
    {
        var d = new SaveData { version = SaveSystem.Version, location = Location, ending = Ending, cycles = Cycles };
        d.flags.AddRange(Flags);
        d.claimed.AddRange(Claimed);
        d.restored.AddRange(Restored);
        d.completed.AddRange(Quests.Completed);
        d.abilities.AddRange(Progression.Abilities);
        d.upgrades.AddRange(Progression.Upgrades);
        foreach (var p in Inventory.Items) { d.itemIds.Add(p.Key); d.itemCounts.Add(p.Value); }
        foreach (var p in Inventory.Fates) { d.fateIds.Add(p.Key); d.fates.Add(p.Value); }
        Board.Write(d);
        return d;
    }

    public void FromData(SaveData d)
    {
        Reset();
        Location = SaveSystem.IsLocation(d.location) ? d.location : "Office";
        Ending = d.ending ?? "";
        Cycles = Math.Max(0, d.cycles);
        Flags.UnionWith(d.flags ?? new List<string>());
        Claimed.UnionWith(d.claimed ?? new List<string>());
        Restored.UnionWith(d.restored ?? new List<string>());
        Quests.Completed.UnionWith(d.completed ?? new List<string>());
        foreach (var a in d.abilities ?? new List<string>())
            if (!Progression.Abilities.Contains(a)) Progression.Abilities.Add(a);
        foreach (var u in d.upgrades ?? new List<string>())
            if (Progression.Find(u) != null && !Progression.Upgrades.Contains(u)) Progression.Upgrades.Add(u);
        for (var i = 0; i < Math.Min(d.itemIds?.Count ?? 0, d.itemCounts?.Count ?? 0); i++)
            if (d.itemIds[i] != null && ItemDb.Items.ContainsKey(d.itemIds[i]) && d.itemCounts[i] > 0)
                Inventory.Items[d.itemIds[i]] = d.itemCounts[i];
        for (var i = 0; i < Math.Min(d.fateIds?.Count ?? 0, d.fates?.Count ?? 0); i++)
            if (d.fateIds[i] != null) Inventory.Fates[d.fateIds[i]] = d.fates[i];
        Board.Read(d, Inventory, Flags);
        Progression.Reapply(Player);
        Touch();
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Всё, что переживает смерть, переходы и сохранение. Персонаж сюда только подключается.
// Три разных механики времени:
//   перемотка персонажа (F) — только позиция и здоровье, сюжет не трогает;
//   локальная перемотка механизма — одно состояние объекта, сюжет не трогает;
//   полный сброс (тринадцатый удар) — BeginNextCycle: новая ночь, наследуется только разрешённое.
public class GameState
{
    public const float EchoCost = 8f, LocalRewindCost = 10f;

    public readonly Inventory Inventory = new Inventory();
    public readonly Progression Progression = new Progression();
    public readonly Quests Quests = new Quests();
    public readonly BoardNotes Board = new BoardNotes();
    public readonly HashSet<string> Flags = new HashSet<string>();
    public readonly HashSet<string> Claimed = new HashSet<string>();
    public readonly HashSet<string> Restored = new HashSet<string>();
    public readonly HashSet<string> Unlocked = new HashSet<string>(); // достижения: переживают циклы
    public int Cycles;
    public readonly List<string> Deaths = new List<string>();
    public string Location = "Office";
    public string Ending = "";
    public string Message = "";    // записка, оставленная следующей версии
    public string Inherited = "";  // записка, полученная от прошлой версии
    public bool Dead;
    public IPlayer Player;
    public event Action Changed;
    public event Action<string> Notice;
    public event Action<string> Taken; // вещь попала в руки: интерфейс показывает, что именно
    public event Action<Quest> QuestClosed;
    public event Action<string> Cue; // звуковые и визуальные сюжетные события: knock, bell, voice

    // Способность выдаётся до первого препятствия, которое её требует.
    static readonly Dictionary<string, (string ability, string text)> Grants = new Dictionary<string, (string, string)>
    {
        ["watch_taken"] = ("unlock_stop", "Открыта способность: остановка времени (Q)"),
        ["workshop_entered"] = ("unlock_slow", "Открыта способность: замедление времени (C)"),
        ["faceless_defeated"] = ("unlock_rewind", "Открыта способность: перемотка себя (F)"),
        ["drive_manual_read"] = ("unlock_restore", "Открыта способность: локальная перемотка механизма (E у механизма)"),
    };

    public bool Has(string flag) => Flags.Contains(flag);
    void Touch() => Changed?.Invoke();
    public void BoardChanged() => Touch(); // нить или карточка на доске: попадёт в автосохранение

    public void SetFlag(string flag)
    {
        if (string.IsNullOrEmpty(flag) || !Flags.Add(flag)) return;
        if (Grants.TryGetValue(flag, out var grant)) Grant(grant.ability, grant.text);
        var title = Achievements.Title(flag);
        if (title != null && Unlocked.Add(flag)) Notice?.Invoke("Достижение: «" + title + "»");
        // Цепочки сюжета, которые не зависят от интерфейса.
        if (flag == "letter_read") Cue?.Invoke("knock");
        if (flag == "stove_restored")
        {
            Give("key_archive");
            SetFlag("archive_key_found");
        }
        if (flag == "apprentice_echo_synchronized") SetFlag("archive_cipher_complete");
        if (flag == "emergency_protocol_understood") SetFlag("newspaper_timelines_compared");
        if (flag == "anchor_3_destroyed") SetFlag("boss_defeated");
        foreach (var q in Quests.Refresh(Flags))
        {
            Notice?.Invoke("Глава завершена: " + q.name);
            if (q.reward > 0) Inventory.Add("fragment", q.reward);
            QuestClosed?.Invoke(q);
        }
        Touch();
    }

    void Grant(string ability, string message)
    {
        if (Progression.Abilities.Contains(ability)) return;
        Progression.Grant(ability, Player);
        Notice?.Invoke(message);
    }

    public bool Give(string id)
    {
        if (!Inventory.Add(id)) return false;
        Taken?.Invoke(id); // о находке говорит плашка «Получено»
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
        Taken?.Invoke(id);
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

    public void AnchorDestroyed(int index)
    {
        if (index < 1 || index > 3) return;
        SetFlag($"anchor_{index}_destroyed");
    }

    // ---------- расследование ----------

    // Вывод на доске: тот же флаг, что и ответ на вопрос расследования.
    public ConclusionResult Conclude(ICollection<string> selected)
    {
        var result = Investigation.Submit(selected, Inventory, Flags);
        if (result.ok) SetFlag(result.flag);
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

    public bool CanSync(EchoPuzzle p) => p != null && p.needs.All(Has);

    // Неверный сдвиг ничего не открывает и ничего не стоит: можно пробовать снова.
    public bool TrySync(string puzzleId, float shift)
    {
        var p = Timeline.Find(puzzleId);
        if (!CanSync(p) || !p.Aligned(shift)) return false;
        if (Has(p.flag)) return true;
        if (!string.IsNullOrEmpty(p.item)) Give(p.item);
        SetFlag(p.flag);
        return true;
    }

    public bool Answer(AlibiQuestion q, int index)
    {
        if (q == null || index != q.correct) return false;
        if (Has(q.flag)) return true;
        if (!string.IsNullOrEmpty(q.item)) Give(q.item);
        SetFlag(q.flag);
        return true;
    }

    public bool EnterCipher(IList<string> symbols)
    {
        if (!Has("archive_cipher_complete") || !Cipher.Check(symbols)) return false;
        if (Has("first_launch_heard")) return true;
        Give("doc_first_launch");
        SetFlag("archive_unlocked");
        SetFlag("first_launch_heard");
        return true;
    }

    // Ложный звонок: два настоящих звонка, третий — эхо. Северное крыло заперто, южное открыто.
    public const string OpenWing = "south";

    public bool ChooseWing(string wing)
    {
        if (!Has("asylum_bells_heard")) return false;
        if (wing != OpenWing)
        {
            SetFlag("asylum_wrong_wing"); // наблюдение остаётся в журнале
            return false;
        }
        SetFlag("asylum_bell_puzzle_solved");
        return true;
    }

    // ---------- время ----------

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
        Flags.Remove(target.ObjectId + "_broken");
        SetFlag(flag);
        Touch();
        return true;
    }

    // Локальная перемотка механизма: платится энергией, сюжет не меняет.
    public bool PayLocalRewind()
    {
        if (Player == null || !Player.HasAbility("unlock_restore")) return false;
        return Player.TrySpendTime(Player.Cost(LocalRewindCost));
    }

    public void Break(string objectId)
    {
        Restored.Remove(objectId);
        Flags.Add(objectId + "_broken");
        Touch();
    }

    // ---------- воспоминания и жертва ----------

    // Ученик: sacrifice спасает, absorb даёт улучшение и закрывает путь, keep позволяет вернуться.
    // Предмет нельзя одновременно пожертвовать и поглотить: Inventory.Use проверяет судьбу.
    public bool ResolveApprentice(string action)
    {
        if (Has("apprentice_saved") || !Has("cell_door_held") && action == "sacrifice") return false;
        if (!Inventory.Use("memory_lullaby", action, true)) return false;
        if (action == "sacrifice")
        {
            SetFlag("rare_memory_sacrificed");
            SetFlag("apprentice_saved");
        }
        else if (action == "absorb")
        {
            Absorb("memory_lullaby");
            SetFlag("apprentice_lost");
        }
        SetFlag("apprentice_resolved");
        Touch();
        return true;
    }

    // Поглощение уникального воспоминания: настоящее улучшение часов, а если оно уже есть — фрагменты.
    void Absorb(string id)
    {
        var item = ItemDb.Items[id];
        if (Player != null && item.upgrade != null && !Progression.Upgrades.Contains(item.upgrade) && Player.ApplyUpgrade(item.upgrade))
        {
            Progression.Upgrades.Add(item.upgrade);
            Notice?.Invoke("Часы усилены: " + Progression.Find(item.upgrade).name);
        }
        else Inventory.Add("fragment", item.value);
    }

    public bool UseMemory(string id, string action)
    {
        if (!Inventory.Use(id, action)) return false;
        if (action == "absorb") Absorb(id);
        if (id == "memory_emily")
        {
            SetFlag(action == "keep" ? "emily_memory_preserved" : "emily_memory_consumed");
            SetFlag("emily_memory_resolved");
        }
        Touch();
        return true;
    }

    public bool Buy(string upgradeId)
    {
        if (!Progression.Buy(upgradeId, Inventory, Player)) return false;
        Touch();
        return true;
    }

    // ---------- смерть ----------

    static string Place(string location) => location == "Office" ? "кабинет" : location == "London" ? "улица" : location == "Clockmaker" ? "мастерская"
        : location == "Asylum" ? "лечебница" : location == "Archive" ? "архив" : location == "Cathedral" ? "собор" : "испытание";

    // Смерть не сбрасывает ночь: возвращает к последней точке, сюжет и решения остаются.
    public int Inherit()
    {
        if (Dead) return -1;
        Dead = true;
        var lost = Inventory.Count("fragment") * (Progression.Upgrades.Contains("inheritance_1") ? 10 : 30) / 100;
        if (lost > 0) Inventory.Remove("fragment", lost);
        Deaths.Add($"Ночь {Cycles + 1}, {Place(Location)}: гибель, потеряно фрагментов — {lost}");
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

    // ---------- финал ----------

    public List<string> AvailableEndings() => Endings.Available(Flags);

    public bool LeaveMessage(string id)
    {
        if (Has("ending_chosen") || !Inheritance.Exists(id)) return false;
        Message = id;
        SetFlag("final_message_selected");
        Touch();
        return true;
    }

    public bool ChooseEnding(string id)
    {
        if (Has("ending_chosen") || !AvailableEndings().Contains(id)) return false;
        Ending = id;
        SetFlag("ending_" + id);
        SetFlag("ending_chosen");
        return true;
    }

    // Полный сброс: новая ночь. Наследуются способности, улучшения, фрагменты, достижения,
    // счётчик циклов и одна записка. Ночь, предметы, решения и награды начинаются заново.
    public bool BeginNextCycle()
    {
        if (Ending != "midnight") return false;
        var message = Message;
        var fragments = Inventory.Count("fragment");
        var abilities = Progression.Abilities.ToList();
        var upgrades = Progression.Upgrades.ToList();
        var cycles = Cycles + 1;
        var unlocked = Unlocked.ToList();
        var deaths = Deaths.ToList();
        Reset();
        Cycles = cycles;
        Deaths.AddRange(deaths);
        Unlocked.UnionWith(unlocked);
        foreach (var a in abilities) Progression.Grant(a, Player);
        foreach (var u in upgrades)
            if (!Progression.Upgrades.Contains(u)) Progression.Upgrades.Add(u);
        Progression.Reapply(Player); // каждое улучшение применяется ровно один раз
        if (fragments > 0) Inventory.Add("fragment", fragments);
        Inherited = message;
        ApplyInheritance();
        Touch();
        return true;
    }

    // Эффект записки прошлой версии. Вызывается в начале ночи и после загрузки не повторяется (флаги).
    void ApplyInheritance()
    {
        SetFlag("looped");
        if (Inherited == "") return;
        SetFlag("inherit_" + Inherited.Substring(4)); // inherit_eleanor, inherit_bell, inherit_drawing
        if (Inherited == "msg_bell")
        {
            // Восстановленная хронология первого расследования.
            foreach (var f in new[] { "lamp_echo_seen", "arch_echo_seen", "seen_lamp", "seen_arch" }) SetFlag(f);
            Inventory.Add("echo_lamp");
            Inventory.Add("echo_arch");
            Inventory.Add("doc_chronology");
            SetFlag("street_echo_synchronized");
        }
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
        Deaths.Clear();
        Cycles = 0;
        Location = "Office";
        Ending = "";
        Message = "";
        Inherited = "";
        Dead = false;
        Player?.ResetRun();
        Touch();
    }

    public SaveData ToData()
    {
        var d = new SaveData
        {
            version = SaveSystem.Version, location = Location, ending = Ending, cycles = Cycles, message = Message, inherited = Inherited,
        };
        d.flags.AddRange(Flags);
        d.claimed.AddRange(Claimed);
        d.restored.AddRange(Restored);
        d.completed.AddRange(Quests.Completed);
        d.abilities.AddRange(Progression.Abilities);
        d.upgrades.AddRange(Progression.Upgrades);
        d.achievements.AddRange(Unlocked);
        d.deaths.AddRange(Deaths);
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
        Message = Inheritance.Exists(d.message) ? d.message : "";
        Inherited = Inheritance.Exists(d.inherited) ? d.inherited : "";
        Cycles = Math.Max(0, d.cycles);
        Flags.UnionWith(d.flags ?? new List<string>());
        Claimed.UnionWith(d.claimed ?? new List<string>());
        Restored.UnionWith(d.restored ?? new List<string>());
        Unlocked.UnionWith(d.achievements ?? new List<string>());
        Deaths.AddRange(d.deaths ?? new List<string>());
        Quests.Completed.UnionWith(d.completed ?? new List<string>());
        foreach (var a in d.abilities ?? new List<string>())
            if (!Progression.Abilities.Contains(a)) Progression.Abilities.Add(a);
        foreach (var u in d.upgrades ?? new List<string>())
            if (Progression.Find(u) != null && !Progression.Upgrades.Contains(u)) Progression.Upgrades.Add(u);
        for (var i = 0; i < Math.Min(d.itemIds?.Count ?? 0, d.itemCounts?.Count ?? 0); i++)
            if (d.itemIds[i] != null && ItemDb.Items.ContainsKey(d.itemIds[i]) && d.itemCounts[i] > 0)
                Inventory.Items[d.itemIds[i]] = ItemDb.Items[d.itemIds[i]].stack ? d.itemCounts[i] : 1;
        for (var i = 0; i < Math.Min(d.fateIds?.Count ?? 0, d.fates?.Count ?? 0); i++)
            if (d.fateIds[i] != null) Inventory.Fates[d.fateIds[i]] = d.fates[i];
        Board.Read(d, Inventory, Flags);
        Progression.Reapply(Player);
        Touch();
    }

    // ---------- разговоры ----------

    // Применяет узел разговора. Возвращает id узла после маршрутизации.
    public string EnterDialog(string id)
    {
        id = Dialogs.Resolve(id, this);
        if (!Dialogs.Nodes.TryGetValue(id, out var node)) return null;
        if (node.item != "") Give(node.item);
        if (node.flag != "") SetFlag(node.flag);
        Act(node.action);
        return id;
    }

    public void ChooseOption(DialogOption o)
    {
        if (o.item != "") Give(o.item);
        if (o.flag != "") SetFlag(o.flag);
        Act(o.action);
    }

    void Act(string action)
    {
        switch (action)
        {
            case "knock2": Cue?.Invoke("knock"); break;
            case "voice_heard": SetFlag("voice_heard"); Cue?.Invoke("voice"); break;
            case "warn_eleanor": SetFlag("eleanor_warned"); break;
            case "rescue_sacrifice": ResolveApprentice("sacrifice"); break;
            case "rescue_absorb": ResolveApprentice("absorb"); break;
        }
    }
}

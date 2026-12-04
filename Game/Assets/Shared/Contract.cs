using System;
using UnityEngine;

// Общий контракт игровой части и мира. Описание: Assets/Shared/INTEGRATION.md.
public struct PlayerStats
{
    public float health, maxHealth, energy, maxEnergy;
    public int ammo, reserveAmmo;
}

public interface IPlayer
{
    bool ApplyUpgrade(string upgradeId);
    bool HasUpgrade(string upgradeId);
    void UnlockAbility(string abilityId);
    bool HasAbility(string abilityId);
    bool TrySpendTime(float amount);
    void RestoreTime(float amount);
    PlayerStats GetStats();
    void SetControlsEnabled(bool enabled);
    void SpawnAt(Vector3 position, Quaternion rotation, bool restore);
    void ResetRun();
    void Resupply(); // патроны в безопасных точках
}

public interface ITemporalObject
{
    string ObjectId { get; }
    string State { get; }
    bool CanRestore();
    bool RestorePast();
}

public static class PlayerCosts
{
    // efficiency_1 удешевляет любую способность на 20%.
    public static float Cost(this IPlayer player, float baseCost) => player.HasUpgrade("efficiency_1") ? baseCost * 0.8f : baseCost;
}

public static class GameEvents
{
    public static event Action<string, int, string> MemoryCollected; // kind, amount, rewardId
    public static event Action<string> EnemyDefeated;
    public static event Action<string> BossDefeated;
    public static event Action PlayerDied;
    public static event Action<PlayerStats> PlayerStatsChanged;
    public static event Action<string> AbilityUsed;
    public static event Action<string> AbilityUnlocked;
    public static event Action<string, string> TemporalObjectChanged; // objectId, state
    public static event Action RicochetKill;
    public static event Action<int> SacrificeUsed;
    public static event Action<string> Hint; // короткое сообщение игроку
    public static event Action<int> AnchorDestroyed; // номер временного якоря Первого Артура (1..3)

    public static void RaiseMemoryCollected(string kind, int amount, string rewardId) => MemoryCollected?.Invoke(kind, amount, rewardId);
    public static void RaiseEnemyDefeated(string enemyId) => EnemyDefeated?.Invoke(enemyId);
    public static void RaiseBossDefeated(string bossId) => BossDefeated?.Invoke(bossId);
    public static void RaisePlayerDied() => PlayerDied?.Invoke();
    public static void RaisePlayerStatsChanged(PlayerStats stats) => PlayerStatsChanged?.Invoke(stats);
    public static void RaiseAbilityUsed(string abilityId) => AbilityUsed?.Invoke(abilityId);
    public static void RaiseAbilityUnlocked(string abilityId) => AbilityUnlocked?.Invoke(abilityId);
    public static void RaiseTemporalObjectChanged(string objectId, string state) => TemporalObjectChanged?.Invoke(objectId, state);
    public static void RaiseRicochetKill() => RicochetKill?.Invoke();
    public static void RaiseSacrificeUsed(int amount) => SacrificeUsed?.Invoke(amount);
    public static void RaiseHint(string text) => Hint?.Invoke(text);
    public static void RaiseAnchorDestroyed(int index) => AnchorDestroyed?.Invoke(index);
}

using System;
using UnityEngine;

// ВРЕМЕННЫЙ контракт с разработчиком №1. Когда появится Assets/Shared, этот файл
// переезжает туда (имена те же) и здесь удаляется.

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
}

public interface ITemporalObject
{
    string ObjectId { get; }
    string State { get; }
    bool CanRestore();
    bool RestorePast();
}

public static class GameEvents
{
    public static event Action<string, int, string> MemoryCollected; // kind, amount, rewardId
    public static event Action<string> EnemyDefeated;
    public static event Action<string> BossDefeated;
    public static event Action PlayerDied;
    public static event Action<string> AbilityUsed;

    public static void RaiseMemoryCollected(string kind, int amount, string rewardId) => MemoryCollected?.Invoke(kind, amount, rewardId);
    public static void RaiseEnemyDefeated(string enemyId) => EnemyDefeated?.Invoke(enemyId);
    public static void RaiseBossDefeated(string bossId) => BossDefeated?.Invoke(bossId);
    public static void RaisePlayerDied() => PlayerDied?.Invoke();
    public static void RaiseAbilityUsed(string abilityId) => AbilityUsed?.Invoke(abilityId);
}

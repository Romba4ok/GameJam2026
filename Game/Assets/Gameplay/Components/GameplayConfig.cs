using UnityEngine;

// Баланс боя и времени. Менять в Inspector: Assets/Gameplay/Resources/GameplayConfig.asset.
public class GameplayConfig : ScriptableObject
{
    [Header("Персонаж")]
    public float maxHealth = 100f, baseEnergy = 60f, capacityBonus = 20f;
    public float walkSpeed = 4.8f, runSpeed = 6.8f;
    public float dodgeSpeed = 12f, dodgeTime = 0.28f, dodgeCooldown = 0.9f;

    [Header("Время: цена и длительность по уровням")]
    public float stopCost = 12f;
    public float[] stopDuration = { 2f, 4f, 6f };
    public float rewindCost = 18f;
    public float[] rewindDepth = { 3f, 5f, 8f };
    public float slowCost = 10f, slowDuration = 4f, slowFactor = 0.35f;
    public float sacrificeHealth = 20f, sacrificeGain = 20f, sacrificeGainUpgraded = 30f;

    [Header("Револьвер")]
    public int magazine = 6, reserve = 12, reserveMax = 36, boxRounds = 6; // reserve — с чем Артур начинает; дальше патроны только подбирать
    public float damage = 25f, fireInterval = 0.38f, reloadTime = 1.4f, range = 60f;
    public float temporalBulletCost = 4f, echoShotCost = 8f;

    [Header("Трость")]
    public float caneDamage = 20f, caneReach = 1.3f, caneTime = 0.55f, caneCooldown = 0.75f;

    [Header("Модели из Assets/Art")]
    public GameObject revolverModel, caneModel;
    public GameObject ammoNormal, ammoTemporal, ammoEcho;
    public GameObject heroModel, bossModel, clockworkModel, facelessModel, forgottenModel, timeEaterModel, anchorModel;
    public AnimationClip clockworkWalk, clockworkAttack, eaterIdle, eaterWalk, eaterAttack;
    public AnimationClip facelessIdle, facelessWalk, facelessAttack;
    public AnimationClip eleanorWalk; // запекает SceneBuilder из Eleanor@Walk.fbx

    [Header("Награды")]
    public float energyPerKill = 15f, energyPerTimeEater = 30f;

    static GameplayConfig cached;
    public static GameplayConfig Current
    {
        get
        {
            if (cached == null) cached = Resources.Load<GameplayConfig>("GameplayConfig");
            if (cached == null) cached = CreateInstance<GameplayConfig>();
            return cached;
        }
    }
}

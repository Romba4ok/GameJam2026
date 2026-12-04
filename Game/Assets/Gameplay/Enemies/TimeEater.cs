using UnityEngine;

// Пожиратель времени: крадёт энергию ударом и возвращает больше после гибели.
public class TimeEater : Enemy
{
    public const float Drain = 12f;

    protected override void Configure()
    {
        Title = "Пожиратель времени";
        MaxHealth = 100f;
        Speed = 2.1f;
        Damage = 8f;
        height = 1.8f;
        radius = 0.55f;
        color = Fx.Future;
    }

    protected override void Build() => Model(GameplayConfig.Current.timeEaterModel);

    protected override void Strike(PlayerController player)
    {
        if (!player.TakeDamage(Damage)) return;
        player.DrainTime(Drain);
        Fx.Ring(player.transform.position + Vector3.up, 1.2f, Fx.Future, 0.5f);
    }

    protected override float EnergyReward => GameplayConfig.Current.energyPerTimeEater;
}

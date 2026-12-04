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

    Transform model;

    protected override void Build() => model = Model(GameplayConfig.Current.timeEaterModel);

    protected override void Pose(float own, float moved)
    {
        var c = GameplayConfig.Current;
        Act(model, c.eaterIdle, c.eaterWalk, c.eaterAttack, 0.58f, 1.3f, own, moved);
    }

    protected override void Show() { } // наклон в замахе уже есть в клипе

    protected override void Strike(PlayerController player)
    {
        if (!player.TakeDamage(Damage)) return;
        player.DrainTime(Drain);
        Fx.Ring(player.transform.position + Vector3.up, 1.2f, Fx.Future, 0.5f);
    }

    protected override float EnergyReward => GameplayConfig.Current.energyPerTimeEater;
}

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

    protected override void Build()
    {
        var hide = Fx.Mat(Fx.Hex("43264F"));
        Part(PrimitiveType.Sphere, new Vector3(0, 0.95f, 0), new Vector3(1.15f, 1.35f, 1f), hide);
        Part(PrimitiveType.Sphere, new Vector3(0, 0.98f, 0.46f), new Vector3(0.62f, 0.5f, 0.2f), Fx.Mat(Fx.Rift, true), "Maw");
        foreach (var side in new[] { -1, 1 })
        {
            Part(PrimitiveType.Sphere, new Vector3(side * 0.24f, 1.46f, 0.38f), Vector3.one * 0.14f, Fx.Mat(Fx.Present, true));
            Part(PrimitiveType.Cylinder, new Vector3(side * 0.32f, 0.18f, 0), new Vector3(0.22f, 0.18f, 0.22f), hide);
        }
    }

    protected override void Strike(PlayerController player)
    {
        if (!player.TakeDamage(Damage)) return;
        player.DrainTime(Drain);
        Fx.Ring(player.transform.position + Vector3.up, 1.2f, Fx.Future, 0.5f);
    }

    protected override float EnergyReward => GameplayConfig.Current.energyPerTimeEater;
}

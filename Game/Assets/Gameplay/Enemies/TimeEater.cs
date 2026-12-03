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
        var hide = Fx.Look("Leather", Fx.Hex("9A62AC"));
        var bone = Fx.Mat(Fx.Hex("C9BBA2"));
        Part(PrimitiveType.Sphere, new Vector3(0, 0.95f, 0), new Vector3(1.15f, 1.3f, 1f), hide);
        Part(PrimitiveType.Sphere, new Vector3(0, 1.5f, -0.12f), new Vector3(0.75f, 0.55f, 0.68f), hide);
        Part(PrimitiveType.Sphere, new Vector3(0, 0.98f, 0.46f), new Vector3(0.6f, 0.46f, 0.16f), Fx.Mat(Fx.Rift, true), "Maw");
        var tooth = Shapes.Lathe(6, new Vector2(0.035f, 0), new Vector2(0, 0.13f));
        for (var i = 0; i < 12; i++)
        {
            var a = i * Mathf.PI / 6;
            Shapes.Make(visual, "Tooth", tooth, bone, new Vector3(Mathf.Cos(a) * 0.3f, 0.98f + Mathf.Sin(a) * 0.23f, 0.52f), Quaternion.Euler(0, 0, a * Mathf.Rad2Deg + 90));
        }
        for (var i = 0; i < 5; i++)
            Shapes.Make(visual, "Spine", Shapes.Lathe(6, new Vector2(0.07f, 0), new Vector2(0, 0.34f)), bone, new Vector3(0, 1.72f - i * 0.2f, -0.35f - Mathf.Sin(i * 0.7f) * 0.14f), Quaternion.Euler(-35 - i * 17, 0, 0));
        foreach (var side in new[] { -1, 1 })
        {
            Part(PrimitiveType.Sphere, new Vector3(side * 0.22f, 1.5f, 0.24f), Vector3.one * 0.11f, Fx.Mat(Fx.Present, true));
            Shapes.Make(visual, "Paw", Shapes.Lathe(10, new Vector2(0.17f, 0.02f), new Vector2(0.09f, 0.16f), new Vector2(0.15f, 0.5f)), hide, new Vector3(side * 0.34f, 0, 0.05f));
            Shapes.Make(visual, "Arm", Shapes.Lathe(8, new Vector2(0.02f, -0.62f), new Vector2(0.07f, -0.4f), new Vector2(0.12f, 0.02f)), hide, new Vector3(side * 0.55f, 1.15f, 0.15f), Quaternion.Euler(-30, 0, side * 24));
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

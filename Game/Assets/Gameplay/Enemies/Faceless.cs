using UnityEngine;

// Безликий: высокий, потерявший прошлое. Преследует и бьёт вблизи.
public class Faceless : Enemy
{
    protected override void Configure()
    {
        Title = "Безликий";
        MaxHealth = 75f;
        height = 2.2f;
        color = Fx.Hex("8C9199");
    }

    Transform shards;

    protected override void Build() => shards = Fx.Find(Model(GameplayConfig.Current.facelessModel), "Shards");

    // Осколки времени кружат у головы и замирают вместе с ним.
    protected override void Advance(float own) => shards.Rotate(0, own * 40f, 0, Space.Self);
}

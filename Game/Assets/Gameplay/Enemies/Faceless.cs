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
    Animation rags;
    float swayed;

    protected override void Build()
    {
        var model = Model(GameplayConfig.Current.facelessModel);
        shards = Fx.Find(model, "Shards");
        // Клип лохмотьев ведём сами: сам по себе он не замер бы вместе с врагом.
        rags = model.GetComponent<Animation>();
        rags.playAutomatically = false;
        rags.enabled = false;
    }

    // Осколки времени кружат у головы, лохмотья колышутся; всё замирает вместе с ним.
    protected override void Advance(float own)
    {
        shards.Rotate(0, own * 40f, 0, Space.Self);
        rags.clip.SampleAnimation(rags.gameObject, (swayed += own) % rags.clip.length);
    }
}

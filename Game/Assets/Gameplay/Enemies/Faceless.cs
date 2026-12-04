using UnityEngine;

// Безликий: высокий, потерявший прошлое. Живёт только пока на него не смотрят: под взглядом замирает
// в той позе, в какой его увидели, а за спиной подкрадывается и бьёт.
public class Faceless : Enemy
{
    public bool shy; // в тестах редактора выключено: там его включают только проверки взгляда
    bool told;

    protected override void Configure()
    {
        Title = "Безликий";
        shy = Application.isPlaying;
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

    public bool Watched(PlayerController player)
    {
        var view = player.View ? player.View.Lens : null;
        if (!view) return false;
        var at = view.WorldToViewportPoint(Centre);
        return at.z > 0 && at.x > 0.02f && at.x < 0.98f && at.y > 0 && at.y < 1 && Sees(player);
    }

    protected override bool Held(PlayerController player)
    {
        if (!shy || !player.InPlay || !Watched(player)) return false;
        if (!told) GameEvents.RaiseHint("Безликий замирает под вашим взглядом. Отвернётесь — подкрадётся.");
        told = true;
        return true;
    }

    // Осколки времени кружат у головы, лохмотья колышутся; всё замирает вместе с ним.
    protected override void Advance(float own)
    {
        shards.Rotate(0, own * 40f, 0, Space.Self);
        rags.clip.SampleAnimation(rags.gameObject, (swayed += own) % rags.clip.length);
    }
}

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

    Transform model, shards;
    Quaternion shardsRest;
    float spin;

    protected override void Build()
    {
        model = Model(GameplayConfig.Current.facelessModel);
        shards = Fx.Find(model, "Shards");
        shardsRest = shards.localRotation;
        // Клипы ведём сами: сами по себе они не замерли бы вместе с врагом.
        var own = model.GetComponent<Animation>();
        if (own)
        {
            own.playAutomatically = false;
            own.enabled = false;
        }
        var socket = Fx.Find(model, "Light_Ember");
        if (!socket) return;
        var ember = new GameObject("Ember light").AddComponent<Light>();
        ember.transform.SetParent(socket, false);
        ember.color = Fx.Hex("FF8A3C");
        ember.range = 1.6f;
        ember.intensity = 1.4f;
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

    // Покой, кукольная ходьба и удар наотмашь из клипов художника; листы кружат поверх них.
    // Всё идёт по его времени: остановка и взгляд держат позу.
    protected override void Pose(float own, float moved)
    {
        var c = GameplayConfig.Current;
        Act(model, c.facelessIdle, c.facelessWalk, c.facelessAttack, Windup, 3.5f * c.facelessWalk.length, own, moved);
        shards.localRotation = shardsRest * Quaternion.Euler(0, spin += own * 40f, 0);
    }

    protected override void Show() { } // наклон в замахе уже есть в клипе

    // Листы и лоскуты взрываются, а само тело складывается вдвое.
    protected override void Fall(Remains remains)
    {
        var body = remains.Body;
        Scatter(remains, 2.6f, "Page_", "Tatter_");
        remains.Pose = age =>
        {
            var k = Mathf.SmoothStep(0, 1, age / 0.8f);
            body.localScale = new Vector3(1f, 1f - 0.65f * k, 1f);
            body.localRotation = Quaternion.Euler(38f * k, 0, 0);
        };
    }
}

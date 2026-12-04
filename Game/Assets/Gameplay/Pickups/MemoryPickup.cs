using UnityEngine;

// Осколок воспоминания: сам летит к игроку, поэтому награда не теряется при выходе из комнаты.
public class MemoryPickup : MonoBehaviour
{
    public string kind = "fragment", rewardId = "";
    public int amount = 1;
    public bool Taken { get; private set; }
    Transform shard;
    float age;

    public static MemoryPickup Spawn(string kind, int amount, string rewardId, Vector3 position)
    {
        var go = new GameObject("Memory " + rewardId);
        go.transform.position = position;
        var pickup = go.AddComponent<MemoryPickup>();
        pickup.kind = kind;
        pickup.amount = amount;
        pickup.rewardId = rewardId;
        var color = Colour(kind);
        pickup.shard = Fx.Pivot(go.transform, "Shard", Vector3.zero);
        var glass = Fx.Part(pickup.shard, PrimitiveType.Cube, Vector3.zero, new Vector3(0.22f, 0.34f, 0.08f), Fx.Mat(color, true));
        glass.transform.localRotation = Quaternion.Euler(20, 0, 35);
        Fx.Part(pickup.shard, PrimitiveType.Cube, new Vector3(0.18f, 0.1f, 0), Vector3.one * 0.1f, Fx.Mat(color, true));
        var trail = pickup.shard.gameObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = Fx.Mat(color, true);
        trail.time = 0.22f;
        trail.widthCurve = AnimationCurve.Linear(0, 0.11f, 1, 0);
        var light = go.AddComponent<Light>();
        light.color = color;
        light.range = 3.5f;
        light.intensity = 1.8f;
        return pickup;
    }

    static Color Colour(string kind)
    {
        switch (kind)
        {
            case "shooter": return Fx.Rift;
            case "clockmaker": return Fx.Present;
            case "doctor": return Fx.Hex("7FD8B0");
            case "witness": return Fx.Hex("D7C5A1");
            case "future": return Fx.Future;
            default: return Fx.Past;
        }
    }

    void Update() => Tick(Time.deltaTime, PlayerController.Current);

    public void Tick(float dt, PlayerController player)
    {
        if (Taken) return;
        age += dt;
        shard.Rotate(0, 120f * dt, 0);
        shard.localPosition = new Vector3(Mathf.Sin(age * 9f), Mathf.Sin(age * 6f) * 0.7f, Mathf.Cos(age * 9f)) * 0.17f; // кружит и в полёте
        if (age < 0.7f || !player || player.IsDead) return;
        var chest = player.transform.position + Vector3.up;
        transform.position = Vector3.MoveTowards(transform.position, chest, (3f + age * 8f) * dt);
        if (Vector3.Distance(transform.position, chest) > 0.6f) return;
        Taken = true;
        Sounds.Play(Sfx.Pickup);
        Fx.Sparks(chest, Colour(kind), 8, 2f);
        GameEvents.RaiseMemoryCollected(kind, amount, rewardId);
        Fx.Remove(gameObject);
    }
}

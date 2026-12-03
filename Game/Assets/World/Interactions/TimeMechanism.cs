using UnityEngine;

// Движущийся механизм: пройти зону можно только пока время остановлено.
public class TimeMechanism : MonoBehaviour
{
    public Transform[] pistons = new Transform[0];
    public Transform entry;
    public float zoneStart, zoneEnd, reach = 5f;
    float phase;
    TimeAffected clock;

    void Awake() => clock = gameObject.AddComponent<TimeAffected>();

    void Update()
    {
        var main = Main.I;
        if (main == null || !main.Playing || main.Busy) return;
        var passed = main.State.Has("mechanism_passed");
        phase += clock.Step(Time.deltaTime) * 4f; // замирает и замедляется вместе с миром
        for (var i = 0; i < pistons.Length; i++)
        {
            var p = pistons[i].localPosition;
            p.x = passed ? (i % 2 == 0 ? reach : -reach) : Mathf.Sin(phase + i * 1.7f) * reach;
            pistons[i].localPosition = p;
        }
        if (passed) return;
        var z = main.PlayerObject.transform.position.z;
        if (z > zoneEnd) main.State.SetFlag("mechanism_passed");
        else if (z > zoneStart && !clock.Frozen)
        {
            main.Player.SpawnAt(entry.position, entry.rotation, false);
            main.UI.Notify("Механизм отбросил вас. Остановите время (Q).");
        }
    }
}

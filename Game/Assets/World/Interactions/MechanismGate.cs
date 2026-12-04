using UnityEngine;

// Проход через зону мимо механизма. Неудачная попытка обратима: героя отбрасывает назад.
public class MechanismGate : MonoBehaviour
{
    public LoopMechanism mechanism;
    public Transform entry;
    public float zoneStart, zoneEnd;
    public int openPose = 1;
    public bool needLock = true;      // решётка: только закреплённая; шестерня: остановленная у просвета
    public string passFlag = "", failText = "";

    void Update()
    {
        var main = Main.I;
        if (main == null || !main.Playing || main.Busy || main.State.Dead || mechanism == null) return;
        if (passFlag != "" && main.State.Has(passFlag)) return;
        var z = main.PlayerObject.transform.position.z;
        if (z > zoneEnd)
        {
            if (passFlag != "") main.State.SetFlag(passFlag);
            return;
        }
        if (z > zoneStart && !Open())
        {
            main.Player.SpawnAt(entry.position, entry.rotation, false);
            main.UI.Notify(failText);
            Sounds.Play(Sfx.Metal);
        }
    }

    public bool Open() => needLock ? mechanism.Locked == openPose : mechanism.Near(openPose) && (mechanism.Frozen || mechanism.Locked == openPose);
}

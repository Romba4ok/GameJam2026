using UnityEngine;

// Окружение с двумя состояниями: разрушенный мост и целый, запертая дверь и открытая.
// Состояния задаются в Inspector; коллизии включаются вместе с объектами.
public class TemporalObject : MonoBehaviour, ITemporalObject
{
    public string objectId = "asylum_bridge";
    public GameObject restored, broken;
    public bool startRestored; // цел, пока сюжет его не разрушит (площадка в соборе)
    bool done;

    public string ObjectId => objectId;
    public string State => done ? "restored" : "broken";
    public bool CanRestore() => !done;

    // Энергию списывает вызывающая система после успешной проверки.
    public bool RestorePast()
    {
        if (done) return false;
        Apply(true);
        if (restored) Fx.Sparks(restored.transform.position + Vector3.up * 0.5f, Fx.Past, 40, 3f);
        Fx.Ring(transform.position + Vector3.up * 0.1f, 6f, Fx.Past, 0.9f);
        Sounds.Play(Sfx.Rewind);
        GameEvents.RaiseTemporalObjectChanged(objectId, State);
        return true;
    }

    // Восстановление состояния из сохранения: без эффектов и событий.
    public void Apply(bool value)
    {
        done = value;
        if (restored) restored.SetActive(value);
        if (broken) broken.SetActive(!value);
        Physics.SyncTransforms();
    }
}

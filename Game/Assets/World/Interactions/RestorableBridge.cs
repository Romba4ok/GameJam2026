using UnityEngine;

// Следует контракту ITemporalObject; заменить общим TemporalObject разработчика №1, когда появится.
public class RestorableBridge : MonoBehaviour, ITemporalObject
{
    public string objectId = "asylum_bridge";
    public GameObject restored, broken;
    bool done;

    public string ObjectId => objectId;
    public string State => done ? "restored" : "broken";
    public bool CanRestore() => !done;

    public bool RestorePast()
    {
        Apply(true);
        return true;
    }

    public void Apply(bool value)
    {
        done = value;
        restored.SetActive(value); // коллизии моста появляются вместе с объектом
        broken.SetActive(!value);
    }
}

using UnityEngine;

// Порог прохода: что видно на полу, то и разрешено. Состояние берётся у самой зоны после того,
// как механизм сдвинулся в этом кадре.
public class GateSignal : MonoBehaviour
{
    public MechanismGate gate;
    public GameObject open, shut;

    public bool Allowed => gate && gate.mechanism &&
        (gate.passFlag != "" && Main.I && Main.I.State.Has(gate.passFlag) || gate.Open());

    void LateUpdate() => Show();

    public void Show()
    {
        var allowed = Allowed;
        if (open.activeSelf != allowed) open.SetActive(allowed);
        if (shut.activeSelf == allowed) shut.SetActive(!allowed);
    }
}

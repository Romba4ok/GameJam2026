using UnityEngine;

// Подсказка у аварийной цепи говорит, что делать прямо сейчас.
public class ChainHint : MonoBehaviour
{
    public LoopMechanism gate;
    public string needFlag = "";

    Interactable chain;

    void Awake() => chain = GetComponent<Interactable>();

    void Update()
    {
        var main = Main.I;
        if (main == null || !main.Playing || main.Busy) return;
        chain.prompt = gate.Locked >= 0 ? "Решётка поднята"
            : gate.Driving ? "Решётка поднимается…"
            : !main.State.Has(needFlag) ? "Осмотреть цепь (сначала вывод об алиби)"
            : "Поднять решётку";
    }
}

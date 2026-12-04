using System.Collections.Generic;
using UnityEngine;

// Аналог группы interactable: все активные объекты лежат в All.
public class Interactable : MonoBehaviour
{
    public enum Kind { Inspect, Door, Echo, Anchor, Restore, Board, Upgrades, ClockLock, Memory, Witness, Final, Talk, Puzzle, Mechanism, Desk }

    public static readonly List<Interactable> All = new List<Interactable>();

    public Kind kind;
    public string title = "", prompt = "", item = "", flag = "", echoId = "", target = "", lockedText = "";
    public string failText = ""; // попытка не удалась, хотя требования выполнены; пусто — lockedText
    public string arrive = "";   // дверь: у двери в какую локацию выходить; пусто — у той, что ведёт обратно
    [TextArea(2, 8)] public string text = "";
    public string[] requires = new string[0];

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public Collider Body => GetComponentInChildren<Collider>();
    public Vector3 Point => Body ? Body.bounds.center : transform.position + Vector3.up;

    public string GetInteractionText() => (kind == Kind.Echo ? "[T] " : "[E] ") + prompt;
    public void Interact(GameObject player) => Director.Run(this);
}

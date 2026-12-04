using UnityEngine;

// Звенья цепи бегут вниз, пока механизм, который она тянет, идёт.
public class ChainPull : MonoBehaviour
{
    public const float Link = 0.28f; // через столько звенья повторяются
    public string mechanism = "";
    LoopMechanism pulled;
    float run;

    void Update()
    {
        if (!pulled) pulled = LoopMechanism.Find(mechanism);
        if (!pulled || !pulled.Driving) return;
        run += Time.deltaTime * pulled.Clock.Scale * 0.9f;
        transform.localPosition = Vector3.down * Mathf.Repeat(run, Link);
    }
}

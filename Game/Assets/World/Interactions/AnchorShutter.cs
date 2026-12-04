using UnityEngine;

// Заслонка третьего якоря и Элеонора у рычага. Когда подходит очередь якоря III, она подбегает к рычагу;
// пока якорь открыт, заслонка поднята. Само окно задаёт Doppelganger, здесь только видимая сторона.
public class AnchorShutter : MonoBehaviour
{
    public Transform slab, lever, holder;
    public Vector3 post;      // место Элеоноры у рычага
    public float height = 2.7f;
    Vector3 home;
    float share;
    bool ready;

    void Update()
    {
        var boss = Doppelganger.Active;
        var third = boss && boss.Anchors.Count == 3 ? boss.Anchors[2] : null;
        var turn = third && third.Active && !third.IsDead;
        Step(turn, turn && third.ShieldOpen, Time.deltaTime * Mathf.Max(0, WorldClock.Rate));
    }

    public void Step(bool turn, bool open, float dt)
    {
        if (!ready) { ready = true; home = slab.localPosition; }
        if (open && share < 0.35f) // щель видна в первый же кадр окна, даже под остановкой времени
        {
            share = 0.35f;
            Sounds.Play(Sfx.Metal);
        }
        share = Mathf.MoveTowards(share, open ? 1f : 0f, dt * 2.5f);
        slab.localPosition = home + Vector3.up * Mathf.SmoothStep(0, height, share);
        if (lever) lever.localRotation = Quaternion.Euler(Mathf.Lerp(-35f, 35f, share), 0, 0);
        if (!holder || !turn) return;
        var way = post - holder.position;
        way.y = 0;
        var arrived = way.magnitude < 0.02f;
        if (arrived && lever) way = lever.position - holder.position;
        else holder.position += Vector3.ClampMagnitude(way, 3f * dt);
        way.y = 0;
        if (way.sqrMagnitude > 0.001f) holder.rotation = Quaternion.RotateTowards(holder.rotation, Quaternion.LookRotation(way), 360f * dt);
    }
}

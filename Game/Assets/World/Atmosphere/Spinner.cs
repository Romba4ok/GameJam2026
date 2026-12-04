using UnityEngine;

public class Spinner : MonoBehaviour
{
    public Vector3 speed = new Vector3(0, 0, 30);

    float boost;

    // Раскручивает всё вращающееся внутри: якорь принял героя, эхо отозвалось.
    public static void Wake(Transform root)
    {
        foreach (var one in root.GetComponentsInChildren<Spinner>()) one.boost = 7f;
    }

    void Update()
    {
        var dt = Time.deltaTime * WorldClock.Rate;
        transform.Rotate(speed * (dt * (1f + boost)), Space.Self);
        boost = Mathf.MoveTowards(boost, 0, Mathf.Abs(dt) * 3.5f);
    }
}

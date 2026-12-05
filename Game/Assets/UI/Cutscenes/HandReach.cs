using UnityEngine;

// Кисть в кат-сцене тянется точно в точку поверх обычной позы фигуры: двухкостная дотяжка после аниматоров.
[DefaultExecutionOrder(1000)]
public class HandReach : MonoBehaviour
{
    public Transform upper, lower, hand, chest;
    public Vector3 target, elbow; // куда кисть и в какую сторону от плеча уводить локоть (мировые)
    public float share, lean;     // доля дотяжки и наклон груди вперёд в градусах
    public Vector3 axis;          // вокруг чего наклоняться

    int leaned = -1;

    public static HandReach On(Transform figure, string side)
    {
        var reach = figure.gameObject.AddComponent<HandReach>();
        reach.upper = Fx.Find(figure, side + "UpperArm");
        reach.lower = Fx.Find(figure, side + "LowerArm");
        reach.hand = Fx.Find(figure, side + "Hand");
        reach.chest = Fx.Find(figure, "Chest");
        return reach;
    }

    public bool Ready => upper && lower && hand;

    // Середина ладони: кость кисти стоит в запястье.
    public Vector3 Palm => hand.position + (hand.position - lower.position).normalized * 0.06f;

    void LateUpdate() => Apply();

    public void Apply()
    {
        if (!Ready) return;
        // Грудь аниматор ставит заново каждый кадр; повторный вызов в том же кадре наклон не удваивает.
        if (chest && lean != 0 && leaned != Time.frameCount)
        {
            leaned = Time.frameCount;
            chest.rotation = Quaternion.AngleAxis(lean, axis) * chest.rotation;
        }
        if (share <= 0) return;
        var shoulder = upper.position;
        var a = Vector3.Distance(shoulder, lower.position);
        var b = Vector3.Distance(lower.position, hand.position);
        var to = Vector3.Lerp(hand.position, target, share) - shoulder;
        var d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.001f, a + b - 0.001f);
        var way = to.normalized;
        var cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
        var side = Vector3.ProjectOnPlane(elbow, way).normalized;
        var bend = shoulder + way * (cos * a) + side * (Mathf.Sqrt(1f - cos * cos) * a);
        upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, bend - upper.position) * upper.rotation;
        lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, shoulder + way * d - lower.position) * lower.rotation;
    }
}

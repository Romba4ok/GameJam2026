using System.Collections.Generic;
using UnityEngine;

// Низкое препятствие без коллайдера (ступица колеса): проходя под ним, камера плавно приседает, а не лезет внутрь.
public class CameraDuck : MonoBehaviour
{
    public float height = 2.1f;                          // выше этой высоты камера у препятствия не поднимается
    public Vector2 half = new Vector2(3f, 1f), ease = new Vector2(1f, 1.6f); // полуразмеры по X и Z и длина плавного входа

    static readonly List<CameraDuck> all = new List<CameraDuck>();

    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    public Vector3 Limit(Vector3 camera)
    {
        var off = camera - transform.position;
        var weight = Mathf.Clamp01(1f - (Mathf.Abs(off.x) - half.x) / ease.x) * Mathf.Clamp01(1f - (Mathf.Abs(off.z) - half.y) / ease.y);
        if (camera.y > height) camera.y = Mathf.Lerp(camera.y, height, Mathf.SmoothStep(0, 1, weight));
        return camera;
    }

    public static Vector3 Under(Vector3 camera)
    {
        foreach (var duck in all) camera = duck.Limit(camera);
        return camera;
    }
}

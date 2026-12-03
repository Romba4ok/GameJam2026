using UnityEngine;

// Тихий отблеск над важным предметом, чтобы взгляд сам его находил.
public class Glint : MonoBehaviour
{
    Light lamp;
    Transform spark;
    Vector3 size;

    void Start()
    {
        lamp = GetComponent<Light>();
        spark = transform.childCount > 0 ? transform.GetChild(0) : null;
        if (spark) size = spark.localScale;
    }

    void Update()
    {
        var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.8f + transform.position.x);
        if (lamp) lamp.intensity = 0.45f + pulse * 0.45f;
        if (!spark) return;
        spark.localScale = size * (0.5f + pulse * pulse);
        if (Camera.main) spark.rotation = Camera.main.transform.rotation;
    }
}

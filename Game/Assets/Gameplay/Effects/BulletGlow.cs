using System.Collections.Generic;
using UnityEngine;

// Видимая пуля: яркий огонёк пролетает по траектории выстрела и освещает то, мимо чего летит.
public class BulletGlow : MonoBehaviour
{
    public const float Speed = 55f;
    Vector3[] path;
    int next = 1;

    public static void Light(GameObject go, Color color)
    {
        var light = go.AddComponent<UnityEngine.Light>();
        light.color = color;
        light.range = 3.2f;
        light.intensity = 2.4f;
        go.AddComponent<Halo>();
    }

    public static void Spawn(IList<Vector3> path, Color color)
    {
        var go = new GameObject("Bullet");
        go.transform.position = path[0];
        Fx.Part(go.transform, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.11f, Fx.Mat(color, true));
        Light(go, color);
        var bullet = go.AddComponent<BulletGlow>();
        bullet.path = new Vector3[path.Count];
        path.CopyTo(bullet.path, 0);
    }

    void Update()
    {
        if (next >= path.Length)
        {
            Destroy(gameObject);
            return;
        }
        transform.position = Vector3.MoveTowards(transform.position, path[next], Speed * Time.deltaTime);
        if (transform.position == path[next]) next++;
    }
}

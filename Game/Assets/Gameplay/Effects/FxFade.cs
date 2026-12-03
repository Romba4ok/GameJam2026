using UnityEngine;

// Живёт заданное время; может лететь, падать и расширяться.
public class FxFade : MonoBehaviour
{
    public float life = 0.3f, gravity, grow;
    public Vector3 velocity;
    float age;

    void Update()
    {
        var dt = Time.deltaTime;
        age += dt;
        velocity.y -= gravity * dt;
        transform.position += velocity * dt;
        if (grow > 0) transform.localScale = Vector3.one * Mathf.Clamp01(age * grow + 0.05f);
        if (age >= life) Destroy(gameObject);
    }
}

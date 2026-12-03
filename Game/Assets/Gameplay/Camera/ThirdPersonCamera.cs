using UnityEngine;

// Камера за спиной: плавная, не проходит сквозь стены, при прицеливании уходит к плечу.
public class ThirdPersonCamera : MonoBehaviour
{
    public float Yaw, Pitch = 12f;
    public bool Aiming;
    public Camera Lens { get; private set; }
    Transform target;
    float aim, shake;

    public void Init(Transform follow)
    {
        target = follow;
        Lens = gameObject.AddComponent<Camera>();
        Lens.tag = "MainCamera";
        Lens.clearFlags = CameraClearFlags.SolidColor;
        Lens.fieldOfView = 65;
        Lens.nearClipPlane = 0.1f;
        gameObject.AddComponent<AudioListener>();
        Apply(1f);
    }

    public void Look(float dx, float dy)
    {
        var speed = Aiming ? 0.6f : 1f;
        Yaw += dx * 2.5f * speed;
        Pitch = Mathf.Clamp(Pitch - dy * 2f * speed, -35f, 60f);
    }

    public void Kick(float degrees)
    {
        Pitch = Mathf.Max(-35f, Pitch - degrees);
        shake = 0.12f;
    }

    void LateUpdate()
    {
        if (target) Apply(Time.unscaledDeltaTime);
    }

    public void Apply(float dt)
    {
        aim = Mathf.MoveTowards(aim, Aiming ? 1f : 0f, dt * 6f);
        shake = Mathf.Max(0, shake - dt);
        var rotation = Quaternion.Euler(Pitch, Yaw, 0);
        var head = target.position + Vector3.up * 1.6f;
        var back = rotation * Vector3.Lerp(new Vector3(0.7f, 0.55f, -3.8f), new Vector3(0.75f, 0.15f, -1.6f), aim);
        var distance = back.magnitude;
        var direction = back / distance;
        foreach (var hit in Physics.SphereCastAll(head, 0.2f, direction, distance, ~0, QueryTriggerInteraction.Ignore))
            if (!hit.transform.IsChildOf(target) && hit.collider.GetComponentInParent<IDamageable>() == null && hit.distance > 0)
                distance = Mathf.Min(distance, hit.distance);
        var jitter = shake > 0 && Time.timeScale > 0 ? Random.insideUnitSphere * shake * 0.25f : Vector3.zero;
        transform.position = head + direction * distance + jitter;
        transform.rotation = rotation;
        Lens.fieldOfView = Mathf.Lerp(65, 48, aim);
        Lens.backgroundColor = RenderSettings.fogColor;
    }

    // Точка под прицелом: всё между камерой и персонажем пропускается.
    public Vector3 AimPoint(float range)
    {
        var forward = transform.forward;
        var skip = Mathf.Max(0, Vector3.Dot(target.position + Vector3.up * 1.4f - transform.position, forward));
        var origin = transform.position + forward * skip;
        return Ballistics.First(origin, forward, range, target, out var hit) ? hit.point : origin + forward * range;
    }
}

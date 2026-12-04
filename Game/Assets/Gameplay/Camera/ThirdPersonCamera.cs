using UnityEngine;
using UnityEngine.Rendering.Universal;

// Камера за спиной: плавно следует, не проходит сквозь стены, в тесноте подходит ближе, при прицеле уходит к плечу.
public class ThirdPersonCamera : MonoBehaviour
{
    public float Yaw, Pitch = 12f;
    public bool Aiming;
    public Camera Lens { get; private set; }
    Transform target;
    float aim, shake, run, tight, reach = -1f, stride, bobSize, glance;
    Vector3 pivot, lastHead;
    Quaternion smooth;

    public void Init(Transform follow)
    {
        target = follow;
        Lens = gameObject.AddComponent<Camera>();
        Lens.tag = "MainCamera";
        Lens.clearFlags = CameraClearFlags.SolidColor;
        Lens.fieldOfView = 65;
        Lens.nearClipPlane = 0.1f;
        var data = Lens.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        gameObject.AddComponent<AudioListener>();
        Apply(1f);
    }

    public void Look(float dx, float dy)
    {
        var speed = Aiming ? 0.6f : 1f;
        Yaw += dx * 2.5f * speed;
        Pitch = Mathf.Clamp(Pitch - dy * 2f * speed, -35f, 60f);
    }

    public void Shake(float seconds) => shake = Mathf.Max(shake, seconds);

    public void Kick(float degrees)
    {
        Pitch = Mathf.Max(-35f, Pitch - degrees);
        shake = 0.12f;
    }

    void LateUpdate()
    {
        if (target) Apply(Time.unscaledDeltaTime);
    }

    static float Ease(float rate, float dt) => 1f - Mathf.Exp(-rate * dt);

    public void Apply(float dt)
    {
        aim = Mathf.MoveTowards(aim, Aiming ? 1f : 0f, dt * 6f);
        shake = Mathf.Max(0, shake - dt);
        var head = target.position + Vector3.up * 1.6f;
        var jumped = reach < 0 || (head - lastHead).sqrMagnitude > 2.5f; // телепорт или перемотка: без догоняния
        var moved = jumped ? Vector3.zero : head - lastHead;
        moved.y = 0;
        var speed = dt > 0 && Time.timeScale > 0 ? moved.magnitude / dt : 0f;
        lastHead = head;
        var wanted = Quaternion.Euler(Pitch, Yaw + Glance(dt), 0);
        smooth = jumped ? wanted : Quaternion.Slerp(smooth, wanted, Ease(32f, dt));
        pivot = jumped ? head : Vector3.Lerp(pivot, head, Ease(14f, dt));

        run = Mathf.MoveTowards(run, speed > GameplayConfig.Current.walkSpeed + 0.8f ? 1f : 0f, dt * 3f);
        var side = smooth * Vector3.right;
        var narrow = Blocked(pivot, side, 2.4f) < 2.4f && Blocked(pivot, -side, 2.4f) < 2.4f;
        tight = jumped ? (narrow ? 1f : 0f) : Mathf.MoveTowards(tight, narrow ? 1f : 0f, dt * 1.6f);

        var open = Vector3.Lerp(new Vector3(0.65f, 0.45f, -3.7f), new Vector3(0.5f, 0.35f, -2.6f), tight);
        var back = smooth * Vector3.Lerp(open, new Vector3(0.75f, 0.15f, -1.6f), aim);
        var length = back.magnitude;
        var direction = back / length;
        var free = Blocked(pivot, direction, length);
        // К стене камера приближается мгновенно, отходит обратно плавно.
        reach = jumped || free < reach ? free : Mathf.Lerp(reach, free, Ease(4f, dt));

        stride += speed * dt * 1.9f;
        bobSize = Mathf.MoveTowards(bobSize, Aiming ? 0f : Mathf.Min(1f, speed / 4.8f) * (0.022f + run * 0.016f), dt * 0.15f);
        var bob = Vector3.up * (Mathf.Sin(stride * 2f) * bobSize);
        var jitter = shake > 0 && Time.timeScale > 0 ? Random.insideUnitSphere * shake * 0.25f : Vector3.zero;
        transform.position = CameraDuck.Under(pivot + direction * reach + bob + jitter);
        transform.rotation = smooth;
        Lens.fieldOfView = Mathf.Lerp(65 + run * 7f, 48, aim);
        Lens.backgroundColor = RenderSettings.fogColor;
    }

    // Лёгкий поворот внимания к предмету, с которым можно взаимодействовать. При прицеле отключён.
    float Glance(float dt)
    {
        var turn = 0f;
        if (!Aiming && Main.I && Main.I.Focus)
        {
            var to = Main.I.Focus.Point - target.position;
            turn = Mathf.Clamp(Mathf.DeltaAngle(Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg) * 0.18f, -6f, 6f);
        }
        return glance = Mathf.Lerp(glance, turn, Ease(3f, dt));
    }

    // Свободное расстояние от точки в сторону, не считая самого персонажа и тех, кого можно ранить.
    float Blocked(Vector3 from, Vector3 direction, float length)
    {
        foreach (var hit in Physics.SphereCastAll(from, 0.2f, direction, length, ~0, QueryTriggerInteraction.Ignore))
            if (!hit.transform.IsChildOf(target) && hit.collider.GetComponentInParent<IDamageable>() == null && hit.distance > 0)
                length = Mathf.Min(length, hit.distance);
        return length;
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

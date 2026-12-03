using UnityEngine;

// Стилизованный Артур из простых фигур с процедурной анимацией.
public class PlayerModel : MonoBehaviour
{
    Transform legLeft, legRight, armLeft, armRight, body;
    Light watch;
    float walk, raise, glow;
    public Transform Muzzle { get; private set; }

    public void Build()
    {
        var coat = Fx.Mat(Fx.Hex("24201E"));
        var dark = Fx.Mat(Fx.Hex("121011"));
        var leather = Fx.Mat(Fx.Hex("4A3024"));
        var skin = Fx.Mat(Fx.Hex("CCA68C"));
        var steel = Fx.Mat(Fx.Hex("5A5E66"));
        var gold = Fx.Mat(Fx.Present, true);

        body = Fx.Pivot(transform, "Body", Vector3.zero);
        legLeft = Fx.Pivot(body, "Leg L", new Vector3(-0.15f, 0.8f, 0));
        legRight = Fx.Pivot(body, "Leg R", new Vector3(0.15f, 0.8f, 0));
        foreach (var leg in new[] { legLeft, legRight })
        {
            Fx.Part(leg, PrimitiveType.Cylinder, new Vector3(0, -0.4f, 0), new Vector3(0.18f, 0.4f, 0.18f), dark);
            Fx.Part(leg, PrimitiveType.Cube, new Vector3(0, -0.76f, 0.07f), new Vector3(0.2f, 0.1f, 0.34f), leather);
        }
        Fx.Part(body, PrimitiveType.Capsule, new Vector3(0, 1.12f, 0), new Vector3(0.54f, 0.42f, 0.38f), coat);
        // Полы пальто
        Fx.Part(body, PrimitiveType.Cube, new Vector3(0, 0.68f, -0.17f), new Vector3(0.56f, 0.55f, 0.06f), coat);
        Fx.Part(body, PrimitiveType.Cube, new Vector3(-0.28f, 0.68f, 0), new Vector3(0.06f, 0.55f, 0.34f), coat);
        Fx.Part(body, PrimitiveType.Cube, new Vector3(0.28f, 0.68f, 0), new Vector3(0.06f, 0.55f, 0.34f), coat);
        Fx.Part(body, PrimitiveType.Sphere, new Vector3(0, 1.66f, 0), Vector3.one * 0.3f, skin);
        Fx.Part(body, PrimitiveType.Cylinder, new Vector3(0, 1.8f, 0), new Vector3(0.56f, 0.015f, 0.56f), dark);
        Fx.Part(body, PrimitiveType.Cylinder, new Vector3(0, 1.91f, 0), new Vector3(0.31f, 0.1f, 0.31f), dark);

        armLeft = Fx.Pivot(body, "Arm L", new Vector3(-0.36f, 1.36f, 0));
        armRight = Fx.Pivot(body, "Arm R", new Vector3(0.36f, 1.36f, 0));
        foreach (var arm in new[] { armLeft, armRight })
        {
            Fx.Part(arm, PrimitiveType.Capsule, new Vector3(0, -0.27f, 0), new Vector3(0.15f, 0.3f, 0.15f), coat);
            Fx.Part(arm, PrimitiveType.Sphere, new Vector3(0, -0.58f, 0), Vector3.one * 0.13f, leather);
        }
        var gun = Fx.Pivot(armRight, "Revolver", new Vector3(0, -0.66f, 0.02f));
        Fx.Part(gun, PrimitiveType.Cube, new Vector3(0, -0.14f, 0), new Vector3(0.06f, 0.32f, 0.08f), steel);
        Fx.Part(gun, PrimitiveType.Cylinder, new Vector3(0, -0.02f, 0), new Vector3(0.11f, 0.05f, 0.11f), steel);
        Muzzle = Fx.Pivot(gun, "Muzzle", new Vector3(0, -0.32f, 0));
        var face = Fx.Part(body, PrimitiveType.Sphere, new Vector3(-0.2f, 0.98f, 0.2f), new Vector3(0.14f, 0.14f, 0.05f), gold, "Watch");
        watch = face.AddComponent<Light>();
        watch.color = Fx.Past;
        watch.range = 2.5f;
        watch.intensity = 0.6f;
    }

    public void WatchFlare(Color color)
    {
        watch.color = color;
        glow = 1f;
    }

    public void Recoil() => raise = 1.25f;

    public void Animate(float speed, bool aiming, bool dodging, bool dead, float dt)
    {
        walk += dt * speed * 2.1f;
        var swing = Mathf.Sin(walk) * Mathf.Min(1f, speed / 4.8f) * 35f;
        legLeft.localRotation = Quaternion.Euler(swing, 0, 0);
        legRight.localRotation = Quaternion.Euler(-swing, 0, 0);
        raise = Mathf.MoveTowards(raise, aiming ? 1f : 0f, dt * 3f);
        armRight.localRotation = Quaternion.Euler(Mathf.Lerp(swing * 0.6f, -90f, Mathf.Clamp01(raise)) - Mathf.Max(0, raise - 1f) * 80f, 0, 0);
        armLeft.localRotation = Quaternion.Euler(-swing * 0.6f, 0, 0);
        body.localRotation = Quaternion.Euler(dead ? -82f : dodging ? 28f : 0f, 0, 0);
        body.localPosition = new Vector3(0, dead ? 0.15f : dodging ? -0.18f : Mathf.Abs(Mathf.Cos(walk)) * 0.04f * Mathf.Min(1f, speed), 0);
        glow = Mathf.MoveTowards(glow, 0, dt * 1.2f);
        watch.intensity = 0.6f + glow * 5f;
        watch.range = 2.5f + glow * 4f;
    }
}

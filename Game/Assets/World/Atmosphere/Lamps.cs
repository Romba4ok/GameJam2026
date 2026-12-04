using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

// Тени и сияние ламп. Тень от точечного света дорога (шесть проходов), поэтому она только у ближних к взгляду
// ламп и плавно переходит от одной к другой. Луна и прочий направленный свет сюда не входят.
public class Lamps : MonoBehaviour
{
    public const int Shadowed = 2;
    const float Strength = 0.92f;

    Light[] lamps = new Light[0], chosen = new Light[0];
    float next;
    Material halo;
    Mesh quad;
    MaterialPropertyBlock block;

    void Awake()
    {
        halo = new Material(Resources.Load<Shader>("Shaders/Halo"));
        block = new MaterialPropertyBlock();
        quad = new Mesh
        {
            name = "Halo",
            vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) },
            triangles = new[] { 0, 2, 1, 0, 3, 2 },
        };
    }

    void LateUpdate()
    {
        var view = PlayerController.Current && PlayerController.Current.View ? PlayerController.Current.View.Lens : null;
        if (!view || view.cullingMask == 0 || Atmosphere.LowQuality) return;
        if (Time.unscaledTime >= next)
        {
            next = Time.unscaledTime + 0.4f;
            Choose(view.transform);
        }
        var casting = lamps.Count(l => l && l.shadows != LightShadows.None);
        foreach (var lamp in lamps)
        {
            if (!lamp) continue;
            var now = lamp.shadows == LightShadows.None ? 0 : lamp.shadowStrength;
            var wanted = System.Array.IndexOf(chosen, lamp) >= 0;
            // Новая тень ждёт, пока погаснет старая: иначе в атлас теней не помещаются все сразу.
            if (now <= 0 && (!wanted || casting >= Shadowed))
            {
                lamp.shadows = LightShadows.None;
                continue;
            }
            if (now <= 0) casting++;
            var strength = Mathf.MoveTowards(now, wanted ? Strength : 0, Time.unscaledDeltaTime * 4f);
            lamp.shadows = strength > 0 ? LightShadows.Soft : LightShadows.None;
            lamp.shadowStrength = strength;
        }
        foreach (var source in Halo.All)
        {
            var lamp = source.Lamp;
            if (!lamp.enabled || lamp.intensity <= 0.05f) continue;
            var at = lamp.transform.position;
            var radius = Mathf.Clamp(lamp.range * 0.11f, 0.35f, 1.1f);
            block.SetColor("_Color", lamp.color * (Mathf.Min(lamp.intensity, 3f) * 0.28f));
            var draw = new RenderParams(halo) { matProps = block, camera = view, worldBounds = new Bounds(at, Vector3.one * radius * 2), shadowCastingMode = ShadowCastingMode.Off };
            Graphics.RenderMesh(draw, quad, 0, Matrix4x4.TRS(at, Quaternion.identity, Vector3.one * radius));
        }
    }

    // Тень получают самые заметные лампы около того, куда смотрит камера.
    void Choose(Transform eye)
    {
        lamps = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type != LightType.Directional).ToArray();
        var focus = eye.position + eye.forward * 4f;
        chosen = lamps.Where(l => l.enabled && l.intensity > 0.4f && l.range >= 3.5f && !l.GetComponent<FxFade>()) // вспышка выстрела тени не занимает
            .OrderBy(l => Vector3.Distance(l.transform.position, focus) - l.intensity - (System.Array.IndexOf(chosen, l) >= 0 ? 1f : 0f))
            .Take(Shadowed).ToArray();
        foreach (var lamp in chosen) lamp.shadowNearPlane = 0.35f; // корпус самого фонаря свой свет не загораживает
    }
}

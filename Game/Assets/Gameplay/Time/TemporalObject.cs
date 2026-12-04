using System.Collections;
using System.Linq;
using UnityEngine;

// Окружение с двумя состояниями: разрушенный мост и целый, запертая дверь и открытая.
// Состояния задаются в Inspector; коллизии включаются вместе с объектами.
public class TemporalObject : MonoBehaviour, ITemporalObject
{
    public string objectId = "asylum_bridge";
    public GameObject restored, broken;
    public bool startRestored; // цел, пока сюжет его не разрушит (площадка в соборе)
    bool done;

    public string ObjectId => objectId;
    public string State => done ? "restored" : "broken";
    public bool CanRestore() => !done;

    // Энергию списывает вызывающая система после успешной проверки.
    public bool RestorePast()
    {
        if (done) return false;
        var scraps = broken ? broken.GetComponentsInChildren<MeshRenderer>().Where(r => !r.GetComponent<TextMesh>()).Take(16).Select(r => (r.bounds, r.sharedMaterial)).ToArray() : new (Bounds, Material)[0];
        Apply(true);
        if (Application.isPlaying) Reassemble(scraps);
        if (restored) Fx.Sparks(restored.transform.position + Vector3.up * 0.5f, Fx.Past, 40, 3f);
        Fx.Ring(transform.position + Vector3.up * 0.1f, 6f, Fx.Past, 0.9f);
        Sounds.Play(Sfx.Rewind);
        GameEvents.RaiseTemporalObjectChanged(objectId, State);
        return true;
    }

    // Обломки взлетают и встают на место восстановленного; печь при этом разгорается.
    void Reassemble((Bounds box, Material look)[] scraps)
    {
        var views = restored ? restored.GetComponentsInChildren<Renderer>() : new Renderer[0];
        var whole = views.Length > 0 ? views[0].bounds : new Bounds(transform.position + Vector3.up * 2.5f, Vector3.one);
        foreach (var view in views) whole.Encapsulate(view.bounds);
        for (var i = 0; i < scraps.Length; i++)
        {
            var (box, look) = scraps[i];
            var bit = Fx.Part(null, PrimitiveType.Cube, box.center, Vector3.Min(box.size, Vector3.one * 0.6f), look, "Piece");
            var to = whole.center + Vector3.Scale(Random.insideUnitSphere, whole.extents);
            var flight = Flight.Send(bit.transform, () => to, 0.8f + i * 0.04f);
            flight.Arc = 1.1f;
            flight.EndScale = 0.4f;
        }
        if (views.Length > 0) StartCoroutine(Grow(views, whole));
        if (objectId != "asylum_stove") return;
        var flame = Fx.Hex("FF8A3C");
        var fire = new GameObject("Stove flare");
        fire.transform.position = whole.center + Vector3.up * 0.25f;
        var light = fire.AddComponent<Light>();
        light.color = flame;
        light.range = 5f;
        light.intensity = 3.5f;
        fire.AddComponent<FxFade>().life = 2.5f;
        Fx.Sparks(fire.transform.position, flame, 26, 2.5f);
    }

    // 0 — у опоры (края длинной стороны), 1 — середина пролёта.
    public static float FromSupport(Bounds whole, Vector3 at)
    {
        var axis = whole.size.x > whole.size.z ? 0 : 2;
        return whole.extents[axis] <= 0 ? 0 : 1f - Mathf.Clamp01(Mathf.Abs(at[axis] - whole.center[axis]) / whole.extents[axis]);
    }

    // Целое проявляется от опор к пролёту, пока летят обломки; коллизии готовы сразу.
    IEnumerator Grow(Renderer[] views, Bounds whole)
    {
        foreach (var view in views) view.enabled = false;
        for (var age = 0f; age < 1f; age += Time.deltaTime)
        {
            foreach (var view in views)
                if (view) view.enabled = age >= 0.15f + FromSupport(whole, view.bounds.center) * 0.7f;
            yield return null;
        }
        foreach (var view in views)
            if (view) view.enabled = true;
    }

    // Восстановление состояния из сохранения: без эффектов и событий.
    public void Apply(bool value)
    {
        done = value;
        if (restored) restored.SetActive(value);
        if (broken) broken.SetActive(!value);
        Physics.SyncTransforms();
    }
}

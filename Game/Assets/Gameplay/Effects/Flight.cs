using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Взятая вещь, патроны и обломки: летят к цели по дуге, крутятся, уменьшаются и исчезают.
// Идёт по игровому времени: под открытым окном вещь ждёт и долетает после него.
public class Flight : MonoBehaviour
{
    public float Duration = 0.7f, Arc = 0.5f, EndScale = 0.12f;
    Func<Vector3> goal;
    Vector3 from, size;
    float age;

    public static Flight Send(Transform thing, Func<Vector3> to, float duration = 0.7f)
    {
        var flight = thing.gameObject.AddComponent<Flight>();
        flight.goal = to;
        flight.from = thing.position;
        flight.size = thing.localScale;
        flight.Duration = duration;
        return flight;
    }

    // Летит копия вида: сам предмет мир тут же прячет по сюжету.
    public static Flight Copy(Transform source, Func<Vector3> to)
    {
        var views = source.GetComponentsInChildren<MeshRenderer>()
            .Where(r => r.enabled && !r.isPartOfStaticBatch && r.GetComponent<MeshFilter>() && !r.GetComponent<TextMesh>()).ToArray();
        if (views.Length == 0) return null;
        var box = views[0].bounds;
        foreach (var view in views) box.Encapsulate(view.bounds);
        var root = new GameObject("Taken " + source.name).transform;
        SceneManager.MoveGameObjectToScene(root.gameObject, source.gameObject.scene);
        root.position = box.center;
        foreach (var view in views)
        {
            var copy = new GameObject(view.name).transform;
            SceneManager.MoveGameObjectToScene(copy.gameObject, source.gameObject.scene);
            copy.SetPositionAndRotation(view.transform.position, view.transform.rotation);
            copy.localScale = view.transform.lossyScale;
            copy.SetParent(root, true);
            copy.gameObject.AddComponent<MeshFilter>().sharedMesh = view.GetComponent<MeshFilter>().sharedMesh;
            var look = copy.gameObject.AddComponent<MeshRenderer>();
            look.sharedMaterials = view.sharedMaterials;
            look.shadowCastingMode = ShadowCastingMode.Off;
        }
        return Send(root, to);
    }

    // Грудь героя: туда летит всё, что он забирает.
    public static Func<Vector3> ToHero(Vector3 otherwise) => () => PlayerController.Current ? PlayerController.Current.transform.position + Vector3.up * 1.1f : otherwise;

    void Update() => Step(Time.deltaTime);

    public void Step(float dt)
    {
        age += dt;
        var share = Mathf.Clamp01(age / Duration);
        var k = Mathf.SmoothStep(0, 1, share);
        transform.position = Vector3.Lerp(from, goal(), k) + Vector3.up * (Arc * Mathf.Sin(Mathf.PI * k));
        transform.Rotate(120f * dt, 420f * dt, 60f * dt, Space.World);
        transform.localScale = size * Mathf.Lerp(1f, EndScale, k * k);
        if (share >= 1f) Fx.Remove(gameObject);
    }
}

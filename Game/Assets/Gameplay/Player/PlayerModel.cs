using System.Linq;
using UnityEngine;

// Стилизованный Артур из простых фигур с процедурной анимацией.
public class PlayerModel : MonoBehaviour
{
    Transform legLeft, legRight, armLeft, armRight, body;
    Light watch;
    float walk, raise, glow, spin, spinTo, cock;
    Transform cylinder, hammer;
    Quaternion cylinderRest, hammerRest;
    readonly GameObject[] rounds = new GameObject[6];
    public Transform Muzzle { get; private set; }

    public void Build()
    {
        var coat = Fx.Mat(Fx.Hex("24201E"));
        var dark = Fx.Mat(Fx.Hex("121011"));
        var leather = Fx.Mat(Fx.Hex("4A3024"));
        var skin = Fx.Mat(Fx.Hex("CCA68C"));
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
        BuildGun();
        var face = Fx.Part(body, PrimitiveType.Sphere, new Vector3(-0.2f, 0.98f, 0.2f), new Vector3(0.14f, 0.14f, 0.05f), gold, "Watch");
        watch = face.AddComponent<Light>();
        watch.color = Fx.Past;
        watch.range = 2.5f;
        watch.intensity = 0.6f;
    }

    // Модель смотрит дулом в +Z, а опущенная рука направлена вниз.
    void BuildGun()
    {
        var gun = Fx.Pivot(armRight, "Revolver", new Vector3(0, -0.6f, 0.02f));
        gun.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        gun.localScale = Vector3.one * 1.4f; // настоящие 27 см теряются рядом с крупными руками фигуры
        Muzzle = gun;
        var prefab = GameplayConfig.Current.revolverModel;
        if (!prefab) return;
        var parts = Instantiate(prefab, gun, false).GetComponentsInChildren<Transform>();
        Transform Find(string name) => parts.FirstOrDefault(t => t.name == name);
        Muzzle = Find("Muzzle") ?? gun;
        cylinder = Find("Cylinder");
        hammer = Find("Hammer");
        if (cylinder) cylinderRest = cylinder.localRotation;
        if (hammer) hammerRest = hammer.localRotation;
        for (var i = 0; i < rounds.Length; i++) rounds[i] = Find("Round_" + (i + 1))?.gameObject;
    }

    // Патрон выбранного вида всплывает у плеча, чтобы было видно, чем стреляем.
    public void ShowRound(BulletKind kind) =>
        Cartridge(kind, transform.position + transform.right * 0.6f + Vector3.up * 1.45f, 6f, Vector3.up * 0.3f, 0f, 0.9f)?.SetParent(transform, true);

    public void DropRounds(BulletKind kind, int count)
    {
        for (var i = 0; i < count; i++)
            Cartridge(kind, Muzzle.position - Muzzle.forward * 0.2f, 2.5f, Random.insideUnitSphere + Vector3.up, 9f, 0.7f);
    }

    Transform Cartridge(BulletKind kind, Vector3 at, float scale, Vector3 velocity, float gravity, float life)
    {
        var c = GameplayConfig.Current;
        var prefab = kind == BulletKind.Slow ? c.ammoTemporal : kind == BulletKind.Freeze ? c.ammoEcho : c.ammoNormal;
        if (!Application.isPlaying || !prefab) return null;
        var round = Instantiate(prefab, at, Random.rotation);
        if (gravity <= 0) round.transform.rotation = Quaternion.identity;
        round.transform.localScale *= scale;
        var fade = round.AddComponent<FxFade>();
        fade.life = life;
        fade.gravity = gravity;
        fade.velocity = velocity;
        return round.transform;
    }

    public void WatchFlare(Color color)
    {
        watch.color = color;
        glow = 1f;
    }

    public void Recoil()
    {
        raise = 1.25f;
        spinTo += 60f;
        cock = 35f;
        armRight.localRotation = Quaternion.Euler(-110f, 0, 0); // сразу, чтобы трасса шла из поднятого дула
    }

    public void Animate(float speed, bool aiming, bool dodging, bool dead, Revolver gun, float dt)
    {
        // Барабан проворачивается на камору за выстрел и крутится при перезарядке.
        spinTo = gun.Reloading ? spinTo + dt * 540f : Mathf.Round(spinTo / 60f) * 60f;
        spin = Mathf.MoveTowards(spin, spinTo, dt * 720f);
        cock = Mathf.MoveTowards(cock, 0, dt * 220f);
        if (cylinder) cylinder.localRotation = cylinderRest * Quaternion.Euler(0, 0, spin);
        if (hammer) hammer.localRotation = hammerRest * Quaternion.Euler(-cock, 0, 0);
        for (var i = 0; i < rounds.Length; i++)
            if (rounds[i]) rounds[i].SetActive(i < gun.Ammo);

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

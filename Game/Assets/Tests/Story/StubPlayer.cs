using System.Collections.Generic;
using UnityEngine;

// ЗАГЛУШКА персонажа по контракту. Настоящего делает разработчик №1.
public class StubPlayer : MonoBehaviour, IPlayer
{
    public Vector3? WalkTo; // для автопилота
    CharacterController body;
    Transform view;
    float yaw, pitch = 12f, health = 100f, energy = 100f, maxEnergy = 100f, reload;
    int ammo = 6;
    bool controls, dead;
    readonly HashSet<string> abilities = new HashSet<string> { "unlock_echo" };
    readonly HashSet<string> upgrades = new HashSet<string>();
    readonly List<(float time, Vector3 position)> history = new List<(float, Vector3)>();

    public static GameObject Create()
    {
        var go = new GameObject("Player (заглушка)") { tag = "Player" };
        var controller = go.AddComponent<CharacterController>();
        controller.height = 1.8f;
        controller.radius = 0.35f;
        controller.center = Vector3.up * 0.9f;
        Part(go, PrimitiveType.Capsule, new Vector3(0, 0.8f, 0), new Vector3(0.6f, 0.75f, 0.45f), new Color(0.13f, 0.11f, 0.1f));
        Part(go, PrimitiveType.Sphere, new Vector3(0, 1.68f, 0), Vector3.one * 0.32f, new Color(0.8f, 0.65f, 0.55f));
        Part(go, PrimitiveType.Cylinder, new Vector3(0, 1.84f, 0), new Vector3(0.56f, 0.02f, 0.56f), new Color(0.07f, 0.06f, 0.06f));
        Part(go, PrimitiveType.Cylinder, new Vector3(0, 1.96f, 0), new Vector3(0.32f, 0.12f, 0.32f), new Color(0.07f, 0.06f, 0.06f));
        go.AddComponent<StubPlayer>();
        return go;
    }

    static void Part(GameObject parent, PrimitiveType type, Vector3 at, Vector3 size, Color color)
    {
        var part = GameObject.CreatePrimitive(type);
        DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent.transform, false);
        part.transform.localPosition = at;
        part.transform.localScale = size;
        Paint(part, color);
    }

    // Материал по умолчанию в сборке URP отсутствует, поэтому задаём свой.
    public static void Paint(GameObject go, Color color) =>
        go.GetComponent<Renderer>().material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };

    void Awake()
    {
        body = GetComponent<CharacterController>();
        var camera = new GameObject("Camera").AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.gameObject.AddComponent<AudioListener>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.fieldOfView = 65;
        camera.nearClipPlane = 0.1f;
        view = camera.transform;
    }

    void Update()
    {
        var main = Main.I;
        if (!controls || dead || Time.timeScale == 0) return;
        yaw += Input.GetAxis("Mouse X") * 2.5f;
        pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 2f, -25f, 55f);
        var input = new Vector3(Input.GetAxisRaw("Horizontal"), 0, Input.GetAxisRaw("Vertical"));
        var move = Quaternion.Euler(0, yaw, 0) * Vector3.ClampMagnitude(input, 1);
        if (WalkTo.HasValue)
        {
            var to = WalkTo.Value - transform.position;
            to.y = 0;
            move = Vector3.ClampMagnitude(to * 3f, 1);
            if (to.magnitude > 0.2f) yaw = Mathf.LerpAngle(yaw, Quaternion.LookRotation(to).eulerAngles.y, 6f * Time.deltaTime);
        }
        var speed = Input.GetKey(KeyCode.LeftShift) ? 6.5f : 4.8f;
        body.Move((move * speed + Vector3.down * 8f) * Time.deltaTime);
        if (move.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(move), 10f * Time.deltaTime);

        if (!main.TimeStopped) energy = Mathf.Min(maxEnergy, energy + 4f * Time.deltaTime);
        if (ammo == 0 && (reload += Time.deltaTime) > 1.3f) { ammo = 6; reload = 0; }
        history.Add((Time.time, transform.position));
        history.RemoveAll(h => h.time < Time.time - 3f);
        if (Input.GetKeyDown(KeyCode.Q)) StopTime();
        if (Input.GetKeyDown(KeyCode.R)) Rewind();
        if (Input.GetMouseButtonDown(0)) Shoot();
    }

    void LateUpdate()
    {
        var head = transform.position + Vector3.up * 1.6f;
        var back = Quaternion.Euler(pitch, yaw, 0) * new Vector3(0.7f, 0.55f, -3.8f);
        var distance = back.magnitude;
        if (Physics.SphereCast(head, 0.2f, back.normalized, out var hit, distance, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform))
            distance = hit.distance;
        view.position = head + back.normalized * distance;
        view.rotation = Quaternion.Euler(pitch, yaw, 0);
        var camera = view.GetComponent<Camera>();
        camera.backgroundColor = RenderSettings.fogColor;
    }

    public bool StopTime()
    {
        if (!HasAbility("unlock_stop") || Main.I.TimeStopped || !TrySpendTime(HasUpgrade("efficiency_1") ? 18f : 25f)) return false;
        GameEvents.RaiseAbilityUsed("unlock_stop");
        return true;
    }

    void Rewind()
    {
        if (!HasAbility("unlock_rewind") || history.Count == 0 || !TrySpendTime(20f)) return;
        Teleport(history[0].position);
        health = Mathf.Min(100f, health + 25f);
        history.Clear();
    }

    void Shoot()
    {
        if (ammo == 0) return;
        ammo--;
        var ray = new Ray(view.position, view.forward);
        var hits = Physics.RaycastAll(ray, 40f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            if (hit.transform.IsChildOf(transform)) continue;
            var enemy = hit.transform.GetComponent<StubEnemy>();
            if (enemy) enemy.TakeDamage(HasUpgrade("temporal_bullet_1") ? 35f : 25f);
            return;
        }
    }

    public void Damage(float amount)
    {
        if (dead) return;
        health = Mathf.Max(0, health - amount);
        if (health > 0) return;
        dead = true;
        GameEvents.RaisePlayerDied();
    }

    void Teleport(Vector3 position)
    {
        body.enabled = false;
        transform.position = position;
        body.enabled = true;
    }

    public bool ApplyUpgrade(string id)
    {
        if (Progression.Find(id) == null || !upgrades.Add(id)) return false;
        if (id == "capacity_1") maxEnergy = 130f;
        return true;
    }

    public bool HasUpgrade(string id) => upgrades.Contains(id);
    public void UnlockAbility(string id) => abilities.Add(id);
    public bool HasAbility(string id) => abilities.Contains(id);

    public bool TrySpendTime(float amount)
    {
        if (amount < 0 || amount > energy) return false;
        energy -= amount;
        return true;
    }

    public void RestoreTime(float amount) => energy = Mathf.Min(maxEnergy, energy + Mathf.Max(0, amount));

    public PlayerStats GetStats() => new PlayerStats { health = health, maxHealth = 100f, energy = energy, maxEnergy = maxEnergy, ammo = ammo, reserveAmmo = 99 };

    public void SetControlsEnabled(bool enabled) => controls = enabled;

    public void SpawnAt(Vector3 position, Quaternion rotation, bool restore)
    {
        Teleport(position);
        transform.rotation = rotation;
        yaw = rotation.eulerAngles.y;
        WalkTo = null;
        history.Clear();
        if (!restore) return;
        health = 100f;
        energy = maxEnergy;
        dead = false;
    }

    public void ResetRun()
    {
        abilities.Clear();
        abilities.Add("unlock_echo");
        upgrades.Clear();
        health = energy = maxEnergy = 100f;
        ammo = 6;
        dead = false;
    }
}

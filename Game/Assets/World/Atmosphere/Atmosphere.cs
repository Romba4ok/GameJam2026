using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Картинка целиком: цветокоррекция, эффекты способностей времени и настройка качества. Игровую логику не меняет.
public class Atmosphere : MonoBehaviour
{
    public static bool LowQuality
    {
        get => PlayerPrefs.GetInt("gfx_low", 0) == 1;
        set => PlayerPrefs.SetInt("gfx_low", value ? 1 : 0);
    }

    Volume stop, slow, rewind, echo;
    readonly List<ParticleSystem> reversing = new List<ParticleSystem>();
    readonly Dictionary<Enemy, Vector3> trails = new Dictionary<Enemy, Vector3>();
    ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[512];
    float nextTrail;
    bool wasRewinding;
    readonly Dictionary<ParticleSystem, float> rates = new Dictionary<ParticleSystem, float>();
    string thinnedFor = "";

    void Awake()
    {
        Layer("Base", 0).weight = 1;
        slow = Layer("Slow", 1);
        stop = Layer("Stop", 2);
        echo = Layer("Echo", 3);
        rewind = Layer("Rewind", 4);
    }

    Volume Layer(string name, int priority)
    {
        var go = new GameObject("Volume " + name);
        go.transform.SetParent(transform, false);
        var volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = priority;
        volume.sharedProfile = Resources.Load<VolumeProfile>("PostFx/" + name);
        volume.weight = 0;
        return volume;
    }

    void Update()
    {
        var dt = Time.unscaledDeltaTime;
        var strength = GameSettings.EffectIntensity;
        stop.weight = Mathf.MoveTowards(stop.weight, TimeController.Stopped ? strength : 0, dt * 5f);
        slow.weight = Mathf.MoveTowards(slow.weight, TimeController.Slowed && !TimeController.Stopped ? strength : 0, dt * 2.5f);
        echo.weight = Mathf.MoveTowards(echo.weight, Main.I && Main.I.UI.EchoActive ? strength : 0, dt * 1.5f);
        var player = PlayerController.Current;
        var since = player ? Time.unscaledTime - player.LastRewind : 99f;
        rewind.weight = Mathf.Clamp01(1f - since / WorldClock.RewindShow) * strength;

        if (player)
        {
            var data = player.View.Lens.GetUniversalAdditionalCameraData();
            // За главным меню локацию не видно: не тратим на неё видеокарту.
            var hidden = Main.I && Main.I.UI.InMainMenu;
            player.View.Lens.cullingMask = hidden ? 0 : ~0;
            data.renderPostProcessing = !LowQuality && !hidden;
            data.renderShadows = !LowQuality && !hidden;
            // Там, где нет крыши, видно небо: красим его в цвет тумана локации.
            player.View.Lens.backgroundColor = RenderSettings.fogColor;
        }
        Reverse();
        Trails();
        Thin();
    }

    // «Атмосферные эффекты: сниженные» — в локациях меньше пыли, капель и тумана.
    void Thin()
    {
        if (!Main.I || Main.I.Busy) return;
        var wanted = Main.I.LoadedLocation + GameSettings.ReducedAtmosphere;
        if (wanted == thinnedFor) return;
        thinnedFor = wanted;
        foreach (var system in FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var emission = system.emission;
            if (!rates.ContainsKey(system)) rates[system] = emission.rateOverTimeMultiplier;
            emission.rateOverTimeMultiplier = rates[system] * (GameSettings.ReducedAtmosphere ? 0.35f : 1f);
        }
    }

    // Пыль и обломки во время перемотки летят обратно.
    void Reverse()
    {
        if (!WorldClock.Rewinding)
        {
            wasRewinding = false;
            return;
        }
        if (!wasRewinding)
        {
            reversing.Clear();
            reversing.AddRange(FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None));
            wasRewinding = true;
        }
        foreach (var system in reversing)
        {
            if (!system) continue;
            if (buffer.Length < system.main.maxParticles) buffer = new ParticleSystem.Particle[system.main.maxParticles];
            var count = system.GetParticles(buffer);
            for (var i = 0; i < count; i++) buffer[i].position -= buffer[i].totalVelocity * (Time.deltaTime * 4f);
            system.SetParticles(buffer, count);
        }
    }

    // При замедлении за движущимися врагами тянутся следы.
    void Trails()
    {
        if (!TimeController.Slowed || TimeController.Stopped || Time.time < nextTrail) return;
        nextTrail = Time.time + 0.2f;
        foreach (var enemy in FindObjectsByType<Enemy>(FindObjectsSortMode.None))
        {
            if (enemy.IsDead) continue;
            var at = enemy.transform.position;
            if (trails.TryGetValue(enemy, out var before) && (at - before).sqrMagnitude > 0.004f) Fx.Echo(enemy.transform, before, 0.5f);
            trails[enemy] = at;
        }
    }
}

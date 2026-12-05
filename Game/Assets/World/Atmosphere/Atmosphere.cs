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

    public static bool Baseline; // замеры "-fps -before": картинка считается как в сборке 25

    Volume stop, slow, rewind, echo;
    readonly List<ParticleSystem> reversing = new List<ParticleSystem>();
    readonly Dictionary<Enemy, Vector3> trails = new Dictionary<Enemy, Vector3>();
    ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[512];
    float nextTrail;
    bool wasRewinding;
    float scale = 1f, spent; // разрешение 3D в долях экрана и окно замера
    int frames;

    void Awake()
    {
        gameObject.AddComponent<Lamps>();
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
        // В редакторе не трогаем: правка настроек конвейера осела бы в файле.
        if (!Application.isEditor && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)
            pipeline.renderScale = Resolution();
        var dt = Time.unscaledDeltaTime;
        stop.weight = Mathf.MoveTowards(stop.weight, TimeController.Stopped ? 1 : 0, dt * 5f);
        slow.weight = Mathf.MoveTowards(slow.weight, TimeController.Slowed && !TimeController.Stopped ? 1 : 0, dt * 2.5f);
        echo.weight = Mathf.MoveTowards(echo.weight, Main.I && Main.I.UI.EchoActive ? 1 : 0, dt * 1.5f);
        var player = PlayerController.Current;
        var since = player ? Time.unscaledTime - player.LastRewind : 99f;
        rewind.weight = Mathf.Clamp01(1f - since / WorldClock.RewindShow);

        if (player)
        {
            var data = player.View.Lens.GetUniversalAdditionalCameraData();
            // За главным меню локацию не видно: не тратим на неё видеокарту.
            var hidden = Main.I && Main.I.UI.InMainMenu;
            player.View.Lens.cullingMask = hidden ? 0 : ~0;
            data.renderPostProcessing = !LowQuality && !hidden;
            data.renderShadows = !LowQuality && !hidden;
            data.SetRenderer(LowQuality && !Baseline ? 1 : 0); // у простой графики рендерер без затенения в углах (SSAO)
            // Там, где нет крыши, видно небо: красим его в цвет тумана локации.
            player.View.Lens.backgroundColor = RenderSettings.fogColor;
        }
        Reverse();
        Trails();
    }

    // На слабой видеокарте больше всего стоит число точек: кадров мало — 3D считаем в меньшем разрешении,
    // хватает с запасом — возвращаем. Надписи и окна всегда в полном.
    float Resolution()
    {
        if (LowQuality) return 0.7f;
        if (Baseline) return 1f;
        var dt = Time.unscaledDeltaTime;
        // Меню, загрузка, свёрнутое окно и разовые зависания о скорости игры не говорят.
        if (!Main.I || Main.I.UI.InMainMenu || Main.I.Busy || !Application.isFocused || dt > 0.5f) spent = frames = 0;
        else
        {
            spent += dt;
            frames++;
        }
        if (spent < 2f) return scale;
        var next = NextScale(scale, frames / spent, Screen.height);
        if (next != scale) Debug.Log($"Разрешение 3D: {next:0.00} от экрана (было {frames / spent:0} к/с)");
        scale = next;
        spent = frames = 0;
        return scale;
    }

    // Шаг на 0,1. Ниже 600 строк и 0,6 экрана не опускаемся; вверх — только если и после шага останется запас,
    // иначе картинка «дышала» бы туда-сюда.
    public static float NextScale(float scale, float fps, int height)
    {
        var floor = Mathf.Clamp(600f / height, 0.6f, 1f);
        if (fps < 28f) return Mathf.Max(floor, scale - 0.1f);
        var up = Mathf.Min(1f, scale + 0.1f);
        return fps * scale * scale / (up * up) > 33f ? up : scale;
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

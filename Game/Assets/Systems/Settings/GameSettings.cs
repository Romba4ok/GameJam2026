using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Настройки игрока в PlayerPrefs. Громкость хранит Sounds, переключатель простой графики — Atmosphere.
public static class GameSettings
{
    public static readonly int[] FpsLimits = { 30, 60, 120, 0 };

    public static float Sensitivity { get => PlayerPrefs.GetFloat("mouse_sensitivity", 1f); set => PlayerPrefs.SetFloat("mouse_sensitivity", Mathf.Clamp(value, 0.2f, 2f)); }
    public static float CameraBob { get => PlayerPrefs.GetFloat("camera_bob", 1f); set => PlayerPrefs.SetFloat("camera_bob", Mathf.Clamp01(value)); }
    public static float EffectIntensity { get => PlayerPrefs.GetFloat("fx_intensity", 1f); set => PlayerPrefs.SetFloat("fx_intensity", Mathf.Clamp01(value)); }
    public static bool ReducedAtmosphere { get => PlayerPrefs.GetInt("atmo_low", 0) == 1; set => PlayerPrefs.SetInt("atmo_low", value ? 1 : 0); }
    public static bool VSync { get => PlayerPrefs.GetInt("vsync", 0) == 1; set => PlayerPrefs.SetInt("vsync", value ? 1 : 0); }
    public static int FpsLimit { get => PlayerPrefs.GetInt("fps_limit", 0); set => PlayerPrefs.SetInt("fps_limit", value); }

    public static void ApplyFrameRate()
    {
        QualitySettings.vSyncCount = VSync ? 1 : 0;
        Application.targetFrameRate = FpsLimit > 0 ? FpsLimit : -1;
    }

    // Разрешение и режим окна применяются при запуске, только если игрок их выбирал.
    public static void ApplyStartup()
    {
        ApplyFrameRate();
        if (!PlayerPrefs.HasKey("screen_w")) return;
        ApplyScreen(PlayerPrefs.GetInt("screen_w"), PlayerPrefs.GetInt("screen_h"), PlayerPrefs.GetInt("screen_full", 0) == 1);
    }

    public static void ApplyScreen(int width, int height, bool full)
    {
        PlayerPrefs.SetInt("screen_w", width);
        PlayerPrefs.SetInt("screen_h", height);
        PlayerPrefs.SetInt("screen_full", full ? 1 : 0);
        Screen.SetResolution(width, height, full ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
    }

    // Что поддерживает монитор (не меньше 1280x720) плюс обычные 16:9.
    public static List<Vector2Int> Resolutions(int maxWidth, int maxHeight, IEnumerable<Vector2Int> supported)
    {
        var common = new[] { new Vector2Int(1280, 720), new Vector2Int(1366, 768), new Vector2Int(1600, 900), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440), new Vector2Int(3840, 2160) };
        var list = supported.Concat(common).Where(r => r.x >= 1280 && r.y >= 720 && r.x <= maxWidth && r.y <= maxHeight)
            .Distinct().OrderBy(r => r.x).ThenBy(r => r.y).ToList();
        if (list.Count == 0) list.Add(new Vector2Int(1280, 720));
        return list;
    }
}

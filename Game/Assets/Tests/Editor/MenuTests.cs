using System;
using System.Linq;
using UnityEngine;
using static TestRunner;

public static class MenuTests
{
    public static (string, Action)[] Suites => new (string, Action)[] { ("menu", MenuSuite) };

    static void MenuSuite()
    {
        var shader = Resources.Load<Shader>("Menu/MenuScene");
        Check(shader && shader.isSupported, "шейдер живого фона меню собирается");
        var names = new[] { "background", "settings_bg", "title", "line", "subtitle", "button", "button_active", "label0", "label1", "label2", "label3", "label4",
            "gear", "noise", "masks", "panel_fill", "divider", "knob", "track_fill", "track_empty" };
        var missing = names.Where(n => !Resources.Load<Texture2D>("Menu/" + n)).ToList();
        Check(missing.Count == 0, "все картинки меню на месте: " + string.Join(", ", missing));
        var background = Resources.Load<Texture2D>("Menu/background");
        Check(background && background.width == 1672 && background.height == 941, "фон импортирован в размере референса");
        Check(Resources.Load<Font>("Menu/Tinos-Regular"), "шрифт меню на месте");

        foreach (var (w, h) in new[] { (1280, 720), (1366, 768), (1920, 1080), (2560, 1440), (3840, 2160), (1280, 1024), (2560, 1080) })
        {
            var screen = new Rect(-0.5f, -0.5f, w + 1, h + 1);
            bool Visible(Rect frame, Rect r)
            {
                var scale = frame.width / MenuLayout.Width;
                return screen.Contains(frame.position + r.min * scale) && screen.Contains(frame.position + r.max * scale);
            }
            var cover = MenuLayout.Cover(w, h);
            Check(MenuLayout.Buttons.All(b => Visible(cover, b)) && Visible(cover, MenuLayout.Title) && cover.width >= w - 0.5f && cover.height >= h - 0.5f,
                $"{w}x{h}: фон закрывает экран, название и кнопки в кадре");
            Check(Visible(MenuLayout.Panels(w, h), new Rect(180, 92, 1312, 790)) && Visible(MenuLayout.Panels(w, h), new Rect(442, 796, 788, 64)), $"{w}x{h}: панели настроек и управления в кадре");
        }

        var listed = MenuLayout.Controls.SelectMany(c => c.rows).ToList();
        var actions = listed.SelectMany(r => r.used).ToList();
        var forgotten = Controls.Map.Keys.Where(a => a != "debug_menu" && !actions.Contains(a)).ToList();
        Check(forgotten.Count == 0, "экран «Управление» перечисляет все действия: " + string.Join(", ", forgotten));
        Check(listed.All(r => r.used.All(a => r.keys.Split(' ').Contains(MenuLayout.KeyName(Controls.Map[a])))), "клавиши на экране «Управление» совпадают с назначенными");

        var resolutions = GameSettings.Resolutions(1920, 1080, new[] { new Vector2Int(800, 600), new Vector2Int(1920, 1080), new Vector2Int(3840, 2160) });
        Check(resolutions.Count > 1 && resolutions.All(r => r.x >= 1280 && r.x <= 1920 && r.y <= 1080) && resolutions.Distinct().Count() == resolutions.Count,
            "список разрешений ограничен монитором и без повторов");

        var had = PlayerPrefs.HasKey("mouse_sensitivity");
        var before = GameSettings.Sensitivity;
        GameSettings.Sensitivity = 99f;
        Check(Mathf.Approximately(GameSettings.Sensitivity, 2f), "чувствительность мыши сохраняется и не выходит за пределы");
        if (had) GameSettings.Sensitivity = before;
        else PlayerPrefs.DeleteKey("mouse_sensitivity");
    }
}

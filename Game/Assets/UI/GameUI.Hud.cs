using UnityEngine;

// Прицел и эффекты поверх картинки. Панели игрового HUD — в Hud/GameUI.HudPanels.cs.
public partial class GameUI
{
    static PlayerController Hero => PlayerController.Current;
    public bool EchoActive => Time.unscaledTime < echoUntil;

    void UpdateAim()
    {
        aimed = null;
        if (Panel != "" || !Hero) return;
        var eye = Hero.View.transform;
        if (Ballistics.First(eye.position, eye.forward, 40f, Hero.transform, out var hit)) aimed = hit.collider.GetComponentInParent<Enemy>();
    }

    void Overlays()
    {
        var screen = new Rect(0, 0, width, 720);
        var now = Time.unscaledTime;
        var low = Atmosphere.LowQuality;
        if (TimeController.Stopped)
        {
            Vignette(Blue, 0.55f);
            if (low) Fill(screen, Alpha(Blue, 0.1f));
        }
        else if (TimeController.Slowed)
        {
            Vignette(Violet, 0.5f);
            if (low) Fill(screen, Alpha(Violet, 0.1f));
        }
        var wave = (now - stopSince) / 0.65f;
        if (wave < 1f)
        {
            var size = 80 + wave * width * 1.7f;
            Sprite("wave", new Rect(width / 2 - size / 2, 360 - size / 2, size, size), Alpha(new Color(0.75f, 0.92f, 1f), (1 - wave) * 0.85f));
        }
        if (EchoActive) Vignette(Blue, 0.35f * Mathf.Clamp01(echoUntil - now));
        if (!Hero) return;
        var rewind = (now - Hero.LastRewind) / WorldClock.RewindShow;
        if (rewind < 1f)
        {
            Vignette(Blue, 0.8f * (1 - rewind));
            // Полосы бегущей назад плёнки.
            for (var i = 0; i < 9; i++)
            {
                var y = Mathf.Repeat(i * 83f - now * 900f, 720f);
                Fill(new Rect(0, y, width, 1 + i % 3), Alpha(new Color(0.7f, 0.9f, 1f), 0.22f * (1 - rewind)));
            }
            Dial(new Vector2(width / 2, 330), 250, -now * 600f, 0.22f * (1 - rewind));
        }
        var hurt = now - Hero.LastHurt;
        if (hurt < 0.6f) Vignette(Blood, (0.6f - hurt) * 1.5f);
        var stats = M.Player.GetStats();
        var health = stats.health / Mathf.Max(1, stats.maxHealth);
        if (M.Playing && health > 0 && health < 0.3f) Vignette(Blood, 0.35f + 0.25f * Mathf.Sin(now * 5f));
    }

    void Vignette(Color color, float alpha) => Sprite("vignette", new Rect(0, 0, width, 720), Alpha(color, alpha));

    void Dial(Vector2 centre, float size, float handAngle, float alpha)
    {
        Sprite("dial", new Rect(centre.x - size / 2, centre.y - size / 2, size, size), Alpha(Color.white, alpha));
        Spoke(centre, handAngle, size * 0.04f, size * 0.38f, size * 0.025f, Alpha(Gold, alpha));
    }

    // Отрезок от радиуса inner до outer под углом (0 = двенадцать часов).
    void Spoke(Vector2 centre, float angle, float inner, float outer, float thick, Color color)
    {
        var matrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle, centre * (Screen.height / 720f));
        Fill(new Rect(centre.x - thick / 2, centre.y - outer, thick, outer - inner), color);
        GUI.matrix = matrix;
    }

    void Turned(string sprite, Rect rect, float angle, Color color)
    {
        var matrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle, rect.center * (Screen.height / 720f));
        Sprite(sprite, rect, color);
        GUI.matrix = matrix;
    }

    void Crosshair()
    {
        var hit = Time.unscaledTime - Hero.LastHit < 0.18f;
        var centre = new Vector2(width / 2, 360);
        Fill(new Rect(centre.x - 2.5f, centre.y - 2.5f, 5, 5), new Color(0, 0, 0, 0.55f));
        Fill(new Rect(centre.x - 1.5f, centre.y - 1.5f, 3, 3), hit ? Gold : Paper);
        var spread = Hero.View.Aiming ? 8f : 12f;
        var length = hit ? 8f : 5f;
        for (var i = 0; i < 4; i++) Spoke(centre, i * 90 + (hit ? 45 : 0), spread, spread + length, 2, Alpha(hit ? Gold : Paper, hit ? 1f : 0.6f));
    }
}

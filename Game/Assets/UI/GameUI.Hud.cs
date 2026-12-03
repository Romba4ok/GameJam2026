using System.Linq;
using UnityEngine;

// Игровой экран: шкалы, патроны, способности, цель под прицелом и полоса босса.
public partial class GameUI
{
    Enemy aimed;

    static PlayerController Hero => PlayerController.Current;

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
        if (TimeController.Stopped)
        {
            Fill(screen, Alpha(Blue, 0.12f));
            foreach (var edge in new[] { new Rect(0, 0, width, 6), new Rect(0, 714, width, 6), new Rect(0, 0, 6, 720), new Rect(width - 6, 0, 6, 720) })
                Fill(edge, Alpha(Gold, 0.8f));
        }
        else if (TimeController.Slowed) Fill(screen, new Color(0.54f, 0.4f, 0.71f, 0.14f));
        if (Time.unscaledTime < echoUntil) Fill(screen, Alpha(Blue, 0.25f));
        if (!Hero) return;
        var rewind = Time.unscaledTime - Hero.LastRewind;
        if (rewind < 0.5f) Fill(screen, Alpha(Blue, 0.5f - rewind));
        var hurt = Time.unscaledTime - Hero.LastHurt;
        if (hurt < 0.45f) Fill(screen, Alpha(Wine, 0.5f - hurt));
    }

    void Hud()
    {
        var stats = M.Player.GetStats();
        var quest = S.Quests.Current();
        Fill(new Rect(14, 14, 430, 76), Alpha(Coal, 0.75f));
        GUI.Label(new Rect(24, 18, 410, 24), M.InArena ? "Тестовая арена" : quest != null ? quest.name : "Все дела закрыты", small);
        GUI.Label(new Rect(24, 40, 410, 50), M.InArena ? "F10: другие арены и переход в игру" : S.Quests.Objective(S.Flags), small);

        Fill(new Rect(14, 586, 360, 120), Alpha(Coal, 0.75f));
        Bar(new Rect(24, 594, 340, 20), stats.health / stats.maxHealth, Wine, $"Здоровье {stats.health:0}");
        Bar(new Rect(24, 620, 340, 20), stats.energy / stats.maxEnergy, Hex("2A6680"), $"Время {stats.energy:0} / {stats.maxEnergy:0}");
        var drum = new string('●', stats.ammo) + new string('○', Mathf.Max(0, GameplayConfig.Current.magazine - stats.ammo));
        GUI.Label(new Rect(24, 646, 340, 26), Hero.Gun.Reloading ? "Перезарядка..." : $"Барабан {drum}   резерв {stats.reserveAmmo}", small);
        var mode = Hero.AmmoMode == BulletKind.Normal ? "обычные" : Hero.AmmoMode == BulletKind.Slow ? "замедляющие" : "замораживающие";
        GUI.Label(new Rect(24, 672, 340, 26), "Пули: " + mode + (Hero.HasUpgrade("temporal_bullet_1") ? " (V)" : ""), small);

        var abilities = new[]
        {
            ("unlock_echo", "T эхо"), ("unlock_stop", "Q стоп"), ("unlock_rewind", "F перемотка"),
            ("unlock_slow", "C замедление"), ("unlock_restore", "E восстановление"),
        };
        var text = string.Join("   ", abilities.Where(a => M.Player.HasAbility(a.Item1)).Select(a => a.Item2)) + "   G жертва";
        if (Hero.HasUpgrade("echo_shot_1")) text += "   X эхо выстрела";
        if (TimeController.Stopped) text = $"ВРЕМЯ СТОИТ {TimeController.StopLeft:0.0}   " + text;
        else if (TimeController.Slowed) text = $"ЗАМЕДЛЕНИЕ {TimeController.SlowLeft:0.0}   " + text;
        var line = new GUIStyle(small) { alignment = TextAnchor.LowerRight };
        GUI.Label(new Rect(width - 700, 650, 690, 54), text, line);
        GUI.Label(new Rect(width - 260, 14, 250, 26), $"Фрагменты: {S.Inventory.Count("fragment")}   Цикл: {S.Cycles + 1}", small);
        GUI.Label(new Rect(width - 260, 40, 250, 26), "Tab J K Esc", small);

        if (Panel != "") return;
        var boss = Doppelganger.Active;
        if (boss && !boss.IsDead) Target(boss.Title + (boss.Phase == 1 ? "" : boss.Shielded ? " — щит: остановите время и разбейте якоря" : " — беззащитен"), boss.Health / boss.MaxHealth, 520);
        else if (aimed && !aimed.IsDead) Target(aimed.Title, aimed.Health / aimed.MaxHealth, 300);
        var hit = Time.unscaledTime - Hero.LastHit < 0.18f;
        var centre = new Vector2(width / 2, 360);
        Fill(new Rect(centre.x - (hit ? 4 : 2), centre.y - (hit ? 4 : 2), hit ? 8 : 4, hit ? 8 : 4), hit ? Gold : Paper);
        if (M.Focus == null) return;
        Fill(new Rect(width / 2 - 250, 520, 500, 40), Alpha(Coal, 0.85f));
        GUI.Label(new Rect(width / 2 - 240, 526, 480, 32), M.Focus.GetInteractionText(), label);
    }

    void Target(string name, float part, float size)
    {
        Fill(new Rect(width / 2 - size / 2 - 8, 96, size + 16, 52), Alpha(Coal, 0.75f));
        GUI.Label(new Rect(width / 2 - size / 2, 98, size, 24), name, small);
        Bar(new Rect(width / 2 - size / 2, 124, size, 16), part, Wine, "");
    }
}

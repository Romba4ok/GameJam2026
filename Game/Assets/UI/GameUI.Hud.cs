using UnityEngine;

// Игровой экран: задание, здоровье, часы времени, барабан, способности, подсказки и эффекты поверх картинки.
public partial class GameUI
{
    Enemy aimed;
    float healthShown = 100, healthGhost = 100, energyShown = 60, dialSpin, drumTurn, shotKick, promptAlpha;
    float questSince, stopSince = -10, lastFrame;
    int lastAmmo = 6;
    bool wasStopped;
    string questKey = "", promptKey = "E", promptText = "";

    static PlayerController Hero => PlayerController.Current;
    public bool EchoActive => Time.unscaledTime < echoUntil;

    void UpdateAim()
    {
        aimed = null;
        if (Panel != "" || !Hero) return;
        var eye = Hero.View.transform;
        if (Ballistics.First(eye.position, eye.forward, 40f, Hero.transform, out var hit)) aimed = hit.collider.GetComponentInParent<Enemy>();
    }

    // Плавность считаем по кадрам, а не по вызовам OnGUI (их несколько за кадр).
    void Animate()
    {
        if (Event.current.type != EventType.Repaint) return;
        var dt = Mathf.Clamp(Time.unscaledTime - lastFrame, 0, 0.1f);
        lastFrame = Time.unscaledTime;
        if (TimeController.Stopped && !wasStopped) stopSince = Time.unscaledTime;
        wasStopped = TimeController.Stopped;
        if (!Hero) return;
        var stats = M.Player.GetStats();
        healthShown = Mathf.MoveTowards(healthShown, stats.health, dt * 160f);
        healthGhost = healthGhost < healthShown ? healthShown : Mathf.MoveTowards(healthGhost, healthShown, dt * 28f);
        energyShown = Mathf.MoveTowards(energyShown, stats.energy, dt * 55f);
        dialSpin += dt * (WorldClock.Rewinding ? -540f : 0f);
        if (!WorldClock.Rewinding) dialSpin = Mathf.MoveTowardsAngle(dialSpin, 0, dt * 360f);
        if (stats.ammo < lastAmmo) shotKick = 1f;
        lastAmmo = stats.ammo;
        shotKick = Mathf.MoveTowards(shotKick, 0, dt * 4f);
        drumTurn = Hero.Gun.Reloading ? drumTurn + dt * 480f : Mathf.MoveTowardsAngle(drumTurn, (GameplayConfig.Current.magazine - stats.ammo) * -60f, dt * 420f);
        var focus = Panel == "" ? M.Focus : null;
        if (focus)
        {
            promptKey = focus.kind == Interactable.Kind.Echo ? "T" : "E";
            promptText = focus.prompt;
        }
        promptAlpha = Mathf.MoveTowards(promptAlpha, focus ? 1 : 0, dt * 6f);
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

    void Hud()
    {
        var stats = M.Player.GetStats();
        QuestBlock();
        Counters();
        TimeClock(stats);
        HealthBar(stats);
        Ammunition(stats);
        Abilities(stats);
        if (Panel != "") return;
        var boss = Doppelganger.Active;
        if (boss && !boss.IsDead) Target(boss.Title + (boss.Phase == 1 ? "" : boss.Shielded ? " — щит: остановите время и разбейте якоря" : " — беззащитен"), boss.Health / boss.MaxHealth, 560);
        else if (aimed && !aimed.IsDead) Target(aimed.Title, aimed.Health / aimed.MaxHealth, 300);
        Crosshair();
        Prompt();
    }

    void QuestBlock()
    {
        var quest = S.Quests.Current();
        var name = M.InArena ? "Тестовая арена" : quest != null ? quest.name : "Все дела закрыты";
        var goal = M.InArena ? "F10: другие арены и переход в игру" : S.Quests.Objective(S.Flags);
        if (name + goal != questKey)
        {
            questKey = name + goal;
            questSince = Time.unscaledTime;
        }
        var fresh = Time.unscaledTime - questSince;
        var enter = Mathf.SmoothStep(0, 1, fresh / 0.6f);
        var height = Mathf.Max(24, tiny.CalcHeight(new GUIContent(goal), 330));
        var box = new Rect(16, 16, 380, 54 + height);
        Panel9(box, 0.92f);
        Turned("gear", new Rect(26, 25, 20, 20), Time.unscaledTime * 18f, Color.white);
        var slide = (1 - enter) * -18f;
        Text(new Rect(54 + slide, 21, 332, 28), name, heading, enter);
        Sprite("rule", new Rect(30, 50, 352, 8), Alpha(Color.white, 0.9f));
        Text(new Rect(40 + slide, 60, 340, height + 6), goal, tiny, enter);
        if (fresh < 1.6f) Fill(new Rect(box.x + 4, box.yMax - 4, (box.width - 8) * Mathf.Clamp01(fresh / 0.8f), 2), Alpha(Gold, 1.6f - fresh));
    }

    void Counters()
    {
        var box = new Rect(width - 236, 16, 220, 64);
        Panel9(box, 0.92f);
        Turned("gear", new Rect(box.x + 10, box.y + 9, 46, 46), Time.unscaledTime * 12f * (WorldClock.Rewinding ? -8f : TimeController.Stopped ? 0f : 1f), Color.white);
        Turned("gear", new Rect(box.x + 40, box.y + 34, 24, 24), -Time.unscaledTime * 23f * (TimeController.Stopped ? 0f : 1f), new Color(1, 1, 1, 0.75f));
        Text(new Rect(box.x + 70, box.y + 8, 150, 24), $"Фрагменты  {S.Inventory.Count("fragment")}", tiny, 1);
        Text(new Rect(box.x + 70, box.y + 32, 150, 24), $"Цикл  {S.Cycles + 1}", tiny, 1);
        var x = width - 236;
        foreach (var (key, hint) in new[] { ("Tab", "вещи"), ("J", "журнал"), ("K", "дела") })
        {
            var w = key.Length > 1 ? 34 : 22;
            KeyCap(new Rect(x, 86, w, 20), key, 0.8f);
            Text(new Rect(x + w + 4, 85, 60, 22), hint, micro, 0.75f);
            x += w + (hint.Length > 4 ? 56 : 46);
        }
    }

    void TimeClock(PlayerStats stats)
    {
        var centre = new Vector2(76, 646);
        const float size = 124;
        var active = TimeController.Stopped || TimeController.Slowed || WorldClock.Rewinding;
        if (active) Sprite("wave", new Rect(centre.x - 78, centre.y - 78, 156, 156), Alpha(Blue, 0.55f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f)));
        Sprite("dial", new Rect(centre.x - size / 2, centre.y - size / 2, size, size), Color.white);
        var part = Mathf.Clamp01(energyShown / Mathf.Max(1, stats.maxEnergy));
        for (var i = 0; i < 48; i++)
        {
            var lit = i < Mathf.CeilToInt(part * 48 - 0.01f);
            Spoke(centre, i * 7.5f, 42, 51, 3.2f, lit ? new Color(0.45f, 0.86f, 1f, 0.95f) : new Color(0.3f, 0.38f, 0.46f, 0.4f));
        }
        Spoke(centre, part * 360f + dialSpin, 22, 40, 2.4f, Gold);
        Text(new Rect(centre.x - 40, centre.y - 17, 80, 30), $"{stats.energy:0}", number, 1);
        Text(new Rect(centre.x - 40, centre.y + 8, 80, 20), "время", microCentre, 0.8f);
    }

    void HealthBar(PlayerStats stats)
    {
        var box = new Rect(146, 654, 258, 50);
        Panel9(box, 0.92f);
        var max = Mathf.Max(1, stats.maxHealth);
        Text(new Rect(box.x + 14, box.y + 5, 150, 22), "Здоровье", tiny, 1);
        Text(new Rect(box.xMax - 74, box.y + 5, 60, 22), $"{stats.health:0}", tinyRight, 1);
        var bar = new Rect(box.x + 14, box.y + 30, box.width - 28, 9);
        Fill(new Rect(bar.x - 1, bar.y - 1, bar.width + 2, bar.height + 2), Alpha(Gold, 0.55f));
        Fill(bar, new Color(0.07f, 0.03f, 0.04f, 1f));
        Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(healthGhost / max), bar.height), new Color(0.86f, 0.66f, 0.45f, 0.9f));
        Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(healthShown / max), bar.height), Blood);
        Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(healthShown / max), 3), new Color(1, 0.6f, 0.55f, 0.35f));
        for (var i = 1; i < 10; i++) Fill(new Rect(bar.x + bar.width * i / 10f, bar.y, 1, bar.height), new Color(0, 0, 0, 0.45f));
    }

    void Ammunition(PlayerStats stats)
    {
        var kick = shotKick * shotKick;
        var centre = new Vector2(width - 66 + kick * 5f, 654 + kick * 4f);
        const float size = 96;
        Panel9(new Rect(width - 246, 636, 134, 68), 0.92f);
        Text(new Rect(width - 234, 640, 120, 30), Hero.Gun.Reloading ? "…" : $"{stats.ammo} / {stats.reserveAmmo}", number, 1);
        var mode = Hero.AmmoMode == BulletKind.Normal ? "обычные" : Hero.AmmoMode == BulletKind.Slow ? "замедляющие" : "замораживающие";
        var tint = Hero.AmmoMode == BulletKind.Normal ? Paper : Hero.AmmoMode == BulletKind.Slow ? Blue : Violet;
        Text(new Rect(width - 244, 674, 130, 22), Hero.Gun.Reloading ? "перезарядка" : mode, microCentre, 1, tint);
        if (Hero.HasUpgrade("temporal_bullet_1")) KeyCap(new Rect(width - 244, 612, 20, 20), "V", 0.85f);
        Turned("drum", new Rect(centre.x - size / 2, centre.y - size / 2, size, size), drumTurn, Color.white);
        for (var i = 0; i < GameplayConfig.Current.magazine; i++)
        {
            var angle = (i * 60f + drumTurn - 90f) * Mathf.Deg2Rad;
            var at = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 28.2f;
            var spent = GameplayConfig.Current.magazine - stats.ammo;
            if (i >= spent) Sprite("round", new Rect(at.x - 10, at.y - 10, 20, 20), Color.Lerp(Color.white, tint, Hero.AmmoMode == BulletKind.Normal ? 0f : 0.65f));
        }
        if (kick > 0.05f) Sprite("wave", new Rect(centre.x - 60, centre.y - 60, 120, 120), new Color(1f, 0.75f, 0.4f, kick * 0.8f));
    }

    void Abilities(PlayerStats stats)
    {
        var c = GameplayConfig.Current;
        var player = M.Player;
        var list = new (bool open, string icon, string key, float cost, float left, string name)[]
        {
            (player.HasAbility("unlock_echo"), "ico_echo", "T", player.Cost(8f), 0, "эхо"),
            (player.HasAbility("unlock_stop"), "ico_stop", "Q", player.Cost(c.stopCost), TimeController.StopLeft, "стоп"),
            (player.HasAbility("unlock_rewind"), "ico_rewind", "F", player.Cost(c.rewindCost), 0, "назад"),
            (player.HasAbility("unlock_slow"), "ico_slow", "C", player.Cost(c.slowCost), TimeController.SlowLeft, "медленно"),
            (player.HasAbility("unlock_restore"), "ico_restore", "E", player.Cost(Director.RestoreCost), 0, "починить"),
            (true, "ico_sacrifice", "G", 0, 0, "жертва"),
            (Hero.HasUpgrade("echo_shot_1"), "ico_shot", "X", player.Cost(c.echoShotCost), 0, "выстрел"),
        };
        const float step = 58;
        var x = Mathf.Max(414, width / 2 - list.Length * step / 2);
        var y = x + list.Length * step > width - 252 ? 556f : 642f;
        foreach (var a in list)
        {
            var slot = new Rect(x, y, 52, 52);
            Panel9(slot, a.open ? 0.92f : 0.45f);
            var enough = a.key == "G" ? stats.health > c.sacrificeHealth : stats.energy + 0.01f >= a.cost;
            var colour = !a.open ? new Color(1, 1, 1, 0.1f) : a.left > 0 ? Blue : !enough ? new Color(0.5f, 0.5f, 0.55f, 0.55f) : a.key == "G" ? new Color(0.86f, 0.36f, 0.36f) : Paper;
            Sprite(a.icon, new Rect(slot.x + 10, slot.y + 7, 32, 32), colour);
            if (a.open)
            {
                if (a.left > 0)
                {
                    Fill(new Rect(slot.x + 5, slot.y + 3, 42, 2), Blue);
                    Text(new Rect(slot.x, slot.y - 22, 52, 20), $"{a.left:0.0}", microCentre, 1, Blue);
                }
                else Text(new Rect(slot.x, slot.y + 34, 52, 18), a.name, microCentre, 0.7f);
                KeyCap(new Rect(slot.x + 17, slot.yMax - 1, 18, 18), a.key, enough ? 1f : 0.45f);
            }
            x += step;
        }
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

    void Prompt()
    {
        if (promptAlpha <= 0.01f) return;
        var text = tiny.CalcSize(new GUIContent(promptText)).x;
        var total = text + 74;
        var y = 478 + (1 - promptAlpha) * 10f;
        var box = new Rect(width / 2 - total / 2, y, total, 40);
        Panel9(box, promptAlpha * 0.95f);
        KeyCap(new Rect(box.x + 11, box.y + 7, 26, 26), promptKey, promptAlpha);
        Text(new Rect(box.x + 48, box.y + 9, text + 20, 24), promptText, tiny, promptAlpha);
    }

    void Target(string name, float part, float size)
    {
        var box = new Rect(width / 2 - size / 2 - 16, 92, size + 32, 52);
        Panel9(box, 0.92f);
        Text(new Rect(box.x, box.y + 5, box.width, 24), name, microCentre, 1);
        var bar = new Rect(width / 2 - size / 2, box.y + 33, size, 8);
        Fill(new Rect(bar.x - 1, bar.y - 1, bar.width + 2, bar.height + 2), Alpha(Gold, 0.55f));
        Fill(bar, new Color(0.07f, 0.03f, 0.04f, 1f));
        Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(part), bar.height), Blood);
    }
}

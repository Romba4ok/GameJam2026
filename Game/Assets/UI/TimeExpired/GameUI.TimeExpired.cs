using UnityEngine;

// Экран «Время истекло» по image/time_expired.png: конец цикла после гибели. Итоги берутся из GameState,
// а новый цикл начинает Main.Reborn, когда игрок нажал кнопку и часы отмотались назад.
public partial class GameUI
{
    static readonly Color Ivory = Hex("E7D8BE");
    static readonly (float at, Sfx sfx)[] ExpiredCues = { (ExpiredLayout.WorldStops, Sfx.CycleStop), (1.62f, Sfx.CycleShatter) };

    float expiredStart, expiredPressed = -1f, expiredSkipped = -9f, expiredHover = -1f, expiredTick;
    int expiredCycle, expiredLost, expiredCue, expiredDeaths;

    public int ExpiredCycle => expiredCycle;
    public int ExpiredLost => expiredLost;
    public ExpiredState ExpiredPhase => Panel != "death" ? ExpiredState.Hidden
        : ExpiredLayout.State(Time.unscaledTime - expiredStart, expiredPressed < 0 ? -1f : Time.unscaledTime - expiredPressed);
    // Пока итоги на экране или часы отматываются, локация не перезагружается.
    public bool ExpiredHolding => Panel == "death" && ExpiredPhase != ExpiredState.Loading;
    // Первые мгновения мир ещё движется: персонаж успевает упасть, пока всё темнеет.
    bool ExpiredWorldRuns => Panel == "death" && expiredPressed < 0 && Time.unscaledTime - expiredStart < ExpiredLayout.WorldStops;

    // Итоги фиксируются при открытии и не меняются, пока экран на месте.
    public void ExpiredOpen(int lost)
    {
        expiredCycle = S.Cycles + 1; // гибель не начинает новую ночь
        expiredDeaths = S.Deaths.Count;
        expiredLost = lost;
        expiredStart = Time.unscaledTime;
        expiredPressed = expiredHover = -1f;
        expiredSkipped = -9f;
        expiredCue = 0;
        expiredTick = expiredStart + 6f;
        notices.Clear();
        Open("death");
        Sounds.Play(Sfx.CycleEnd);
    }

    public void ExpiredSkip()
    {
        if (Panel != "death" || expiredPressed >= 0 || !ExpiredLayout.CanSkip(expiredDeaths, Time.unscaledTime - expiredStart)) return;
        expiredStart = Time.unscaledTime - ExpiredLayout.Ready;
        expiredSkipped = Time.unscaledTime;
        expiredCue = ExpiredCues.Length;
    }

    public void ExpiredRestart()
    {
        // Нажатие, пропустившее вступление, не должно заодно нажать кнопку.
        if (ExpiredPhase != ExpiredState.Waiting || Time.unscaledTime - expiredSkipped < 0.3f) return;
        expiredPressed = Time.unscaledTime;
        M.Sounds.Press();
        Sounds.Play(Sfx.CycleRewind);
    }

    // Локация перезагружена: игра проступает из темноты вместе с HUD.
    public void ExpiredReturn()
    {
        arriving = Time.unscaledTime;
        Close();
    }

    void UpdateExpired()
    {
        var now = Time.unscaledTime;
        if (expiredPressed < 0)
            while (expiredCue < ExpiredCues.Length && now - expiredStart >= ExpiredCues[expiredCue].at)
                Sounds.Play(ExpiredCues[expiredCue++].sfx);
        if (ExpiredPhase == ExpiredState.Entering)
        {
            if (Input.anyKeyDown) ExpiredSkip();
            return;
        }
        if (ExpiredPhase != ExpiredState.Waiting) return;
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) ExpiredRestart();
        if (now < expiredTick) return;
        expiredTick = now + Random.Range(4f, 8f);
        M.Sounds.Hover(); // редкий щелчок застывшего механизма
    }

    static Texture2D ExpiredArt(string name)
    {
        var key = "expired/" + name;
        if (!sprites.TryGetValue(key, out var t) || !t) sprites[key] = t = Resources.Load<Texture2D>("TimeExpired/" + name);
        return t;
    }

    static Matrix4x4 ExpiredTurn(Matrix4x4 frame, Vector2 pivot, float angle, float scale = 1f) =>
        frame * Matrix4x4.TRS(pivot, Quaternion.Euler(0, 0, angle), new Vector3(scale, scale, 1)) * Matrix4x4.Translate(-pivot);

    static void ExpiredHand(Matrix4x4 frame, string name, float angle, float alpha, float light = 1f)
    {
        if (alpha <= 0) return;
        var pivot = ExpiredLayout.Pivot;
        GUI.matrix = ExpiredTurn(frame, pivot, angle);
        Picture(ExpiredArt(name), new Rect(pivot.x - ExpiredLayout.HandWidth / 2, pivot.y - ExpiredLayout.HandHeight / 2, ExpiredLayout.HandWidth, ExpiredLayout.HandHeight), alpha, light);
        GUI.matrix = frame;
    }

    void DrawExpired()
    {
        var now = Time.unscaledTime;
        var t = now - expiredStart;
        var p = expiredPressed < 0 ? -1f : now - expiredPressed;
        float In(float from, float to) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, t));
        float Back(float from, float to) => p < 0 ? 0f : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, p));
        if (t < 0.4f)
        {
            var kept = GUI.color;
            GUI.color = new Color(1, 1, 1, 1f - t / 0.4f);
            Hud();
            GUI.color = kept;
        }
        var old = GUI.matrix;
        GUI.matrix = Matrix4x4.identity;
        var screen = new Rect(0, 0, Screen.width, Screen.height);
        Fill(screen, new Color(0, 0, 0, In(0f, ExpiredLayout.WorldStops)));
        var frame = Fit(ExpiredLayout.Frame(Screen.width, Screen.height));
        GUI.matrix = frame;

        var clock = 1f - Back(1.35f, 1.65f);
        DrawExpiredClock(frame, t, p, In, Back, clock);

        // Надписи и кнопка.
        var gone = 1f - Back(0f, 0.35f);
        const float x = ExpiredLayout.CentreX;
        Typeset(new Rect(x - 700, ExpiredLayout.TitleY - 80, 1400, 160), "Время истекло", 126, Ivory, In(1.9f, 2.15f) * gone);
        var drawn = In(2f, 2.3f);
        if (drawn > 0 && Event.current.type == EventType.Repaint)
        {
            var line = ExpiredLayout.Line;
            var kept = GUI.color;
            GUI.color = new Color(1, 1, 1, gone);
            GUI.DrawTextureWithTexCoords(new Rect(line.center.x - line.width * drawn / 2, line.y, line.width * drawn, line.height), ExpiredArt("line"), new Rect(0.5f - drawn / 2, 0, drawn, 1));
            GUI.color = kept;
        }
        Typeset(new Rect(x - 500, ExpiredLayout.CycleY - 40, 1000, 80), ExpiredLayout.Cycle(expiredCycle), 50, Ivory, In(2.1f, 2.35f) * gone);
        var counted = Mathf.RoundToInt(expiredLost * Mathf.InverseLerp(2.2f, 2.45f, t));
        Typeset(new Rect(x - 500, ExpiredLayout.LostY - 40, 1000, 80), ExpiredLayout.Lost(counted), 50, Ivory, In(2.2f, 2.45f) * gone);
        DrawExpiredButton(frame, t, p, In(2.3f, 2.5f) * (1f - Back(0.25f, 0.55f)));

        GUI.matrix = Matrix4x4.identity;
        Fill(screen, new Color(0, 0, 0, Back(1.35f, ExpiredLayout.Rewind))); // под этой темнотой перезагружается локация
        GUI.matrix = old;
    }

    void DrawExpiredClock(Matrix4x4 frame, float t, float p, System.Func<float, float, float> into, System.Func<float, float, float> back, float clock)
    {
        var pivot = ExpiredLayout.Pivot;
        var rewind = back(0.4f, 1.3f);
        var broken = into(1.62f, 1.85f) * (1f - back(0.55f, 1f));
        var whole = (1f - broken * broken) * clock;
        var light = 1f + 0.05f * Mathf.Sin(t * 1.3f) + 0.03f * Mathf.Sin(t * 3.7f) + 0.35f * rewind;

        Tinted(MenuArt("glow"), new Rect(pivot.x - 460, pivot.y - 460, 920, 920),
            new Color(1, 0.85f, 0.7f, ((0.05f + 0.012f * Mathf.Sin(t * 0.8f)) * into(0.9f, 1.8f) + 0.16f * rewind) * clock));

        // Бронзовая пыль: разлетается от обода при разрушении, потом медленно кружит, при перемотке втягивается назад.
        for (var i = 0; i < 40; i++)
        {
            float Chance(float seed) => Mathf.Repeat(Mathf.Sin(i * seed) * 43758.5453f, 1f);
            float a = Chance(12.9898f), b = Chance(78.233f), c = Chance(39.425f);
            var angle = a * 2f * Mathf.PI + t * (0.015f + c * 0.035f) * (i % 2 == 0 ? 1 : -1) + back(0.1f, 1.4f) * 2.2f;
            var flown = 1f - Mathf.Pow(1f - Mathf.InverseLerp(1.65f, 2.3f + c, t), 3);
            var radius = Mathf.Lerp(245f, 265f + b * b * 240f, flown) * (1f - 0.85f * back(0.1f, 1.3f));
            var at = pivot + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.85f) * radius + new Vector2(0, Mathf.Sin(t * 0.3f + i) * 6f);
            var size = 6f + c * c * 12f;
            var shine = into(1.62f, 1.7f) * (0.2f + 0.45f * b) * (0.65f + 0.35f * Mathf.Sin(t * (0.7f + a) + i * 3f)) * clock;
            Tinted(MenuArt("glow"), new Rect(at.x - size / 2, at.y - size / 2, size, size), new Color(1, 0.95f, 0.85f, shine));
        }

        // Сначала проступает обод, потом поле и цифры; в миг разрушения их сменяет разбитый циферблат.
        var face = ExpiredLayout.Clock;
        Picture(ExpiredArt("face"), face, into(0.92f, 1.12f) * whole, light);
        Picture(ExpiredArt("ring"), face, into(0.8f, 0.98f) * whole, light);
        Picture(ExpiredArt("numerals"), face, into(1.04f, 1.22f) * whole, light);
        Picture(ExpiredArt("broken"), face, broken * clock, light);

        var spread = into(1.55f, 1.8f);
        if (spread > 0)
        {
            var settle = 1f - 0.86f * into(1.8f, 2.4f) + 0.045f * Mathf.Sin(t * 2.1f) * into(2.4f, 2.6f);
            var glowing = (spread * settle + 0.5f * back(0f, 0.2f)) * (1f - back(0.4f, 1f)) * clock;
            var grown = Mathf.Lerp(0.15f, 1f, spread);
            Picture(ExpiredArt("cracks"), new Rect(pivot + (face.position - pivot) * grown, face.size * grown), glowing);
        }

        // Осколки отходят, застывают с лёгким покачиванием и при перемотке возвращаются на место.
        var apart = (1f - Mathf.Pow(1f - Mathf.InverseLerp(1.66f, 1.95f, t), 3)) * (1f - back(0.15f, 0.9f));
        var drift = into(1.95f, 2.6f) * (1f - back(0f, 0.4f));
        var seen = into(1.62f, 1.72f) * (1f - back(0.75f, 1f)) * clock;
        for (var i = 0; i < ExpiredLayout.Fragments.Length; i++)
        {
            var (rest, home) = ExpiredLayout.Fragments[i];
            rest.position += home * (1f - apart) + new Vector2(Mathf.Sin(t * 0.7f + i * 1.9f) * 2.5f, Mathf.Cos(t * 0.55f + i * 2.7f) * 4f) * drift;
            GUI.matrix = ExpiredTurn(frame, rest.center, Mathf.Sin(t * 0.4f + i * 2.2f) * (i == 0 ? 0.8f : i < 3 ? 2.5f : 14f) * drift);
            Picture(ExpiredArt("fragment" + i), rest, seen, light);
            GUI.matrix = frame;
        }

        // Стрелки: разгон на два оборота и резкая остановка; при перемотке идут назад всё быстрее.
        var spin = Mathf.InverseLerp(1.3f, 1.7f, t);
        var run = Mathf.InverseLerp(0.3f, 1.65f, p);
        var minute = ExpiredLayout.MinuteAngle - 720f * (1f - spin * spin) - 1440f * run * run;
        var hour = ExpiredLayout.HourAngle - 120f * (1f - spin * spin) - 240f * run * run;
        var hands = into(1.14f, 1.3f) * clock;
        for (var k = 3; k >= 1; k--) // следы движения во времени
        {
            if (spin > 0 && spin < 1) ExpiredHand(frame, "hand_minute", minute - k * 24f * spin, 0.34f / k * spin * hands);
            if (run > 0) ExpiredHand(frame, "hand_minute", minute + k * (8f + 24f * run), 0.34f / k * hands);
        }
        ExpiredHand(frame, "hand_minute", ExpiredLayout.EchoAngle + Mathf.Sin(t * 0.35f) * 1.2f,
            (0.27f + 0.05f * Mathf.Sin(t * 0.9f)) * into(1.7f, 2f) * (1f - back(0f, 0.3f)));
        var faded = Mathf.Max(Mathf.Lerp(1f, 0.3f, into(1.7f, 2f)), back(0.2f, 0.5f));
        ExpiredHand(frame, "hand_hour", hour, faded * hands, light);
        ExpiredHand(frame, "hand_minute", minute, hands, light);
        Picture(ExpiredArt("pin"), ExpiredLayout.Pin, hands, light);
    }

    void DrawExpiredButton(Matrix4x4 frame, float t, float p, float alpha)
    {
        var rect = ExpiredLayout.Button;
        var live = ExpiredPhase == ExpiredState.Waiting;
        var over = live && rect.Contains(Event.current.mousePosition);
        if (Event.current.type == EventType.Repaint)
        {
            if (over && expiredHover < 0) M.Sounds.Hover();
            expiredHover = !over ? -1f : expiredHover < 0 ? Time.unscaledTime : expiredHover;
        }
        var down = p >= 0 && p < 0.25f;
        var flash = p >= 0 ? 1f - Mathf.InverseLerp(0.1f, 0.5f, p) : 0f;
        GUI.matrix = ExpiredTurn(frame, rect.center, 0f, down ? 0.98f : 1f);
        Tinted(MenuArt("glow"), new Rect(rect.x - 130, rect.y - 70, rect.width + 260, rect.height + 140),
            new Color(1, 0.9f, 0.75f, alpha * (0.07f + 0.025f * Mathf.Sin(t * 1.7f) + (over ? 0.14f : 0f) + 0.45f * flash)));
        Picture(ExpiredArt("button"), ExpiredLayout.ButtonArt, alpha, down ? 0.85f : over ? 1.22f : 1f);
        var sweep = expiredHover < 0 ? 1f : (Time.unscaledTime - expiredHover) / 0.8f;
        if (over && sweep < 1f)
        {
            GUI.BeginGroup(rect);
            Tinted(MenuArt("glow"), new Rect(Mathf.Lerp(-180f, rect.width, sweep), -50, 180, rect.height + 100), new Color(1, 1, 1, 0.4f * alpha));
            GUI.EndGroup();
        }
        Typeset(new Rect(rect.x, ExpiredLayout.ButtonY - 35, rect.width, 70), "Вернуться к якорю", 47, over ? Color.Lerp(Ivory, Color.white, 0.5f) : Ivory, alpha);
        if (Hit(rect, live)) ExpiredRestart();
        GUI.matrix = frame;
    }
}

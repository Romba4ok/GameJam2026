using System.Collections.Generic;
using UnityEngine;

// Игровой HUD по image/hud.png: здоровье и энергия, текущая цель, способности, подсказка у предмета, фрагменты и барабан.
// Своей игровой логики здесь нет: всё читается из игрока, квестов, инвентаря и часов мира.
public partial class GameUI
{
    class HudSlot
    {
        public string icon, action, name, key, countdown = "";
        public bool open, enough, held;
        public float left, full, usedAt = -9f, deniedAt = -9f, readyAt = -9f, upgradedAt = -9f;
        public int level = -1, seconds = -1;
        public bool upgradePending;
    }

    // Порядок слева направо; средние три крупные: перемотка, остановка, эхо.
    const int SlotRestore = 0, SlotSlow = 1, SlotRewind = 2, SlotStop = 3, SlotEcho = 4, SlotSacrifice = 5, SlotShot = 6;
    readonly HudSlot[] hudSlots =
    {
        new HudSlot { icon = "icon_restore", action = "interact", name = "починить" },
        new HudSlot { icon = "icon_time_slow", action = "time_slow", name = "медленно" },
        new HudSlot { icon = "icon_rewind", action = "time_rewind", name = "назад" },
        new HudSlot { icon = "icon_time_stop", action = "time_stop", name = "стоп" },
        new HudSlot { icon = "icon_time_vision", action = "time_echo", name = "эхо" },
        new HudSlot { icon = "icon_sacrifice", action = "sacrifice", name = "жертва" },
        new HudSlot { icon = "icon_echo_shot", action = "echo_shot", name = "выстрел" },
    };

    static readonly Color HudBronze = Hex("C5A06D"), HudGold = Hex("FFC66D"), HudRed = Hex("D4504A"), HudBlue = Hex("8FD3DC");

    readonly Dictionary<string, GUIStyle> hudSliced = new Dictionary<string, GUIStyle>();
    readonly Dictionary<string, float> hudNoteHeights = new Dictionary<string, float>();
    readonly Dictionary<string, (KeyCode code, string name)> hudKeyNames = new Dictionary<string, (KeyCode, string)>();
    static readonly Dictionary<string, Texture2D> hudPictures = new Dictionary<string, Texture2D>(), hudIcons = new Dictionary<string, Texture2D>();
    Enemy aimed, hudTarget;
    float hudAlpha, hudRise = 0.5f, hudScale = 1f, hudW = 1600, hudH = 900;
    float healthShown = 100, healthGhost = 100, energyShown = 60, fragmentsShown, drumTurn, shotKick, promptAlpha, stopSince = -10, lastFrame;
    bool goalPending;
    float energyWas, spentAt = -9f, gainedAt = -9f, fragmentAt = -9f, goalAt = -9f, goalHeight = 42;
    int lastAmmo = 6, fragmentsWas = -1, restoredWas = -1, goalKey = -1, goalSize = 29, targetState = -1;
    int healthValue = -1, energyValue = -1, fragmentValue = -1, ammoValue = -1, cycleValue = -1;
    string healthText = "", energyText = "", fragmentText = "", ammoText = "", cycleText = "", targetText = "";
    string questName = "", goalText = "", goalIcon = "icon_quest_tower", oldGoalText = "", oldGoalIcon = "icon_quest_tower", promptText = "", promptSource = "", promptKey = "";
    bool wasStopped, promptFresh = true;
    Vector2 promptAt;
    float promptWidth;

    public float HudShown => hudAlpha;
    public string HudGoal => goalText;
    public string HudPrompt => promptAlpha > 0.5f ? promptText : "";

    void OnEnable() => GameEvents.AbilityUsed += HudUsed;
    void OnDisable() => GameEvents.AbilityUsed -= HudUsed;

    void HudUsed(string id)
    {
        if (id == "sacrifice") hudSlots[SlotSacrifice].usedAt = Time.unscaledTime;
        else if (id == "echo_shot") hudSlots[SlotShot].usedAt = Time.unscaledTime;
    }

    // Плавность считаем по кадрам, а не по вызовам OnGUI (их несколько за кадр).
    void Animate()
    {
        if (Event.current.type != EventType.Repaint) return;
        var now = Time.unscaledTime;
        var dt = Mathf.Clamp(now - lastFrame, 0, 0.1f);
        lastFrame = now;
        if (TimeController.Stopped && !wasStopped) stopSince = now;
        wasStopped = TimeController.Stopped;
        if (!Hero) return;
        var loading = !M.Playing || M.Busy;
        if (loading || Panel != "")
        {
            hudAlpha = 0; // под меню и окнами HUD не рисуется
            hudRise = loading ? 0.5f : 0.15f; // после загрузки появляется медленнее, чем после окна
        }
        else hudAlpha = Mathf.MoveTowards(hudAlpha, 1, dt / hudRise);

        var stats = M.Player.GetStats();
        healthShown = Mathf.MoveTowards(healthShown, stats.health, dt * 330f);
        healthGhost = healthGhost < healthShown ? healthShown : Mathf.MoveTowards(healthGhost, healthShown, dt * (now - Hero.LastHurt < 0.35f ? 0f : 40f));
        energyShown = Mathf.MoveTowards(energyShown, stats.energy, dt * Mathf.Max(60f, Mathf.Abs(stats.energy - energyShown) * 8f));
        if (stats.energy < energyWas - 0.5f) spentAt = now;
        else if (stats.energy > energyWas + 0.5f && !loading) gainedAt = now;
        energyWas = stats.energy;
        if (stats.ammo < lastAmmo) shotKick = 1f;
        lastAmmo = stats.ammo;
        shotKick = Mathf.MoveTowards(shotKick, 0, dt * 4f);
        drumTurn = Hero.Gun.Reloading ? drumTurn + dt * 480f : Mathf.MoveTowardsAngle(drumTurn, (GameplayConfig.Current.magazine - stats.ammo) * -60f, dt * 420f);

        var fragments = S.Inventory.Count("fragment");
        if (loading || fragmentsWas < 0) fragmentsShown = fragments;
        else if (fragments > fragmentsWas)
        {
            fragmentAt = now;
            Sounds.Play(Sfx.Mystic);
        }
        fragmentsWas = loading ? -1 : fragments;
        fragmentsShown = Mathf.MoveTowards(fragmentsShown, fragments, dt * Mathf.Max(6f, Mathf.Abs(fragments - fragmentsShown) * 4f));
        Cache(ref healthValue, ref healthText, Mathf.RoundToInt(stats.health));
        Cache(ref energyValue, ref energyText, Mathf.RoundToInt(stats.energy));
        Cache(ref fragmentValue, ref fragmentText, Mathf.RoundToInt(fragmentsShown));
        var ammo = Hero.Gun.Reloading ? -2 : stats.ammo * 1000 + stats.reserveAmmo;
        if (ammo != ammoValue)
        {
            ammoValue = ammo;
            ammoText = Hero.Gun.Reloading ? "…" : $"{stats.ammo} / {stats.reserveAmmo}";
        }
        if (S.Cycles != cycleValue)
        {
            cycleValue = S.Cycles;
            cycleText = "Цикл " + (S.Cycles + 1);
        }

        HudGoalState(loading);
        // Новую цель показываем, когда окно закрыто: иначе галочку никто не увидит.
        if (goalPending)
        {
            if (Panel == "" && !loading) goalPending = false;
            else goalAt = Time.unscaledTime;
        }
        HudAbilityState(stats, loading);
        HudPromptState(dt);
    }

    // Название клавиши действия: строка собирается заново только после переназначения.
    string HudKey(string action)
    {
        var code = Controls.Map[action];
        if (!hudKeyNames.TryGetValue(action, out var kept) || kept.code != code) hudKeyNames[action] = kept = (code, MenuLayout.KeyName(code));
        return kept.name;
    }

    static void Cache(ref int kept, ref string text, int value)
    {
        if (kept == value) return;
        kept = value;
        text = value.ToString();
    }

    void HudGoalState(bool loading)
    {
        if (loading)
        {
            goalKey = -1;
            return;
        }
        var key = S.Flags.Count * 4096 + S.Quests.Completed.Count * 2 + (M.InArena ? 1 : 0);
        if (key == goalKey) return;
        var known = goalKey >= 0;
        goalKey = key;
        var quest = M.InArena ? null : S.Quests.Current();
        var stage = quest != null ? Quests.Stage(quest, S.Flags) : 0;
        var step = quest != null && stage < quest.stages.Length ? quest.stages[stage] : null;
        questName = M.InArena ? "Тестовая арена" : quest != null ? quest.name : "";
        var goal = M.InArena ? "F10: другие арены и переход в игру" : step != null ? step[1] : "Все дела закрыты";
        if (goal == goalText) return;
        oldGoalText = known ? goalText : "";
        oldGoalIcon = goalIcon;
        goalText = goal;
        goalIcon = HudLayout.ObjectiveIcon(step?[0]);
        goalAt = known ? Time.unscaledTime : -9f;
        goalPending = known;
        if (known) Sounds.Play(Sfx.Paper);
        // Короткая цель — крупно в одну строку, длинная — мельче и с переносом.
        var content = new GUIContent(goal);
        goalSize = Serif(29, TextAnchor.MiddleCenter).CalcSize(content).x <= 278 ? 29 : 23;
        goalHeight = Mathf.Max(42, Serif(goalSize, TextAnchor.MiddleCenter, true).CalcHeight(content, 278));
    }

    void HudAbilityState(PlayerStats stats, bool loading)
    {
        var c = GameplayConfig.Current;
        var player = M.Player;
        var now = Time.unscaledTime;
        if (S.Restored.Count > restoredWas && restoredWas >= 0 && !loading) hudSlots[SlotRestore].usedAt = now;
        restoredWas = S.Restored.Count;
        for (var i = 0; i < hudSlots.Length; i++)
        {
            var slot = hudSlots[i];
            slot.key = HudKey(slot.action);
            var code = Controls.Map[slot.action];
            slot.open = i == SlotShot ? Hero.HasUpgrade("echo_shot_1") : i == SlotSacrifice || player.HasAbility(i == SlotRestore ? "unlock_restore" : i == SlotSlow ? "unlock_slow" : i == SlotRewind ? "unlock_rewind" : i == SlotStop ? "unlock_stop" : "unlock_echo");
            var cost = i == SlotRestore ? Director.RestoreCost : i == SlotSlow ? c.slowCost : i == SlotRewind ? c.rewindCost : i == SlotStop ? c.stopCost : i == SlotEcho ? GameState.EchoCost : i == SlotShot ? c.echoShotCost : 0f;
            slot.enough = i == SlotSacrifice ? stats.health > c.sacrificeHealth : stats.energy + 0.01f >= player.Cost(cost);

            var left = i == SlotStop ? TimeController.StopLeft : i == SlotSlow ? TimeController.SlowLeft : 0f;
            if (left > 0) slot.full = Mathf.Max(left, slot.full);
            else
            {
                if (slot.left > 0 && !loading) slot.readyAt = now; // эффект кончился: способность снова готова
                slot.full = 0;
            }
            slot.left = left;
            var seconds = Mathf.CeilToInt(left);
            if (seconds != slot.seconds)
            {
                slot.seconds = seconds;
                slot.countdown = seconds + " с";
            }
            if (i == SlotRewind) slot.usedAt = Hero.LastRewind;
            if (i == SlotEcho && EchoActive) slot.usedAt = echoUntil - 6f;

            slot.held = hudAlpha > 0 && Input.GetKey(code);
            var attempt = i != SlotRestore || (M.Focus && M.Focus.kind == Interactable.Kind.Restore);
            if (hudAlpha > 0 && attempt && slot.open && !slot.enough && slot.left <= 0 && Input.GetKeyDown(code)) slot.deniedAt = now;

            // Открытие и улучшение способности: блик, когда игрок снова видит HUD.
            var level = (slot.open ? 1 : 0) + (Hero.HasUpgrade("efficiency_1") && i != SlotSacrifice ? 1 : 0);
            if (i == SlotStop) level += (Hero.HasUpgrade("stop_duration_1") ? 1 : 0) + (Hero.HasUpgrade("stop_duration_2") ? 1 : 0);
            if (i == SlotRewind) level += (Hero.HasUpgrade("rewind_depth_1") ? 1 : 0) + (Hero.HasUpgrade("rewind_depth_2") ? 1 : 0);
            if (i == SlotSacrifice && Hero.HasUpgrade("sacrifice_1")) level++;
            if (loading) slot.level = -1;
            else
            {
                if (slot.level >= 0 && level > slot.level) slot.upgradePending = true;
                slot.level = level;
            }
            if (slot.upgradePending && hudAlpha >= 0.99f)
            {
                slot.upgradePending = false;
                slot.upgradedAt = now;
                M.Sounds.Press();
            }
        }
    }

    void HudPromptState(float dt)
    {
        var focus = Panel == "" ? M.Focus : null;
        if (focus)
        {
            var key = HudKey(focus.kind == Interactable.Kind.Echo ? "time_echo" : "interact");
            if (focus.prompt != promptSource || key != promptKey)
            {
                promptSource = focus.prompt;
                promptKey = key;
                promptText = "[" + key + "] " + focus.prompt;
                promptWidth = Serif(27, TextAnchor.MiddleCenter).CalcSize(new GUIContent(focus.prompt)).x + 116;
                promptFresh = true;
            }
            // Табличка стоит над предметом, но не залезает на панели по краям.
            var at = new Vector2(hudW / 2, hudH - 290);
            var screen = Hero.View.Lens.WorldToScreenPoint(focus.Point);
            if (screen.z > 0) at = new Vector2(screen.x / hudScale, (Screen.height - screen.y) / hudScale - 72);
            at.x = Mathf.Clamp(at.x, promptWidth / 2 + 30, hudW - promptWidth / 2 - 30);
            at.y = Mathf.Clamp(at.y, 215, hudH - 285);
            promptAt = promptFresh || promptAlpha <= 0 ? at : Vector2.Lerp(promptAt, at, 1f - Mathf.Exp(-14f * dt));
            promptFresh = false;
        }
        else promptFresh = true;
        promptAlpha = Mathf.MoveTowards(promptAlpha, focus ? 1 : 0, dt / 0.17f);
    }

    // ---------- рисование ----------

    static Texture2D HudArt(string name) => HudLoad(hudPictures, "Hud/", name);

    static Texture2D HudIcon(string name) => HudLoad(hudIcons, "Hud/Icons/", name);

    static Texture2D HudLoad(Dictionary<string, Texture2D> kept, string folder, string name)
    {
        if (!kept.TryGetValue(name, out var t) || !t) kept[name] = t = Resources.Load<Texture2D>(folder + name);
        return t;
    }

    static Rect Around(float x, float y, float width, float height = 0) => new Rect(x - width / 2, y - (height > 0 ? height : width) / 2, width, height > 0 ? height : width);

    // Рамки нарисованы вдвое крупнее разметки, поэтому растягиваются в половинном масштабе.
    void HudNine(string name, Rect rect, float alpha = 1f)
    {
        if (!hudSliced.TryGetValue(name, out var style))
        {
            var border = name == "frame_keycap" || name == "frame_bar" ? 20 : 28;
            style = hudSliced[name] = new GUIStyle { border = new RectOffset(border, border, name == "frame_bar" ? 18 : border, name == "frame_bar" ? 18 : border) };
        }
        if (!style.normal.background) style.normal.background = HudArt(name);
        var old = GUI.matrix;
        GUI.matrix = old * Matrix4x4.Scale(new Vector3(0.5f, 0.5f, 1));
        Stamp(style, new Rect(rect.x * 2, rect.y * 2, rect.width * 2, rect.height * 2), alpha);
        GUI.matrix = old;
    }

    void HudWords(Rect rect, string content, int size, Color color, float alpha = 1f, TextAnchor anchor = TextAnchor.MiddleCenter, bool wrap = false)
    {
        Typeset(new Rect(rect.x + 1.5f, rect.y + 2f, rect.width, rect.height), content, size, Color.black, alpha * 0.85f, false, anchor, wrap);
        Typeset(rect, content, size, color, alpha, false, anchor, wrap);
    }

    static void HudGlow(Vector2 centre, float size, Color color, float alpha) =>
        Tinted(HudArt("glow_gold"), Around(centre.x, centre.y, size), new Color(color.r, color.g, color.b, alpha));

    // Доля полоски: заполнение обрезается, а не сжимается.
    static void HudBar(string fill, Rect rect, float part, Color tint)
    {
        part = Mathf.Clamp01(part);
        var texture = HudArt(fill);
        if (part <= 0 || !texture) return;
        var old = GUI.color;
        GUI.color = tint * new Color(1, 1, 1, old.a);
        GUI.DrawTextureWithTexCoords(new Rect(rect.x, rect.y, rect.width * part, rect.height), texture, new Rect(0, 0, part, 1));
        GUI.color = old;
    }

    static void HudSparks(Vector2 centre, float age, float radius)
    {
        if (age < 0 || age > 0.9f) return;
        for (var i = 0; i < 7; i++)
        {
            var angle = i * 0.9f + 0.4f;
            var far = radius * (0.35f + age * (0.9f + i % 3 * 0.25f));
            var at = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * far + Vector2.down * age * 14f;
            Picture(HudArt("ornament_diamond"), Around(at.x, at.y, 9 - i % 3 * 2), 1f - age / 0.9f, 1.4f);
        }
    }

    void Hud()
    {
        if (Event.current.type != EventType.Repaint || !Hero || hudAlpha <= 0) return;
        var stats = M.Player.GetStats();
        var screen = GUI.matrix;
        var old = GUI.color;
        HudBegin();
        GUI.color = new Color(1, 1, 1, hudAlpha);
        HudVitals(stats);
        HudObjective();
        HudAbilities();
        if (Hero.Armed) HudAmmo(stats);
        HudWeapon();
        HudFragments();
        HudKeys();
        HudControlList();
        HudTargetBar();
        HudPromptBox();
        GUI.matrix = screen;
        Crosshair();
        GUI.color = old;
    }

    void HudBegin()
    {
        hudScale = HudLayout.Scale(Screen.width, Screen.height);
        hudW = Screen.width / hudScale;
        hudH = Screen.height / hudScale;
        GUI.matrix = Matrix4x4.Scale(new Vector3(hudScale, hudScale, 1));
    }

    void HudVitals(PlayerStats stats)
    {
        var now = Time.unscaledTime;
        var health = stats.health / Mathf.Max(1, stats.maxHealth);
        var hurt = Mathf.Clamp01(1f - (now - Hero.LastHurt) / 0.5f);
        var critical = health > 0 && health < 0.3f ? 0.5f + 0.5f * Mathf.Sin(now * 5f) : 0f;
        var spent = Mathf.Clamp01(1f - (now - spentAt) / 0.7f);
        var gained = Mathf.Clamp01(1f - (now - gainedAt) / 0.9f);
        Tinted(HudArt("backdrop"), new Rect(-70, -40, 620, 250), new Color(1, 1, 1, 0.55f));

        var bar = new Rect(80, 54, 391, 26);
        HudNine("frame_bar", bar);
        var inner = new Rect(103, bar.y + 4.5f, 362, 17);
        var max = Mathf.Max(1, stats.maxHealth);
        HudBar("fill_health", inner, healthGhost / max, new Color(1f, 0.85f, 0.6f, 0.6f));
        HudBar("fill_health", inner, healthShown / max, Color.Lerp(Color.white, new Color(1.5f, 1.2f, 1.1f), hurt));
        HudWords(new Rect(111, 19, 250, 32), "Здоровье", 29, Cream, 1f, TextAnchor.MiddleLeft);
        HudWords(new Rect(365, 24, 100, 28), healthText, 21, HudBronze, 0.9f, TextAnchor.MiddleRight);

        bar.y = 129;
        HudNine("frame_bar", bar);
        inner.y = bar.y + 4.5f;
        HudBar("fill_energy", inner, energyShown / Mathf.Max(1, stats.maxEnergy), Color.Lerp(Color.white, new Color(1.35f, 1.35f, 1.25f), gained));
        HudWords(new Rect(111, 94, 250, 32), "Энергия времени", 29, Cream, 1f, TextAnchor.MiddleLeft);
        HudWords(new Rect(365, 99, 100, 28), energyText, 21, HudBronze, 0.9f, TextAnchor.MiddleRight);
        HudWords(new Rect(111, 156, 200, 26), cycleText, 19, HudBronze, 0.75f, TextAnchor.MiddleLeft);

        var heart = new Vector2(60, 53);
        if (hurt > 0 || critical > 0) HudGlow(heart, 130, HudRed, Mathf.Max(hurt, critical * 0.8f));
        var beat = 1f + 0.1f * Mathf.Sin(hurt * Mathf.PI) + 0.06f * critical;
        Picture(HudArt("frame_circle_bronze"), Around(heart.x, heart.y, 68 * beat), 1f);
        Picture(HudIcon("icon_health"), Around(heart.x, heart.y + 1, 37 * beat), 1f);
        if (hurt > 0) Tinted(HudIcon("icon_health"), Around(heart.x, heart.y + 1, 37 * beat), new Color(1f, 0.3f, 0.25f, hurt * 0.85f));

        var glass = new Vector2(60, 129);
        if (gained > 0) HudGlow(glass, 130, HudBlue, gained * 0.85f);
        if (spent > 0) HudGlow(glass, 110, HudGold, spent * 0.55f);
        Picture(HudArt("frame_circle_bronze"), Around(glass.x, glass.y, 68), 1f);
        Picture(HudIcon("icon_time_energy"), Around(glass.x, glass.y, 40), 1f, 1f + spent * 0.35f);
        if (spent <= 0) return;
        var angle = (1f - spent) * Mathf.PI * 2f; // блик обегает рамку
        HudGlow(glass + new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * 30f, 30, HudGold, Mathf.Sin(spent * Mathf.PI));
    }

    void HudObjective()
    {
        var area = HudLayout.Objective(hudW);
        var middle = hudW - 195;
        var since = Time.unscaledTime - goalAt;
        const float done = 1.6f; // выполненная цель держится с галочкой
        var leaving = since < done && oldGoalText != "";
        var alpha = leaving ? Mathf.Clamp01((done - since) / 0.18f) : Mathf.Clamp01((since - done) / 0.25f + (oldGoalText == "" ? 1f : 0f));
        var bottom = 71 + goalHeight + 9;
        Tinted(HudArt("backdrop"), new Rect(area.x - 95, -55, area.width + 190, bottom + 130), new Color(1, 1, 1, 0.85f));
        HudWords(new Rect(area.x, 13, area.width - 20, 40), "Текущая цель", 31, Cream);
        HudRule(middle, 62);

        var shown = leaving ? oldGoalText : goalText;
        var text = new Rect(hudW - 303, 71, 278, goalHeight);
        HudWords(text, shown, goalSize, Cream, alpha, TextAnchor.MiddleCenter, true);
        Picture(HudIcon(leaving ? oldGoalIcon : goalIcon), Around(hudW - 340, 71 + goalHeight / 2, 44), alpha);
        HudRule(middle, bottom);
        if (leaving) HudWords(new Rect(hudW - 36, 71, 32, goalHeight), "✓", 36, HudGold, alpha);
        if (questName != "") HudWords(new Rect(area.x - 30, bottom + 11, area.width + 40, 24), questName, 18, HudBronze, 0.75f * alpha);
        if (since < 1.1f) HudGlow(new Vector2(middle - 170 + Mathf.Clamp01(since / 0.9f) * 340f, 62), 70, HudGold, Mathf.Sin(Mathf.Clamp01(since / 1.1f) * Mathf.PI));
    }

    static void HudRule(float middle, float y)
    {
        Picture(HudArt("ornament_line"), new Rect(middle - 175, y - 3, 350, 6), 1f);
        Picture(HudArt("ornament_diamond"), Around(middle, y, 17), 1f);
    }

    void HudAbilities()
    {
        var y = hudH - 113;
        var middle = hudW / 2;
        Picture(HudArt("ornament_line"), new Rect(middle - 445, y - 3, 890, 6), 0.95f);
        Picture(HudArt("ornament_diamond"), Around(middle - 82, y, 19), 1f);
        Picture(HudArt("ornament_diamond"), Around(middle + 82, y, 19), 1f);
        for (var i = 0; i < hudSlots.Length; i++)
        {
            var slot = hudSlots[i];
            var x = middle + HudLayout.SlotOffset(i);
            var now = Time.unscaledTime;
            var denied = Mathf.Clamp01(1f - (now - slot.deniedAt) / 0.4f);
            x += Mathf.Sin(denied * 28f) * 4f * denied;
            var main = i >= SlotRewind && i <= SlotEcho;
            if (i == SlotStop) HudStop(slot, new Vector2(x, y));
            else HudSquare(i, slot, new Vector2(x, y), main);
            if (denied > 0) HudGlow(new Vector2(x, y), main ? 150 : 105, HudRed, denied * 0.75f);

            var cap = Around(x, hudH - (main ? 53 : 62), main ? 48 : 40, main ? 37 : 31);
            if (slot.held && slot.open) HudGlow(cap.center, 80, HudGold, 0.7f);
            HudNine("frame_keycap", cap, slot.open ? 1f : 0.65f);
            HudWords(new Rect(cap.x - 20, cap.y - 2, cap.width + 40, cap.height), slot.key, main ? 27 : 22, slot.held && slot.open ? Color.white : Cream, !slot.open ? 0.4f : slot.enough ? 1f : 0.55f);
            HudWords(Around(x, hudH - (main ? 20 : 33), 100, 20), slot.name, 16, HudBronze, slot.open ? 0.95f : 0.45f);

            var upgraded = now - slot.upgradedAt;
            if (upgraded < 0.9f) HudGlow(new Vector2(x, y), main ? 170 : 120, HudGold, 1f - upgraded / 0.9f);
            HudSparks(new Vector2(x, y), upgraded, main ? 62 : 46);
        }
    }

    static Color HudTint(HudSlot slot) => !slot.open ? new Color(0.36f, 0.33f, 0.3f, 1f) : slot.left > 0 || slot.enough ? Color.white : new Color(0.55f, 0.52f, 0.5f, 0.8f);

    void HudLock(HudSlot slot, Vector2 centre, float offset)
    {
        if (!slot.open) Picture(HudIcon("icon_locked"), Around(centre.x + offset, centre.y + offset * 0.8f, 27), 1f, 0.85f);
    }

    void HudSquare(int index, HudSlot slot, Vector2 centre, bool main)
    {
        var now = Time.unscaledTime;
        var age = now - slot.usedAt;
        var length = index == SlotRewind ? 0.45f : index == SlotEcho ? 6f : 0.6f;
        var used = age >= 0 && age < length ? 1f - age / length : 0f;
        if (index == SlotEcho && !EchoActive) used = 0;
        var active = slot.left > 0 ? 1f : used > 0 ? (index == SlotEcho ? 0.8f : used) : 0f;
        var frame = main ? Around(centre.x, centre.y, 102, 95) : Around(centre.x, centre.y, 71, 65);
        if (active > 0)
        {
            var pad = frame.width * 30f / 204f;
            Picture(HudArt("frame_square_glow"), new Rect(frame.x - pad, frame.y - pad * 1.02f, frame.width + pad * 2, frame.height + pad * 2.04f), active);
        }
        HudNine("frame_square_bronze", frame, slot.open ? 1f : 0.85f);

        var size = main ? (index == SlotEcho ? 80f : 63f) : 45f;
        var icon = HudIcon(slot.icon);
        var rect = Around(centre.x, centre.y, size);
        if (index == SlotRewind && used > 0)
        {
            // Стрелки уходят влево, за ними тянется эхо.
            var push = Mathf.Sin(used * Mathf.PI) * 13f;
            for (var k = 2; k > 0; k--) Picture(icon, new Rect(rect.x - push + k * 12f * used, rect.y, rect.width, rect.height), 0.3f * used / k);
            rect.x -= push;
        }
        if (index == SlotEcho && used > 0)
        {
            if (age < 0.7f) Sprite("wave", Around(centre.x, centre.y, 50 + age * 190f), new Color(1f, 0.78f, 0.42f, (1f - age / 0.7f) * 0.8f));
            HudGlow(centre, 55, HudGold, 0.55f + 0.2f * Mathf.Sin(now * 6f));
            Picture(icon, Around(centre.x, centre.y, size * 1.14f), 0.25f);
        }
        Tinted(icon, rect, HudTint(slot));
        if (slot.left > 0)
        {
            var part = slot.full > 0 ? slot.left / slot.full : 0;
            HudBar("fill_energy", new Rect(frame.x + 9, frame.yMax - 10, frame.width - 18, 4), part, new Color(1.6f, 1.6f, 1.5f, 1f));
            HudWords(Around(centre.x, frame.y - 14, 90, 24), slot.countdown, 22, HudGold);
        }
        HudLock(slot, centre, main ? 28 : 18);
    }

    // Круг остановки времени: пока она идёт, дуга убывает вместе с настоящим остатком.
    void HudStop(HudSlot slot, Vector2 centre)
    {
        var now = Time.unscaledTime;
        var ready = Mathf.Clamp01(1f - (now - slot.readyAt) / 0.7f);
        if (slot.left > 0) HudGlow(centre, 175, HudGold, 0.28f);
        Picture(HudArt("dial_stop"), Around(centre.x, centre.y, 112), 1f);
        var ring = slot.left > 0 && slot.full > 0 ? slot.left / slot.full : ready > 0 && slot.enough ? 1f : 0f;
        if (ring > 0 && HudArt("ring"))
        {
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, old.a * (slot.left > 0 ? 1f : ready));
            GUI.DrawTextureWithTexCoords(Around(centre.x, centre.y, 132), HudArt("ring"), HudLayout.RingCoords(HudLayout.RingFrame(ring)));
            GUI.color = old;
            var angle = (slot.left > 0 ? ring : now % 1f) * Mathf.PI * 2f;
            HudGlow(centre + new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * 54f, 30, HudGold, slot.left > 0 ? 0.6f : ready);
        }
        var counting = slot.left > 0;
        Tinted(HudIcon(slot.icon), Around(centre.x, centre.y - (counting ? 13 : 0), counting ? 40 : 50), counting ? new Color(0.62f, 0.62f, 0.6f, 1f) : HudTint(slot));
        if (counting) HudWords(Around(centre.x, centre.y + 21, 90, 30), slot.countdown, 27, Cream);
        HudLock(slot, centre, 30);
    }

    // Что сейчас в руке и какой клавишей сменить.
    void HudWeapon()
    {
        var panel = HudLayout.Ammo(hudW, hudH);
        var cap = new Rect(panel.x, panel.y - 74, 36, 30);
        HudNine("frame_keycap", cap);
        HudWords(new Rect(cap.x - 10, cap.y - 2, cap.width + 20, cap.height), HudKey("swap_weapon"), 21, Cream);
        HudWords(new Rect(cap.xMax + 8, cap.y - 1, panel.width - 44, cap.height), Hero.Gunning ? "● револьвер  ○ трость" : "○ револьвер  ● трость", 18, Cream, 1f, TextAnchor.MiddleLeft);
    }

    static readonly (string action, string hint)[] HudControls =
    {
        ("attack", "выстрел / удар"), ("aim", "прицел"), ("reload", "перезарядка"), ("swap_weapon", "сменить оружие"),
        ("interact", "действие"), ("sprint", "бег"), ("dodge", "рывок на ходу"),
    };

    void HudControlList()
    {
        var area = HudLayout.Keys(hudH);
        var row = area.height / HudControls.Length;
        for (var i = 0; i < HudControls.Length; i++)
        {
            var cap = new Rect(area.x, area.y + i * row + 2, 62, row - 4);
            HudNine("frame_keycap", cap, 0.8f);
            HudWords(new Rect(cap.x, cap.y - 2, cap.width, cap.height), HudKey(HudControls[i].action), 17, Cream, 0.9f);
            HudWords(new Rect(cap.xMax + 8, cap.y - 1, area.width - 70, cap.height), HudControls[i].hint, 17, HudBronze, 0.85f, TextAnchor.MiddleLeft);
        }
    }

    void HudAmmo(PlayerStats stats)
    {
        var panel = HudLayout.Ammo(hudW, hudH);
        HudNine("frame_interaction", panel);
        var kick = shotKick * shotKick;
        var centre = new Vector2(panel.x + 55 + kick * 5f, panel.center.y + kick * 4f);
        var drum = Around(centre.x, centre.y, 88);
        var tint = Hero.AmmoMode == BulletKind.Normal ? Color.white : Hero.AmmoMode == BulletKind.Slow ? new Color(0.62f, 0.9f, 1f) : new Color(0.82f, 0.68f, 1f);
        var matrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(drumTurn, centre * hudScale);
        Picture(HudArt("drum"), drum, 1f);
        var magazine = GameplayConfig.Current.magazine;
        for (var i = magazine - stats.ammo; i < magazine; i++)
        {
            var angle = (i * 60f - 90f) * Mathf.Deg2Rad;
            Tinted(HudArt("drum_round"), Around(centre.x + Mathf.Cos(angle) * 25.7f, centre.y + Mathf.Sin(angle) * 25.7f, 18), tint);
        }
        GUI.matrix = matrix;
        if (kick > 0.05f) HudGlow(centre, 130, HudGold, kick * 0.8f);

        var text = new Rect(panel.x + 100, panel.y + 15, panel.width - 108, 44);
        HudWords(text, ammoText, 33, Cream);
        var mode = Hero.Gun.Reloading ? "перезарядка" : Hero.AmmoMode == BulletKind.Normal ? "обычные" : Hero.AmmoMode == BulletKind.Slow ? "замедляющие" : "замораживающие";
        HudWords(new Rect(text.x - 6, panel.y + 61, text.width + 12, 28), mode, mode.Length > 11 ? 16 : 19, Hero.Gun.Reloading ? HudBronze : Color.Lerp(HudBronze, tint, Hero.AmmoMode == BulletKind.Normal ? 0f : 1f));
        if (!Hero.HasUpgrade("temporal_bullet_1")) return;
        var cap = new Rect(panel.x, panel.y - 36, 36, 30);
        HudNine("frame_keycap", cap);
        HudWords(new Rect(cap.x - 10, cap.y - 2, cap.width + 20, cap.height), HudKey("temporal_ammo"), 21, Cream);
        Tinted(HudIcon("icon_revolver_ammo"), new Rect(cap.xMax + 6, cap.y - 1, 32, 32), tint);
    }

    void HudFragments()
    {
        var panel = HudLayout.Fragments(hudW, hudH);
        HudNine("frame_interaction", panel);
        var age = Time.unscaledTime - fragmentAt;
        var flash = Mathf.Clamp01(1f - age / 0.5f);
        var crystal = new Vector2(panel.x + 36, panel.center.y);
        HudGlow(crystal, 62 + flash * 50, HudGold, 0.22f + flash * 0.75f);
        Picture(HudIcon("icon_time_fragment"), Around(crystal.x, crystal.y, 49 * (1f + 0.15f * Mathf.Sin(flash * Mathf.PI))), 1f, 1f + flash * 0.3f);
        HudWords(new Rect(panel.x + 62, panel.y, panel.width - 70, panel.height - 3), fragmentText, 37, Color.Lerp(Cream, HudGold, flash));
        HudSparks(crystal, age, 34);
    }

    static readonly (string action, string hint)[] HudShortcuts = { ("inventory", "вещи"), ("journal", "журнал"), ("quest_log", "дела") };

    void HudKeys()
    {
        var area = HudLayout.Hints(hudH);
        var x = area.x;
        for (var i = 0; i < HudShortcuts.Length; i++)
        {
            var key = HudKey(HudShortcuts[i].action);
            var cap = new Rect(x, area.y + 3, key.Length > 1 ? 46 : 31, 30);
            HudNine("frame_keycap", cap, 0.85f);
            HudWords(new Rect(cap.x, cap.y - 2, cap.width, cap.height), key, 19, Cream, 0.9f);
            HudWords(new Rect(cap.xMax + 6, cap.y - 1, 70, cap.height), HudShortcuts[i].hint, 18, HudBronze, 0.8f, TextAnchor.MiddleLeft);
            x = cap.xMax + (HudShortcuts[i].hint.Length > 4 ? 78 : 62);
        }
    }

    // Босс или враг под прицелом: имя и здоровье сверху по центру.
    void HudTargetBar()
    {
        var boss = Doppelganger.Active;
        var target = boss && !boss.IsDead ? boss : aimed && !aimed.IsDead ? aimed : null;
        if (!target) return;
        var isBoss = target == boss;
        var state = isBoss ? boss.Destroyed : 0;
        if (target != hudTarget || state != targetState)
        {
            hudTarget = target;
            targetState = state;
            targetText = isBoss ? target.Title + $" — временные якоря: {3 - boss.Destroyed} из 3" : target.Title;
        }
        var width = isBoss ? 500f : 300f;
        var part = isBoss ? (3 - boss.Destroyed) / 3f : target.Health / target.MaxHealth;
        Tinted(HudArt("backdrop"), Around(hudW / 2, 45, width + 180, 110), new Color(1, 1, 1, 0.8f));
        HudWords(Around(hudW / 2, 28, width, 28), targetText, targetText.Length > 34 ? 19 : 24, Cream);
        var bar = Around(hudW / 2, 60, width + 24, 24);
        HudNine("frame_bar", bar);
        HudBar("fill_health", new Rect(bar.x + 9, bar.y + 4, bar.width - 18, 16), part, Color.white);
    }

    void HudPromptBox()
    {
        if (promptAlpha <= 0.01f) return;
        var box = new Rect(promptAt.x - promptWidth / 2, promptAt.y - 24 + (1 - promptAlpha) * 8f, promptWidth, 48);
        for (var k = 3; k > 0; k--) Fill(new Rect(box.x - k * 2 + 4, box.y - k + 5, box.width + k * 4 - 8, box.height + k * 2 - 6), new Color(0, 0, 0, 0.09f * promptAlpha));
        HudNine("frame_interaction", box, promptAlpha);
        // Клавиша в своей рамке, рядом действие; ромбы сверху и снизу, как в макете.
        var cap = new Rect(box.x + 16, box.y + 8, 38, 32);
        HudNine("frame_keycap", cap, promptAlpha);
        HudWords(cap, promptKey, promptKey.Length > 2 ? 15 : 21, Cream, promptAlpha);
        HudWords(new Rect(cap.xMax + 8, box.y - 2, box.xMax - cap.xMax - 20, box.height), promptSource, 27, Cream, promptAlpha);
        foreach (var y in new[] { box.y, box.yMax }) Picture(HudArt("ornament_diamond"), Around(box.center.x, y, 18), promptAlpha);
    }

    // Уведомления и обучающие подсказки: под панелью цели, поверх игры и небольших окон.
    void DrawNotices()
    {
        notices.RemoveAll(n => n.until < Time.unscaledTime);
        if (notices.Count == 0 || Event.current.type != EventType.Repaint) return;
        var old = GUI.matrix;
        HudBegin();
        var y = Panel == "" ? Mathf.Max(190f, 71 + goalHeight + 52) : 190f;
        foreach (var (text, until) in notices)
        {
            var age = 5f - (until - Time.unscaledTime);
            var alpha = Mathf.Clamp01(age / 0.25f) * Mathf.Clamp01((until - Time.unscaledTime) / 0.6f);
            if (!hudNoteHeights.TryGetValue(text, out var height))
                hudNoteHeights[text] = height = Mathf.Max(50, Serif(21, TextAnchor.MiddleCenter, true).CalcHeight(new GUIContent(text), 308) + 22);
            var box = new Rect(hudW - 362 + (1 - Mathf.Clamp01(age / 0.3f)) * 44f, y, 340, height);
            HudNine("frame_interaction", box, alpha);
            HudWords(new Rect(box.x + 16, box.y - 1, 308, height), text, 21, Cream, alpha, TextAnchor.MiddleCenter, true);
            y += height + 7;
        }
        GUI.matrix = old;
    }
}

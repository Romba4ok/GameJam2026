using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

// Куда идти и когда жать: метка текущей цели (на экране или стрелкой у края) и циферблат шестерни с просветом.
public partial class GameUI
{
    static readonly string[] Routes = { "Office:London", "London:Clockmaker", "London:Asylum", "Asylum:Archive", "Archive:Cathedral" };

    public Vector3? GuideAt { get; private set; }
    static Texture2D arrow;

    // Где выполняется этап: локация и имя объекта (или id врага). Пустое имя — достаточно прийти в локацию.
    (string location, string name) Goal(string flag)
    {
        switch (flag)
        {
            case "letter_read": case "watch_taken": case "revolver_taken": return ("Office", "Стол");
            case "eleanor_met": return ("Office", "Первый стук");
            case "future_newspaper_examined": return ("Office", "Газета");
            case "photo_changed": return ("Office", "Элеонора");
            case "second_knock_answered": return ("Office", "Второй стук");
            case "corridor_echo_seen": return ("Office", "Отпечаток ладони");
            case "london_reached": return ("London", "");
            case "hale_testimony_collected": return ("London", "Констебль Хейл");
            case "eleanor_testimony_collected": return ("London", "Элеонора");
            case "lamp_echo_seen": return ("London", "Эхо у фонаря");
            case "arch_echo_seen": return ("London", "Эхо у арки");
            case "street_echo_synchronized": case "alibi_reconstructed": return ("London", "Сведение эхо");
            case "gate_opened": return ("London", "Аварийная цепь");
            case "workshop_key_found": return ("London", "Связка ключей");
            case "messenger_met": return ("London", "Человек в бордовом пальто");
            case "workshop_entered": return ("Clockmaker", "");
            case "faceless_defeated": return ("Clockmaker", "faceless_1");
            case "blades_passed": return ("Clockmaker", "Лезвия пройдены");
            case "gear_passed": return ("Clockmaker", "Шестерня");
            case "armored_defeated": return ("Clockmaker", "clockwork_1");
            case "drive_manual_read": return ("Clockmaker", "Записка о приводе");
            case "workshop_platform_fixed":
                var lift = LoopMechanism.Find("lift");
                return ("Clockmaker", lift && (lift.Parked || lift.Driving) ? "Средний фиксатор" : "Привод противовеса");
            case "clockmaker_journal_found": return ("Clockmaker", "Журнал часовщика");
            case "order_found": return ("Clockmaker", "Заказ");
            case "archive_cipher_partial": return ("Clockmaker", "Аварийный протокол");
            case "doppel_plate_echo_seen": return ("Clockmaker", "Эхо пластины");
            case "asylum_reached": return ("Asylum", "");
            case "asylum_bell_puzzle_solved": return ("Asylum", S.Has("asylum_bells_heard") ? "Решётка южного крыла" : "Звонки");
            case "bridge_restored": return ("Asylum", "Опора моста");
            case "apprentice_met": return ("Asylum", "Окликнуть ученика");
            case "apprentice_echo_synchronized":
                return ("Asylum", !S.Has("cell_echo_mattress_seen") ? "Эхо у матраса" : !S.Has("cell_echo_glass_seen") ? "Эхо в стекле" : "Упавший поднос");
            case "altered_order_reconstructed":
                return ("Asylum", !S.Has("order_doc_seen") ? "Приказ о заключении" : !S.Has("order_echo_seen") ? "Эхо приказа" : "Сравнить приказ");
            case "archive_key_found": return ("Asylum", "Печь");
            case "archive_entered": return ("Archive", "");
            case "first_launch_heard": return ("Archive", "Сейф первого запуска");
            case "emily_memory_resolved": return ("Archive", "Воспоминание Эмили");
            case "cathedral_entered": return ("Cathedral", "");
            case "trial_gear_stopped": return ("Cathedral", "Метки шестерён");
            case "right_lever_identified": return ("Cathedral", "Правая защёлка");
            case "true_brake_found": return ("Cathedral", "Настоящий тормоз");
            case "anchor_1_destroyed": return ("Cathedral", "anchor:0");
            case "anchor_2_destroyed": return ("Cathedral", S.Has("boss_platform_broken") && !S.Has("boss_platform_restored") ? "Обломки площадки" : "Отключить якорь");
            case "anchor_3_destroyed": return ("Cathedral", "anchor:2");
            case "ending_chosen": return ("Cathedral", "Часовой механизм");
            default: return ("", "");
        }
    }

    // Следующая локация на пути from → to.
    static string NextHop(string from, string to)
    {
        var queue = new System.Collections.Generic.Queue<(string at, string first)>();
        var seen = new System.Collections.Generic.HashSet<string> { from };
        queue.Enqueue((from, ""));
        while (queue.Count > 0)
        {
            var (at, first) = queue.Dequeue();
            if (at == to) return first;
            foreach (var route in Routes)
            {
                var ends = route.Split(':');
                var other = ends[0] == at ? ends[1] : ends[1] == at ? ends[0] : "";
                if (other != "" && seen.Add(other)) queue.Enqueue((other, first == "" ? other : first));
            }
        }
        return "";
    }

    // Точка текущей цели в этой локации; null — показывать нечего.
    public Vector3? Waypoint()
    {
        var quest = S.Quests.Current();
        if (quest == null || M.InArena) return null;
        var stage = quest.stages.FirstOrDefault(s => !S.Has(s[0]));
        if (stage == null) return null;
        var (location, name) = Goal(stage[0]);
        if (location == "") return null;
        if (location != M.LoadedLocation)
        {
            var next = NextHop(M.LoadedLocation, location);
            var door = Interactable.All.FirstOrDefault(i => i.kind == Interactable.Kind.Door && i.target == next);
            return door ? door.Point : (Vector3?)null;
        }
        if (name == "") return null;
        if (name.StartsWith("anchor:"))
        {
            var boss = Doppelganger.Active;
            var index = name[name.Length - 1] - '0';
            return boss != null && boss.Anchors.Count > index && boss.Anchors[index] ? boss.Anchors[index].transform.position + Vector3.up : (Vector3?)null;
        }
        var thing = Interactable.All.FirstOrDefault(i => i.name == name);
        if (thing) return thing.Point;
        var enemy = FindObjectsByType<Enemy>(FindObjectsSortMode.None).FirstOrDefault(e => e.Id == name && !e.IsDead);
        if (enemy) return enemy.Centre;
        foreach (var root in SceneManager.GetSceneByName(M.LoadedLocation).GetRootGameObjects())
            if (root.name == name && root.activeInHierarchy) return root.transform.position + Vector3.up * 1.4f;
        return null;
    }

    float guideSought;

    void UpdateGuides()
    {
        if (!M.Playing || M.Busy || Panel != "") return;
        if (Time.unscaledTime < guideSought) return;
        guideSought = Time.unscaledTime + 0.25f; // цели не бегают так быстро, чтобы искать их каждый кадр
        GuideAt = Waypoint();
    }

    void DrawGuides()
    {
        if (Event.current.type != EventType.Repaint || !Hero || M.Busy) return;
        DrawGear();
        // У шестерни мастерской один сигнал: циферблат и порог, метка цели не лезет в проём.
        if (GuideAt == null || GearAdvice != "" && M.LoadedLocation == "Clockmaker") return;
        var view = Hero.View.Lens;
        var target = GuideAt.Value + Vector3.up * 0.55f;
        var away = Vector3.Distance(Hero.transform.position, GuideAt.Value);
        if (away < 1.8f) return;
        var local = view.transform.InverseTransformPoint(target);
        var screen = view.WorldToViewportPoint(target);
        var pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 3f);
        var gold = new Color(1f, 0.82f, 0.4f);
        if (local.z > 0 && screen.x > 0.07f && screen.x < 0.93f && screen.y > 0.2f && screen.y < 0.84f)
        {
            var at = new Vector2(screen.x * width, (1f - screen.y) * 720f);
            Picture(HudArt("ornament_diamond"), new Rect(at.x - 17, at.y - 17 - pulse * 5f, 34, 34), 1f, 1.5f);
            Typeset(new Rect(at.x - 70, at.y + 10, 140, 22), Mathf.RoundToInt(away) + " м", 17, gold, 1f, true);
            return;
        }
        // Цель за краем экрана или за спиной: стрелка по кругу показывает, куда повернуться.
        var heading = new Vector2(local.x, local.y);
        if (local.z < 0) heading = new Vector2(local.x >= 0 ? 1 : -1, 0);
        heading = heading.sqrMagnitude < 0.001f ? Vector2.right : heading.normalized;
        var centre = new Vector2(width / 2, 330) + new Vector2(heading.x * (width / 2 - 90), -heading.y * 220);
        var kept = GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(-heading.y, heading.x) * Mathf.Rad2Deg, new Vector2(centre.x, centre.y) * (Screen.height / 720f));
        var old = GUI.color;
        GUI.color = new Color(gold.r, gold.g, gold.b, pulse);
        GUI.DrawTexture(new Rect(centre.x - 20, centre.y - 20, 40, 40), Arrow());
        GUI.color = old;
        GUI.matrix = kept;
        Typeset(new Rect(centre.x - 80, centre.y + 24, 160, 22), "цель · " + Mathf.RoundToInt(away) + " м", 16, gold, 1f, true);
    }

    // Треугольник остриём вправо.
    static Texture2D Arrow()
    {
        if (arrow) return arrow;
        arrow = new Texture2D(48, 48, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (var y = 0; y < 48; y++)
            for (var x = 0; x < 48; x++)
            {
                var half = (44f - x) * 0.45f;
                var inside = x > 8 ? Mathf.Clamp01(half - Mathf.Abs(y - 23.5f) + 0.5f) : 0;
                arrow.SetPixel(x, y, new Color(1, 1, 1, inside));
            }
        arrow.Apply();
        return arrow;
    }

    // ---------- шестерня с просветом ----------

    public string GearAdvice { get; private set; } = "";

    void DrawGear()
    {
        GearAdvice = "";
        var trial = M.LoadedLocation == "Cathedral";
        if (!trial && M.LoadedLocation != "Clockmaker" || S.Has(trial ? "trial_gear_stopped" : "gear_passed")) return;
        var gear = LoopMechanism.Find(trial ? "trial_gear" : "gear_wheel");
        if (!gear || Vector3.Distance(Hero.transform.position, gear.transform.position) > (trial ? 12f : 9f)) return;
        if (!trial && Hero.transform.position.z < 15f) return;
        var now = gear.Near(gear.lockable);
        var stopped = gear.Frozen || gear.Locked >= 0;
        GearAdvice = stopped ? now ? trial ? "Верно! Нажмите E у меток шестерён" : "Просвет внизу — проходите!" : "Мимо. Дождитесь, пока время пойдёт, и повторите"
            : now ? "СЕЙЧАС — нажмите Q!" : "Ждите, пока просвет окажется внизу" + (Hero.HasAbility("unlock_slow") ? " (C замедляет)" : "");
        var good = new Color(0.55f, 1f, 0.55f);
        var gold = new Color(1f, 0.82f, 0.4f);
        // Слева под здоровьем: середина кадра остаётся проёму и колесу.
        var box = new Rect(24, 148, 318, 108);
        Fill(box, new Color(0.03f, 0.03f, 0.04f, 0.72f));
        var centre = new Vector2(box.x + 54, box.center.y);
        const float radius = 36f;
        for (var i = 0; i < 36; i++)
        {
            var a = i * 10f * Mathf.Deg2Rad;
            var target = Mathf.Abs(Mathf.DeltaAngle(i * 10f, 180f)) <= 25f; // нижняя дуга — сюда нужен просвет
            var at = centre + new Vector2(-Mathf.Sin(a), -Mathf.Cos(a)) * radius;
            Fill(new Rect(at.x - (target ? 4 : 1.5f), at.y - (target ? 4 : 1.5f), target ? 8 : 3, target ? 8 : 3), target ? now ? good : gold : new Color(0.6f, 0.6f, 0.62f, 0.8f));
        }
        var gap = gear.Pose * 90f * Mathf.Deg2Rad;
        var mark = centre + new Vector2(-Mathf.Sin(gap), -Mathf.Cos(gap)) * radius;
        Picture(HudArt("ornament_diamond"), new Rect(mark.x - 12, mark.y - 12, 24, 24), 1f, now ? 2f : 1.4f);
        Typeset(new Rect(centre.x - 30, centre.y - 10, 60, 20), "просвет", 12, new Color(0.8f, 0.8f, 0.82f), 1f);
        Typeset(new Rect(box.x + 106, box.y + 8, box.width - 116, box.height - 16), GearAdvice, 18, now ? good : gold, 1f, true, TextAnchor.MiddleLeft, true);
    }
}

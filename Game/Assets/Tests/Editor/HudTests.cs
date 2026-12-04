using System.Linq;
using UnityEngine;
using static TestRunner;

public static class HudTests
{
    public static void Suite()
    {
        var art = new[] { "frame_circle_bronze", "frame_square_bronze", "frame_square_glow", "frame_keycap", "frame_bar", "frame_interaction", "dial_stop",
            "ring", "fill_health", "fill_energy", "ornament_line", "ornament_diamond", "glow_gold", "backdrop", "drum", "drum_round" };
        var icons = new[] { "health", "time_energy", "rewind", "time_stop", "time_vision", "time_slow", "restore", "sacrifice", "echo_shot", "locked",
            "time_fragment", "revolver_ammo" };
        var lost = art.Where(n => !Resources.Load<Texture2D>("Hud/" + n))
            .Concat(icons.Where(n => !Resources.Load<Texture2D>("Hud/Icons/icon_" + n))).ToList();
        Check(lost.Count == 0, "все картинки HUD на месте: " + string.Join(", ", lost));
        var ring = Resources.Load<Texture2D>("Hud/ring");
        Check(ring && ring.width == 1280 && ring.height == 1280, "кольцо остановки импортировано без уменьшения");

        var flags = Quests.All.SelectMany(q => q.stages).Select(s => s[0]).Distinct().ToList();
        var plain = flags.Where(f => !HudLayout.KnownGoal(f)).ToList();
        Check(plain.Count == 0, "у каждого этапа квеста свой значок цели: " + string.Join(", ", plain));
        Check(flags.Append(null).All(f => Resources.Load<Texture2D>("Hud/Icons/" + HudLayout.ObjectiveIcon(f))), "картинки значков целей на месте");

        Check(HudLayout.RingFrame(0f) == 0 && HudLayout.RingFrame(1f) == HudLayout.RingFrames - 1 && HudLayout.RingFrame(2f) == HudLayout.RingFrames - 1
            && HudLayout.RingFrame(0.001f) == 1 && Mathf.Abs(HudLayout.RingFrame(0.5f) - 32) <= 1, "дуга кольца соответствует остатку времени");
        var cells = Enumerable.Range(0, HudLayout.RingFrames).Select(HudLayout.RingCoords).ToList();
        Check(cells.All(c => c.xMin >= 0 && c.yMin >= 0 && c.xMax <= 1.0001f && c.yMax <= 1.0001f) && cells.Distinct().Count() == cells.Count, "кадры кольца не повторяются");

        foreach (var (w, h) in new[] { (1280, 720), (1366, 768), (1920, 1080), (2560, 1440), (3840, 2160), (1280, 1024), (2560, 1080) })
        {
            var scale = HudLayout.Scale(w, h);
            float width = w / scale, height = h / scale;
            var panels = new[] { HudLayout.Vitals, HudLayout.Boss(width), HudLayout.Objective(width), HudLayout.Abilities(width, height),
                HudLayout.Hints(height), HudLayout.Keys(height), HudLayout.Ammo(width, height), HudLayout.Fragments(width, height) };
            var inside = panels.All(p => p.xMin >= 0 && p.yMin >= 0 && p.xMax <= width + 0.5f && p.yMax <= height + 0.5f);
            var apart = panels.All(p => panels.Count(o => o.Overlaps(p)) == 1);
            var centre = new Rect(width * 0.3f, height * 0.3f, width * 0.4f, height * 0.4f);
            Check(inside && apart && !panels.Any(centre.Overlaps), $"{w}x{h}: панели HUD в кадре, не накладываются и не закрывают центр");
        }
        var slots = Enumerable.Range(0, 7).Select(HudLayout.SlotOffset).ToList();
        Check(slots.Zip(slots.Skip(1), (a, b) => b - a >= 85f).All(x => x) && Mathf.Approximately(slots[3], 0), "семь способностей в ряд, остановка по центру");
    }
}

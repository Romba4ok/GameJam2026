using System.Collections.Generic;
using UnityEngine;

// Разметка игрового HUD в пикселях макета image/hud.png (1600x900). Панели прижаты к углам, способности — к низу по центру.
public static class HudLayout
{
    public const float Width = 1600, Height = 900;
    public const int RingFrames = 64; // кадры дуги в Resources/Hud/ring.png, сетка 8x8

    // На узких экранах HUD уменьшается, чтобы углы не наезжали на способности.
    public static float Scale(float width, float height) => Mathf.Min(height / Height, width / 1500f);

    // w и h — размер экрана в пикселях макета.
    public static Rect Vitals => new Rect(24, 14, 450, 170);
    public static Rect Boss(float w) => new Rect(w / 2 - 270, 14, 540, 68);
    public static Rect Objective(float w) => new Rect(w - 372, 10, 350, 190);
    public static Rect Abilities(float w, float h) => new Rect(w / 2 - 410, h - 175, 820, 172);
    public static Rect Hints(float h) => new Rect(20, h - 50, 316, 36);
    public static Rect Keys(float h) => new Rect(20, h - 268, 230, 210); // какая клавиша что делает
    public static Rect Ammo(float w, float h) => new Rect(w - 254, h - 224, 232, 108);
    public static Rect Fragments(float w, float h) => new Rect(w - 195, h - 102, 173, 58);

    // Три главные способности — как на макете; остальные меньше и дальше от центра.
    public static float SlotOffset(int slot) => new[] { -372f, -285f, -163f, 0f, 163f, 285f, 372f }[slot];

    public static int RingFrame(float part) => Mathf.Clamp(Mathf.CeilToInt(part * (RingFrames - 1) - 0.001f), 0, RingFrames - 1);

    public static Rect RingCoords(int frame) => new Rect(frame % 8 / 8f, 1f - (frame / 8 + 1) / 8f, 1f / 8, 1f / 8);

    // Значок цели по флагу этапа квеста. Это только оформление: сами цели берутся из Quests.
    static readonly Dictionary<string, string> Goals = new Dictionary<string, string>
    {
        ["letter_read"] = "document", ["future_newspaper_examined"] = "document", ["drive_manual_read"] = "document", ["clockmaker_journal_found"] = "document", ["order_found"] = "document", ["archive_cipher_partial"] = "document", ["first_launch_heard"] = "document",
        ["watch_taken"] = "search", ["revolver_taken"] = "search", ["alibi_reconstructed"] = "search", ["workshop_key_found"] = "search", ["right_lever_identified"] = "search", ["true_brake_found"] = "search", ["emily_memory_resolved"] = "search",
        ["eleanor_met"] = "talk", ["photo_changed"] = "talk", ["hale_testimony_collected"] = "talk", ["eleanor_testimony_collected"] = "talk", ["messenger_met"] = "talk", ["apprentice_met"] = "talk", ["altered_order_reconstructed"] = "talk",
        ["second_knock_answered"] = "clock", ["corridor_echo_seen"] = "clock", ["lamp_echo_seen"] = "clock", ["arch_echo_seen"] = "clock", ["street_echo_synchronized"] = "clock", ["gear_passed"] = "clock", ["blades_passed"] = "clock", ["workshop_platform_fixed"] = "clock", ["doppel_plate_echo_seen"] = "clock", ["asylum_bell_puzzle_solved"] = "clock", ["bridge_restored"] = "clock", ["apprentice_echo_synchronized"] = "clock", ["trial_gear_stopped"] = "clock", ["ending_chosen"] = "clock",
        ["faceless_defeated"] = "person", ["armored_defeated"] = "person", ["anchor_1_destroyed"] = "person", ["anchor_2_destroyed"] = "person", ["anchor_3_destroyed"] = "person",
        ["gate_opened"] = "key", ["archive_key_found"] = "key",
        ["london_reached"] = "arch", ["workshop_entered"] = "arch", ["asylum_reached"] = "arch", ["archive_entered"] = "arch", ["cathedral_entered"] = "arch",
    };

    // Без этапа (все дела закрыты, тестовая арена) — часовая башня с макета.
    public static string ObjectiveIcon(string flag) => "icon_quest_" + (flag != null && Goals.TryGetValue(flag, out var icon) ? icon : "tower");

    public static bool KnownGoal(string flag) => Goals.ContainsKey(flag);
}

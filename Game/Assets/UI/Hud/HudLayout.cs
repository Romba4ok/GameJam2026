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
    public static Rect Ammo(float w, float h) => new Rect(w - 254, h - 224, 232, 108);
    public static Rect Fragments(float w, float h) => new Rect(w - 195, h - 102, 173, 58);

    // Три главные способности — как на макете; остальные меньше и дальше от центра.
    public static float SlotOffset(int slot) => new[] { -372f, -285f, -163f, 0f, 163f, 285f, 372f }[slot];

    public static int RingFrame(float part) => Mathf.Clamp(Mathf.CeilToInt(part * (RingFrames - 1) - 0.001f), 0, RingFrames - 1);

    public static Rect RingCoords(int frame) => new Rect(frame % 8 / 8f, 1f - (frame / 8 + 1) / 8f, 1f / 8, 1f / 8);

    // Значок цели по флагу этапа квеста. Это только оформление: сами цели берутся из Quests.
    static readonly Dictionary<string, string> Goals = new Dictionary<string, string>
    {
        ["desk_examined"] = "document", ["watch_taken"] = "search", ["revolver_taken"] = "search", ["burnt_doc_restored"] = "document",
        ["body_found"] = "search", ["constable_testimony"] = "talk", ["eleanor_testimony"] = "talk", ["alley_echo_seen"] = "clock",
        ["alibi_solved"] = "search", ["faceless_defeated"] = "person", ["mechanism_passed"] = "clock", ["armored_defeated"] = "person",
        ["clock_puzzle_solved"] = "key", ["clockmaker_memory_found"] = "search", ["commission_read"] = "document", ["upgrades_seen"] = "search",
        ["second_letter_read"] = "document", ["asylum_reached"] = "arch", ["bridge_restored"] = "clock", ["lullaby_found"] = "search",
        ["witness_resolved"] = "person", ["medical_read"] = "document", ["emily_photo_found"] = "search", ["machine_proven"] = "search",
        ["cathedral_entered"] = "arch", ["boss_defeated"] = "person", ["ending_chosen"] = "clock",
    };

    // Без этапа (все дела закрыты, тестовая арена) — часовая башня с макета.
    public static string ObjectiveIcon(string flag) => "icon_quest_" + (flag != null && Goals.TryGetValue(flag, out var icon) ? icon : "tower");

    public static bool KnownGoal(string flag) => Goals.ContainsKey(flag);
}

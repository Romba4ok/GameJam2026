using System.Collections.Generic;
using UnityEngine;

// Единая карта действий (старый Input Manager). Клавиши меняются только здесь.
public static class Controls
{
    public static readonly Dictionary<string, KeyCode> Map = new Dictionary<string, KeyCode>
    {
        ["move_forward"] = KeyCode.W, ["move_backward"] = KeyCode.S, ["move_left"] = KeyCode.A, ["move_right"] = KeyCode.D,
        ["sprint"] = KeyCode.LeftShift, ["dodge"] = KeyCode.Space, ["attack"] = KeyCode.Mouse0, ["aim"] = KeyCode.Mouse1,
        ["reload"] = KeyCode.R, ["time_stop"] = KeyCode.Q, ["time_rewind"] = KeyCode.F, ["time_slow"] = KeyCode.C,
        ["time_echo"] = KeyCode.T, ["interact"] = KeyCode.E, ["sacrifice"] = KeyCode.G, ["temporal_ammo"] = KeyCode.V,
        ["echo_shot"] = KeyCode.X, ["melee"] = KeyCode.Z, ["weapon_gun"] = KeyCode.Alpha1, ["weapon_cane"] = KeyCode.Alpha2, ["swap_weapon"] = KeyCode.B, ["inventory"] = KeyCode.Tab, ["journal"] = KeyCode.J, ["quest_log"] = KeyCode.K,
        ["pause"] = KeyCode.Escape, ["debug_menu"] = KeyCode.F10,
    };

    public static bool Down(string action) => Input.GetKeyDown(Map[action]);
    public static bool Held(string action) => Input.GetKey(Map[action]);

    public const string Help = "WASD — движение, Shift — бег, Space — уклонение\nМышь — камера, ПКМ — прицел, ЛКМ — атака, R — перезарядка, Z — удар тростью, B, 1/2 или колесо — револьвер/трость\n" +
        "Q — остановка времени, F — перемотка, C — замедление\nG — жертва: здоровье в энергию времени\n" +
        "V — временные пули, X — эхо выстрела\nE — взаимодействие, T — эхо прошлого\nTab — инвентарь, J — журнал, K — квесты, Esc — пауза";
}

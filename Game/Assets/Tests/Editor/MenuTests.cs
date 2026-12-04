using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Audio;
using static TestRunner;

public static class MenuTests
{
    public static (string, Action)[] Suites => new (string, Action)[] { ("menu", MenuSuite), ("inventory-ui", InventorySuite), ("hud-ui", HudTests.Suite) };

    static void InventorySuite()
    {
        var art = new[] { "background", "book", "gear", "line_left", "line_right", "tab", "tab_active", "back", "slot", "slot_hover", "slot_selected", "rule", "arrow", "sheet" };
        var lost = art.Where(n => !Resources.Load<Texture2D>("Inventory/" + n)).ToList();
        Check(lost.Count == 0, "все картинки инвентаря на месте: " + string.Join(", ", lost));
        var bare = ItemDb.Items.Keys.Where(id => !Resources.Load<Texture2D>("Inventory/Icons/" + id)).ToList();
        Check(bare.Count == 0 && Resources.Load<Texture2D>("Inventory/Icons/unknown"), "у каждого предмета своя картинка: " + string.Join(", ", bare));
        var types = InventoryLayout.Categories.Select(c => c.type).ToList();
        Check(ItemDb.Items.Values.All(i => types.Contains(i.type)), "каждый предмет попадает в одну из пяти вкладок");
        var tabs = InventoryLayout.Categories.Select(c => c.tab).ToList();
        Check(tabs.Zip(tabs.Skip(1), (a, b) => a.xMax < b.xMin).All(x => x), "вкладки не накладываются");
        var slots = Enumerable.Range(0, 12).Select(InventoryLayout.Slot).ToList();
        Check(slots.All(s => s.xMin >= 240 && s.xMax <= 850 && s.yMin >= 225 && s.yMax <= 765)
            && slots.All(s => slots.Count(o => o.Overlaps(s)) == 1), "двенадцать ячеек на левой странице без наложений");

        foreach (var (w, h) in new[] { (1280, 720), (1366, 768), (1920, 1080), (2560, 1440), (3840, 2160), (1280, 1024), (2560, 1080) })
        {
            var frame = InventoryLayout.Frame(w, h);
            var scale = frame.width / MenuLayout.Width;
            var screen = new Rect(-0.5f, -0.5f, w + 1, h + 1);
            bool Visible(Rect r) => screen.Contains(frame.position + r.min * scale) && screen.Contains(frame.position + r.max * scale);
            Check(tabs.All(Visible) && Visible(InventoryLayout.Back) && Visible(InventoryLayout.Sheet) && Visible(new Rect(155, 175, 1390, 680)),
                $"{w}x{h}: вкладки, книга и «Назад» в кадре");
        }

        var bag = new Inventory();
        bag.Add("photo_emily");
        bag.Add("echo_alley");
        bag.Add("doc_letter");
        bag.Add("fragment", 3);
        var evidence = InventoryLayout.Items(bag, "evidence");
        Check(string.Join(",", evidence) == "echo_alley,photo_emily" && InventoryLayout.Items(bag, "key").Count == 0
            && InventoryLayout.Items(bag, "memory").Count == 1, "вкладки показывают только свои предметы, порядок постоянный");
        Check(InventoryLayout.Keep(evidence, "photo_emily") == "photo_emily" && InventoryLayout.Keep(evidence, "doc_letter") == "echo_alley"
            && InventoryLayout.Keep(InventoryLayout.Items(bag, "key"), "photo_emily") == "", "выбор остаётся в своей категории");
        Check(InventoryLayout.Pages(0) == 1 && InventoryLayout.Pages(12) == 1 && InventoryLayout.Pages(13) == 2 && InventoryLayout.Pages(25) == 3,
            "по двенадцать предметов на странице");
    }

    static void MenuSuite()
    {
        var shader = Resources.Load<Shader>("Menu/MenuScene");
        Check(shader && shader.isSupported, "шейдер живого фона меню собирается");
        var names = new[] { "background", "settings_bg", "title", "line", "subtitle", "button", "button_active", "label0", "label1", "label2", "label3", "label4",
            "gear", "noise", "masks", "panel", "back", "glow", "divider", "knob", "track_fill", "track_empty",
            "controls_bg", "controls_panel", "controls_divider", "header_line", "row_line", "keycap", "controls_back" };
        var missing = names.Where(n => !Resources.Load<Texture2D>("Menu/" + n)).ToList();
        Check(missing.Count == 0, "все картинки меню на месте: " + string.Join(", ", missing));
        var background = Resources.Load<Texture2D>("Menu/background");
        Check(background && background.width == 1672 && background.height == 941, "фон импортирован в размере референса");
        Check(Resources.Load<Font>("Menu/Tinos-Regular"), "шрифт меню на месте");

        foreach (var (w, h) in new[] { (1280, 720), (1366, 768), (1920, 1080), (2560, 1440), (3840, 2160), (1280, 1024), (2560, 1080) })
        {
            var screen = new Rect(-0.5f, -0.5f, w + 1, h + 1);
            bool Visible(Rect frame, Rect r)
            {
                var scale = frame.width / MenuLayout.Width;
                return screen.Contains(frame.position + r.min * scale) && screen.Contains(frame.position + r.max * scale);
            }
            var cover = MenuLayout.Cover(w, h);
            Check(MenuLayout.Buttons.All(b => Visible(cover, b)) && Visible(cover, MenuLayout.Title) && cover.width >= w - 0.5f && cover.height >= h - 0.5f,
                $"{w}x{h}: фон закрывает экран, название и кнопки в кадре");
            Check(Visible(MenuLayout.Panels(w, h), MenuLayout.ControlsPanel) && Visible(MenuLayout.Panels(w, h), MenuLayout.SettingsPanel), $"{w}x{h}: панели настроек и управления в кадре");
        }

        var actions = MenuLayout.ControlRows.SelectMany(r => r.actions).ToList();
        var forgotten = Controls.Map.Keys.Where(a => a != "debug_menu" && !actions.Contains(a)).ToList();
        Check(forgotten.Count == 0, "экран «Управление» перечисляет все действия: " + string.Join(", ", forgotten));
        Check(actions.Distinct().Count() == actions.Count && actions.All(Controls.Map.ContainsKey), "строки «Управления» ссылаются на настоящие действия без повторов");
        var keys = MenuLayout.ControlRows.SelectMany(MenuLayout.Keys).ToList();
        Check(keys.All(k => k.Length <= 5 && !k.StartsWith("Mouse") && !k.StartsWith("Left")), "клавиши подписаны понятно: " + string.Join(" ", keys));
        Check(string.Join(" ", MenuLayout.Keys(MenuLayout.ControlRows[0])) == "W A S D" && MenuLayout.Keys(MenuLayout.ControlRows[2])[0] == "Tab"
            && MenuLayout.Keys(MenuLayout.ControlRows[4])[0] == "C", "на первой странице настоящие клавиши: WASD, инвентарь Tab, замедление C");

        var panelArt = Resources.Load<Texture2D>("Menu/controls_panel");
        Check(panelArt && panelArt.width == (int)MenuLayout.ControlsPanel.width && panelArt.height == (int)MenuLayout.ControlsPanel.height, "панель управления в размере референса");
        Check(MenuLayout.RowScroll(0) == 0f && Mathf.Abs(MenuLayout.RowTop(MenuLayout.VisibleRows) - MenuLayout.ListBottom) < 0.1f,
            "список: шесть строк помещаются на экране без прокрутки");
        var last = MenuLayout.RowTop(MenuLayout.ControlRows.Length) - MenuLayout.ScrollMax;
        Check(last <= MenuLayout.ListBottom && last > MenuLayout.ListBottom - MenuLayout.FirstRow + MenuLayout.RowHeight - 1, "прокрутка до конца показывает последнюю строку целиком");

        var panel = Resources.Load<Texture2D>("Menu/panel");
        Check(panel && panel.width == (int)MenuLayout.SettingsPanel.width && panel.height == (int)MenuLayout.SettingsPanel.height, "панель настроек в размере референса");

        Check(MenuLayout.SliderValue(0) == 0f && MenuLayout.SliderValue(2000) == 1f && Mathf.Approximately(MenuLayout.SliderValue(MenuLayout.KnobX(0.55f)), 0.55f),
            "ползунок: положение мыши превращается в громкость и обратно");
        Check(Mathf.Approximately(MenuLayout.Nudge(0.55f, 1), 0.56f) && MenuLayout.Nudge(1f, 1) == 1f && MenuLayout.Nudge(0f, -1) == 0f, "шаг ползунка с клавиатуры 1%, без выхода за пределы");
        Check(Sounds.Decibels(0f) == -80f && Mathf.Approximately(Sounds.Decibels(1f), 0f) && Mathf.Abs(Sounds.Decibels(0.5f) + 6.02f) < 0.01f,
            "громкость переводится в децибелы, ноль — тишина");

        const string key = "test_volume";
        var fresh = Mathf.Approximately(Sounds.Saved(key, 0.55f), 0.55f);
        PlayerPrefs.SetFloat(key, 7f);
        var clamped = Sounds.Saved(key, 0.55f) == 1f;
        PlayerPrefs.DeleteKey(key);
        Check(fresh && clamped, "громкость: значение по умолчанию и проверка пределов");

        var mixer = Resources.Load<AudioMixer>("GameMixer");
        Check(mixer && new[] { "Music", "SFX", "Ambience" }.All(n => mixer.FindMatchingGroups(n).Any(g => g.name == n)), "в AudioMixer есть группы Music, SFX и Ambience");
        Check(mixer && new[] { "MasterVolume", "MusicVolume", "SFXVolume" }.All(n => mixer.GetFloat(n, out _)), "параметры громкости AudioMixer открыты");
    }
}

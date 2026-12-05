using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Audio;
using static TestRunner;

public static class MenuTests
{
    public static (string, Action)[] Suites => new (string, Action)[] { ("menu", MenuSuite), ("graphics", GraphicsSuite), ("inventory-ui", InventorySuite), ("quest-ui", QuestSuite), ("hud-ui", HudTests.Suite) };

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
        bag.Add("echo_lamp");
        bag.Add("testimony_hale");
        bag.Add("doc_letter");
        bag.Add("fragment", 3);
        var evidence = InventoryLayout.Items(bag, "evidence");
        Check(string.Join(",", evidence) == "testimony_hale,echo_lamp" && InventoryLayout.Items(bag, "key").Count == 0
            && InventoryLayout.Items(bag, "memory").Count == 1, "вкладки показывают только свои предметы, порядок постоянный");
        Check(InventoryLayout.Keep(evidence, "echo_lamp") == "echo_lamp" && InventoryLayout.Keep(evidence, "doc_letter") == "testimony_hale"
            && InventoryLayout.Keep(InventoryLayout.Items(bag, "key"), "echo_lamp") == "", "выбор остаётся в своей категории");
        Check(InventoryLayout.Pages(0) == 1 && InventoryLayout.Pages(12) == 1 && InventoryLayout.Pages(13) == 2 && InventoryLayout.Pages(25) == 3,
            "по двенадцать предметов на странице");
    }

    static void QuestSuite()
    {
        var art = new[] { "background", "paper", "panel", "row", "row_on", "back", "plate", "hourglass", "check", "rule_game", "rule_head", "rule_title", "rule_plate" };
        var lost = art.Where(n => !Resources.Load<Texture2D>("Quests/" + n)).ToList();
        Check(lost.Count == 0, "все картинки журнала заданий на месте: " + string.Join(", ", lost));

        foreach (var (w, h) in new[] { (1280, 720), (1366, 768), (1920, 1080), (2560, 1440), (3840, 2160), (1280, 1024), (2560, 1080) })
        {
            var frame = QuestLog.Frame(w, h);
            var scale = frame.width / MenuLayout.Width;
            var screen = new Rect(-0.5f, -0.5f, w + 1, h + 1);
            bool Visible(Rect r) => screen.Contains(frame.position + r.min * scale) && screen.Contains(frame.position + r.max * scale);
            Check(Visible(QuestLog.Panel) && Visible(QuestLog.Back) && Visible(new Rect(75, 70, 830, 150)) && Visible(new Rect(632, 211, 824, 682)),
                $"{w}x{h}: название, список, пергамент и «Назад» в кадре");
        }
        Check(!QuestLog.Panel.Overlaps(QuestLog.Back) && !QuestLog.Panel.Overlaps(new Rect(632, 211, 824, 682))
            && QuestLog.Panel.yMax >= QuestLog.Done.yMax && !QuestLog.Current.Overlaps(QuestLog.Done), "панели журнала не накладываются");
        var rows = Enumerable.Range(0, Quests.All.Length).Select(QuestLog.DoneRow).ToList();
        Check(rows.Zip(rows.Skip(1), (a, b) => a.yMax < b.y).All(x => x) && rows[2].yMax <= QuestLog.Done.height && QuestLog.DoneHeight(8) > QuestLog.Done.height
            && QuestLog.DoneHeight(0) == 0, "строки выполненных дел не слипаются, длинный список прокручивается");

        Check(QuestLog.Fragments(1) == "1 фрагмент времени" && QuestLog.Fragments(2) == "2 фрагмента времени" && QuestLog.Fragments(5) == "5 фрагментов времени"
            && QuestLog.Fragments(12) == "12 фрагментов времени" && QuestLog.Fragments(21) == "21 фрагмент времени", "награда склоняется правильно");

        var s = new GameState();
        var closed = 0;
        s.QuestClosed += _ => closed++;
        var first = Quests.All[0];
        Check(QuestLog.Closed(s.Quests).Count == 0 && QuestLog.Listed(s.Quests).Single().id == first.id && QuestLog.Pick(s.Quests, "q_thirteen") == first.id,
            "в начале есть только текущее дело, будущие не выбираются");
        Check(QuestLog.Passed(first, s.Flags, false).Count == 0 && s.Quests.Objective(s.Flags) == first.stages[0][1], "цель — первый этап, следующие скрыты");
        s.SetFlag(first.stages[0][0]);
        Check(QuestLog.Passed(first, s.Flags, false).Single() == first.stages[0][1] && s.Quests.Objective(s.Flags) == first.stages[1][1], "после этапа цель обновляется");
        foreach (var stage in first.stages) s.SetFlag(stage[0]);
        var second = Quests.All[1];
        Check(closed == 1 && QuestLog.Closed(s.Quests).Single().id == first.id && QuestLog.Listed(s.Quests)[0].id == second.id
            && QuestLog.Pick(s.Quests, first.id) == first.id && QuestLog.Pick(s.Quests, "") == second.id,
            "выполненное дело переходит в список, его можно выбрать, по умолчанию выбрано новое");
        var loaded = new GameState();
        loaded.FromData(s.ToData());
        loaded.SetFlag(first.stages[0][0]);
        Check(loaded.Quests.Completed.Contains(first.id) && loaded.Inventory.Count("fragment") == s.Inventory.Count("fragment"), "после загрузки награда не выдаётся повторно");

        foreach (var q in Quests.All)
        {
            var before = s.Inventory.Count("fragment");
            var rewind = s.Progression.Abilities.Contains("unlock_rewind");
            foreach (var stage in q.stages) s.SetFlag(stage[0]);
            if (q.id == first.id) continue;
            var gained = s.Inventory.Count("fragment") - before;
            var unlocks = !rewind && s.Progression.Abilities.Contains("unlock_rewind");
            var shown = QuestLog.Rewards(q);
            Check(gained == q.reward && shown.Contains(QuestLog.Fragments(q.reward)) == (q.reward > 0) && shown.Any(r => r.Contains("перемотка")) == unlocks,
                $"«{q.name}»: показана ровно та награда, что выдаётся");
        }
        var last = Quests.All[Quests.All.Length - 1];
        Check(s.Quests.Current() == null && QuestLog.Listed(s.Quests).Count == Quests.All.Length && QuestLog.Pick(s.Quests, "") == last.id && closed == Quests.All.Length,
            "все дела закрыты: активных нет, выбрано последнее выполненное");
    }

    // Разрешение 3D подстраивается под скорость и не скачет туда-сюда.
    static void GraphicsSuite()
    {
        float Settle(float start, Func<float, float> fps, int height, out int changes)
        {
            var scale = start;
            changes = 0;
            for (var i = 0; i < 40; i++)
            {
                var next = Atmosphere.NextScale(scale, fps(scale), height);
                if (i >= 20 && next != scale) changes++;
                scale = next;
            }
            return scale;
        }
        var strong = Settle(1f, s => 120f, 1080, out _);
        Check(strong == 1f, "на сильной видеокарте разрешение полное");
        var weak = Settle(1f, s => 7f / (s * s), 1080, out var jumps);
        Check(Mathf.Abs(weak - 0.6f) < 0.01f && jumps == 0, "на слабой опускается до 0,6 и стоит: " + weak);
        var middle = Settle(1f, s => 25f / Mathf.Pow(s, 1.6f), 1080, out jumps);
        Check(middle > 0.65f && middle < 0.95f && jumps == 0, "на средней находит один уровень: " + middle);
        Check(Mathf.Abs(Settle(0.6f, s => 60f, 1080, out _) - 1f) < 0.01f, "с запасом кадров возвращается к полному");
        var small = Settle(1f, s => 7f, 720, out _);
        Check(Mathf.Abs(small - 600f / 720f) < 0.01f, "в окне 720p ниже 600 строк не опускается: " + small);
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
        var themes = global::Sounds.Themes.Select(n => Resources.Load<AudioClip>("Music/" + n)).ToArray();
        Check(themes.All(c => c && c.length > 30f && c.loadType == AudioClipLoadType.Streaming), "темы меню, кабинета и Лондона на месте и читаются потоком");
    }
}

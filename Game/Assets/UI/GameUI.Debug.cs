using System.Linq;
using UnityEngine;

// Меню тестировщиков (F10). В релизной сборке этот код отсутствует.
public partial class GameUI
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    float fps;

    void UpdateDebug()
    {
        fps = Mathf.Lerp(fps, 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f), 0.05f);
        if (!Controls.Down("debug_menu") || Panel == "death") return;
        if (Panel == "debug") Open(M.Playing ? "" : "menu");
        else Open("debug");
    }

    // Минимальный сюжетный контекст для точки проверки: всё, что идёт раньше неё.
    public void DebugGo(string checkpoint)
    {
        M.Playing = true;
        var location = Checkpoints.Prepare(S, checkpoint);
        if (location == null) return;
        foreach (var a in Progression.Required(S.Flags)) S.Progression.Grant(a, M.Player);
        M.Travel(location, DebugSpot(checkpoint));
    }

    static Vector3? DebugSpot(string checkpoint) =>
        checkpoint == "gate" ? new Vector3(0, 0.05f, 22f) : checkpoint == "lift" ? new Vector3(0, 0.05f, 43.5f)
        : checkpoint == "apprentice" ? new Vector3(0, 0.05f, 33f) : checkpoint == "boss" ? new Vector3(0, 0.05f, 8f) : (Vector3?)null;

    public void DebugArena(string arena)
    {
        M.Playing = true;
        foreach (var a in AllAbilities) S.Progression.Grant(a, M.Player);
        M.Travel(arena);
    }

    static readonly string[] AllAbilities = { "unlock_echo", "unlock_stop", "unlock_rewind", "unlock_restore", "unlock_slow" };

    void SpawnEnemy(string type)
    {
        var hero = Hero.transform;
        EnemyFactory.Create(type, $"debug_{type}_{Time.frameCount}", hero.position + Quaternion.Euler(0, Hero.View.Yaw, 0) * Vector3.forward * 5f);
    }

    // Условия любой концовки: собор после якорей.
    public void DebugEnding(string ending, string extra = "")
    {
        DebugGo("boss");
        if (ending == "last_sacrifice") { S.SetFlag("emergency_protocol_understood"); S.SetFlag("archive_cipher_complete"); }
        if (extra != "") S.SetFlag(extra);
        for (var i = 1; i <= 3; i++) S.AnchorDestroyed(i);
    }

    // Следующий цикл с выбранной запиской.
    public void DebugCycle(string message)
    {
        DebugEnding("midnight");
        S.LeaveMessage(message);
        S.ChooseEnding("midnight");
        M.NewCycle();
    }

    void DebugPanel()
    {
        Window("Отладка (F10)", Coal, 1040, 660, () =>
        {
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("Персонаж", label);
            GUILayout.BeginHorizontal();
            var player = M.PlayerObject.transform;
            if (Button("Здоровье, время, патроны")) { M.Player.SpawnAt(player.position, player.rotation, true); M.Player.Resupply(); }
            if (Button("Все способности"))
                foreach (var a in AllAbilities) S.Progression.Grant(a, M.Player);
            if (Button(Atmosphere.LowQuality ? "Графика: простая" : "Графика: полная")) Atmosphere.LowQuality = !Atmosphere.LowQuality;
            if (Button("Все улучшения"))
                foreach (var u in Progression.All)
                    if (!S.Progression.Upgrades.Contains(u.id) && M.Player.ApplyUpgrade(u.id)) S.Progression.Upgrades.Add(u.id);
            if (Button("Смерть")) { Close(); Hero.TakeDamage(100000f); }
            GUILayout.EndHorizontal();

            GUILayout.Label("Создать врага перед собой", label);
            GUILayout.BeginHorizontal();
            foreach (var type in EnemyFactory.Types)
                if (M.Playing && Button(type)) { Close(); SpawnEnemy(type); }
            GUILayout.EndHorizontal();

            GUILayout.Label("Тестовые арены (не сохраняются)", label);
            GUILayout.BeginHorizontal();
            foreach (var arena in Main.Arenas)
                if (Button(arena)) DebugArena(arena);
            GUILayout.EndHorizontal();

            GUILayout.Label("Переход к точке сюжета (состояние готовится само)", label);
            for (var row = 0; row < Checkpoints.All.Length; row += 5)
            {
                GUILayout.BeginHorizontal();
                foreach (var cp in Checkpoints.All.Skip(row).Take(5))
                    if (Button(cp.title)) DebugGo(cp.id);
                GUILayout.EndHorizontal();
            }

            GUILayout.Label("Кат-сцены (в своей локации)", label);
            for (var row = 0; row < Cutscenes.Length; row += 5)
            {
                GUILayout.BeginHorizontal();
                for (var i = row; i < Mathf.Min(row + 5, Cutscenes.Length); i++)
                    if (M.Playing && Button(Cutscenes[i].title)) PlayCutscene(Cutscenes[i].id);
                GUILayout.EndHorizontal();
            }

            GUILayout.Label("Ресурсы и решения", label);
            GUILayout.BeginHorizontal();
            if (Button("+10 фрагментов")) S.Inventory.Add("fragment", 10);
            if (Button("Редкое воспоминание")) S.Give("memory_lullaby");
            if (Button("Воспоминание Эмили")) S.Give("memory_emily");
            if (Button("Дверь камеры подпёрта")) S.SetFlag("cell_door_held");
            if (Button("Очистить инвентарь")) S.Inventory.Clear();
            GUILayout.EndHorizontal();

            GUILayout.Label("Якоря босса (в соборе)", label);
            GUILayout.BeginHorizontal();
            for (var i = 1; i <= 3; i++)
            {
                var n = i;
                if (Button("Разбить якорь " + n) && Doppelganger.Active && Doppelganger.Active.Anchors.Count == 3 && Doppelganger.Active.Anchors[n - 1])
                {
                    var a = Doppelganger.Active.Anchors[n - 1];
                    a.Active = true;
                    a.Disable();
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Label("Концовки и циклы", label);
            GUILayout.BeginHorizontal();
            if (Button("Рассвет")) DebugEnding("dawn");
            if (Button("Рассвет + ученик + Эмили")) { DebugEnding("dawn", "apprentice_saved"); S.Inventory.Fates["memory_emily"] = "keep"; }
            if (Button("Последняя жертва")) DebugEnding("last_sacrifice");
            if (Button("Снова полночь")) DebugEnding("midnight");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            foreach (var m in Inheritance.Messages)
                if (Button("Цикл: " + m.id.Substring(4))) DebugCycle(m.id);
            GUILayout.EndHorizontal();

            GUILayout.Label("Сохранения", label);
            GUILayout.BeginHorizontal();
            if (Button("Сохранить")) M.Save();
            if (Button("Загрузить") && !M.Continue()) Notify("Нет рабочего сохранения.");
            if (Button("Стереть")) SaveSystem.Erase();
            GUILayout.EndHorizontal();

            var info = $"FPS {fps:0} · версия {Application.version} · сборка {(Debug.isDebugBuild ? "тестовая" : "релиз")} · локация {M.LoadedLocation} · цикл {S.Cycles + 1}\n" +
                       $"Квест: {S.Quests.Current()?.id} — {S.Quests.Objective(S.Flags)}\n" +
                       $"Время: стоп {TimeController.StopLeft:0.0}, замедление {TimeController.SlowLeft:0.0}\n" +
                       $"Враги: {string.Join(", ", FindObjectsByType<Enemy>(FindObjectsSortMode.None).Select(e => $"{e.Id} {e.Health:0} {e.Current}/{e.Clock.State}"))}\n" +
                       $"Способности: {string.Join(", ", S.Progression.Abilities)} · улучшения: {string.Join(", ", S.Progression.Upgrades)}\n" +
                       $"Записка: оставлена {S.Message}, получена {S.Inherited} · достижения {S.Unlocked.Count}/{Achievements.All.Length}\nФлаги: {string.Join(", ", S.Flags)}";
            GUILayout.Label(info, small);
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (Button("Копировать диагностику")) GUIUtility.systemCopyBuffer = info;
            if (Button("Закрыть")) Open(M.Playing ? "" : "menu");
            GUILayout.EndHorizontal();
        });
    }
#else
    void UpdateDebug() { }
    void DebugPanel() => Close();
#endif
}

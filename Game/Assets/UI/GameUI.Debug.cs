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

    // Минимальный сюжетный контекст для главы: всё, что идёт раньше неё.
    public void DebugGo(string location)
    {
        var chapters = location == "Office" ? 0 : location == "London" ? 1 : location == "Clockmaker" ? 3 :
            location == "Asylum" ? 5 : location == "Archive" ? 6 : 7;
        M.Playing = true;
        if (location == "Archive" || location == "Cathedral")
        {
            if (!S.Inventory.IsSpent("memory_lullaby")) S.Inventory.Add("memory_lullaby");
            S.SetFlag("asylum_anchor");
            S.Restored.Add("asylum_bridge");
        }
        foreach (var quest in Quests.All.Take(chapters))
        {
            foreach (var stage in quest.stages) S.SetFlag(stage[0]);
        }
        if (chapters >= 3)
            foreach (var id in new[] { "testimony_constable", "testimony_eleanor", "echo_alley", "key_workshop" }) S.Inventory.Add(id);
        if (chapters >= 5) S.Inventory.Add("doc_commission");
        if (chapters >= 7)
        {
            S.Inventory.Add("doc_medical");
            S.Inventory.Add("photo_emily");
        }
        M.Travel(location);
    }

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

    public void DebugEnding(string ending)
    {
        DebugGo("Cathedral");
        if (ending == "redemption" || ending == "last_sacrifice") S.SetFlag("witness_saved");
        if (ending == "last_sacrifice")
        {
            S.Inventory.Fates["memory_clockmaker"] = "restore";
            S.Inventory.Fates["memory_emily"] = "restore";
        }
        GameEvents.RaiseBossDefeated("doppelganger");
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

            GUILayout.Label("Переход к главе", label);
            GUILayout.BeginHorizontal();
            foreach (var location in SaveSystem.Locations)
                if (Button(location)) DebugGo(location);
            GUILayout.EndHorizontal();

            GUILayout.Label("Ресурсы", label);
            GUILayout.BeginHorizontal();
            if (Button("+10 фрагментов")) S.Inventory.Add("fragment", 10);
            if (Button("Воспоминание часовщика")) S.Give("memory_clockmaker");
            if (Button("Очистить инвентарь")) S.Inventory.Clear();
            GUILayout.EndHorizontal();

            GUILayout.Label("Сохранения и концовки", label);
            GUILayout.BeginHorizontal();
            if (Button("Сохранить")) M.Save();
            if (Button("Загрузить") && !M.Continue()) Notify("Нет рабочего сохранения.");
            if (Button("Стереть")) SaveSystem.Erase();
            foreach (var ending in Endings.All.Keys)
                if (Button(Endings.All[ending][0])) DebugEnding(ending);
            GUILayout.EndHorizontal();

            var info = $"FPS {fps:0} · версия {Application.version} · локация {M.LoadedLocation} · цикл {S.Cycles + 1}\n" +
                       $"Квест: {S.Quests.Current()?.id} — {S.Quests.Objective(S.Flags)}\n" +
                       $"Время: стоп {TimeController.StopLeft:0.0}, замедление {TimeController.SlowLeft:0.0}\n" +
                       $"Враги: {string.Join(", ", FindObjectsByType<Enemy>(FindObjectsSortMode.None).Select(e => $"{e.Id} {e.Health:0} {e.Current}/{e.Clock.State}"))}\n" +
                       $"Способности: {string.Join(", ", S.Progression.Abilities)}\nФлаги: {string.Join(", ", S.Flags)}";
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

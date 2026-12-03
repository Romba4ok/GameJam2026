using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Unity.exe -batchmode -quit -projectPath Game -executeMethod StoryTests.Run
public static class StoryTests
{
    static int passed, failed, skipped;

    [MenuItem("Thirteenth Hour/Запустить тесты")]
    public static void Run()
    {
        passed = failed = skipped = 0;
        var suites = new (string, Action)[]
        {
            ("inventory", InventorySuite), ("progression", ProgressionSuite), ("quests", QuestSuite), ("investigation", InvestigationSuite),
            ("inheritance", InheritanceSuite), ("endings", EndingSuite), ("save", SaveSuite), ("world", WorldSuite),
        };
        foreach (var (name, suite) in suites)
        {
            Debug.Log("--- " + name);
            try { suite(); }
            catch (Exception e) { Check(false, $"набор {name} упал: {e}"); }
        }
        Debug.Log($"STORYTESTS PASS {passed}, FAIL {failed}, SKIP {skipped}");
        if (Application.isBatchMode) EditorApplication.Exit(failed > 0 ? 1 : 0);
    }

    static void Check(bool condition, string title)
    {
        if (condition) passed++;
        else failed++;
        Debug.Log((condition ? "STORYTEST PASS " : "STORYTEST FAIL ") + title);
    }

    static void Skip(string title, string reason)
    {
        skipped++;
        Debug.Log($"STORYTEST SKIP {title}: {reason}");
    }

    static GameState New() => new GameState { Player = new FakePlayer() };
    static FakePlayer Of(GameState s) => (FakePlayer)s.Player;

    static void InventorySuite()
    {
        var s = New();
        var inv = s.Inventory;
        Check(inv.Add("fragment", 3) && inv.Add("fragment", 2) && inv.Count("fragment") == 5, "добавление и количество");
        Check(inv.Remove("fragment", 5) && inv.Count("fragment") == 0, "списание");
        Check(!inv.Remove("fragment") && !inv.Add("fragment", -1) && !inv.Remove("fragment", -1), "нет отрицательного количества");
        s.CollectMemory("fragment", 2, "r1");
        s.CollectMemory("fragment", 2, "r1");
        Check(inv.Count("fragment") == 2, "повторный reward_id игнорируется");
        inv.Add("memory_lullaby");
        Check(inv.ActionsFor("memory_lullaby").Count == 0, "колыбельная решается только у свидетеля");
        Check(inv.Use("memory_lullaby", "keep", true) && inv.Count("memory_lullaby") == 1, "сохранение не расходует");
        Check(inv.Use("memory_lullaby", "absorb", true) && inv.Count("fragment") == 7, "поглощение даёт фрагменты");
        Check(!inv.Use("memory_lullaby", "sacrifice", true) && !inv.Add("memory_lullaby"), "поглощённое нельзя пожертвовать или получить снова");
        inv.Add("memory_clockmaker");
        Check(inv.Use("memory_clockmaker", "restore") && inv.Count("echo_customer") == 1, "восстановление даёт улику");
    }

    static void ProgressionSuite()
    {
        var s = New();
        Check(!s.Buy("stop_duration_1"), "без ресурсов не купить");
        s.Inventory.Add("fragment", 20);
        Check(!s.Buy("stop_duration_2"), "второй уровень требует первый");
        Of(s).reject = true;
        Check(!s.Buy("stop_duration_1") && s.Inventory.Count("fragment") == 20, "отказ персонажа: без списания");
        Of(s).reject = false;
        Check(s.Buy("stop_duration_1") && s.Inventory.Count("fragment") == 17 && Of(s).HasUpgrade("stop_duration_1"), "покупка применяется и списывает один раз");
        Check(!s.Buy("stop_duration_1") && s.Inventory.Count("fragment") == 17, "повторной покупки нет");
        var loaded = New();
        loaded.FromData(s.ToData());
        Check(Of(loaded).HasUpgrade("stop_duration_1"), "улучшение восстановлено после загрузки");
        s.SetFlag("faceless_defeated");
        Check(Of(s).HasAbility("unlock_stop"), "остановка времени выдаётся сюжетом");
    }

    static void QuestSuite()
    {
        var s = New();
        Check(s.Quests.Current().id == "q_letter", "первый квест активен");
        s.SetFlag("revolver_taken");
        Check(Quests.Stage(s.Quests.Current(), s.Flags) == 0, "действие вне очереди не ломает этапы");
        s.SetFlag("desk_examined");
        s.SetFlag("watch_taken");
        s.SetFlag("burnt_doc_restored");
        Check(s.Quests.Completed.Contains("q_letter") && s.Quests.Current().id == "q_murder", "порядок глав");
        foreach (var f in new[] { "body_found", "constable_testimony", "eleanor_testimony", "alley_echo_seen" }) s.SetFlag(f);
        s.SetFlag("alley_echo_seen");
        Check(s.Inventory.Count("fragment") == 1, "награда один раз");
        foreach (var q in Quests.All)
            foreach (var stage in q.stages) s.SetFlag(stage[0]);
        Check(s.Quests.Completed.Count == Quests.All.Length, "все квесты проходимы");
        Check(Of(s).HasAbility("unlock_stop") && Of(s).HasAbility("unlock_rewind"), "обязательные способности получены");
    }

    static readonly string[] Alibi = { "testimony_constable", "testimony_eleanor", "echo_alley" };

    static void InvestigationSuite()
    {
        var s = New();
        Check(!s.Conclude(Alibi).ok, "без улик вывода нет");
        s.Give("testimony_constable");
        s.Give("testimony_eleanor");
        Check(!s.Give("testimony_eleanor") && s.Inventory.Count("testimony_eleanor") == 1, "улика один раз");
        Of(s).energy = 4;
        Check(!s.ViewEcho("alley", "echo_alley", "alley_echo_seen", out _) && Of(s).energy == 4, "мало энергии: нет эха и списания");
        Of(s).energy = 100;
        Check(s.ViewEcho("alley", "echo_alley", "alley_echo_seen", out var first) && first && Of(s).energy == 92, "эхо стоит 8 и даёт улику");
        Check(s.ViewEcho("alley", "echo_alley", "alley_echo_seen", out var again) && !again && Of(s).energy == 92, "повтор без списания и награды");
        Check(!s.Conclude(new[] { "testimony_constable", "echo_alley" }).ok, "неполный набор отклонён");
        Check(s.Conclude(Alibi).ok && s.Has("alibi_solved") && s.Inventory.Count("key_workshop") == 1, "алиби раскрыто после ошибки, ключ получен");

        var bridge = new FakeObject();
        Check(!s.Restore(bridge, 10, "bridge_restored") && Of(s).energy == 92, "без способности не списывается");
        s.SetFlag("asylum_anchor");
        bridge.fail = true;
        Check(!s.Restore(bridge, 10, "bridge_restored") && Of(s).energy == 92, "неудача возвращает энергию");
        bridge.fail = false;
        Check(s.Restore(bridge, 10, "bridge_restored") && Of(s).energy == 82, "восстановление");
        Check(!s.Restore(bridge, 10, "bridge_restored") && Of(s).energy == 82, "восстановленное не списывает");

        var w = New();
        w.Inventory.Add("memory_lullaby");
        Check(w.ResolveWitness("keep") && w.Has("witness_resolved") && !w.Has("witness_saved"), "отложенный выбор не блокирует путь");
        Check(w.ResolveWitness("sacrifice") && w.Has("witness_saved") && !w.ResolveWitness("absorb"), "можно вернуться и спасти один раз");
    }

    static void InheritanceSuite()
    {
        var s = New();
        s.Inventory.Add("fragment", 11);
        s.Inventory.Add("doc_letter");
        s.Claim("monster_1");
        s.SetFlag("witness_resolved");
        Check(s.Inherit() == 3 && s.Inventory.Count("fragment") == 8, "потеря 30% вниз");
        Check(s.Inherit() == -1 && s.Cycles == 1, "смерть обрабатывается один раз");
        Of(s).controls = false;
        s.Respawn(Vector3.zero, Quaternion.identity);
        Check(Of(s).restored == 1 && Of(s).controls && !s.Dead, "возрождение и управление");
        Check(s.Inventory.Count("doc_letter") == 1 && s.Has("witness_resolved") && !s.Claim("monster_1"), "прогресс сохранён, награда не повторяется");
        s.Progression.Upgrades.Add("inheritance_1");
        s.Inventory.Add("fragment", 12);
        Check(s.Inherit() == 2 && s.Inventory.Count("fragment") == 18, "потеря 10% с наследованием");
    }

    static GameState Finale(params string[] flags)
    {
        var s = New();
        foreach (var f in flags) s.Flags.Add(f);
        return s;
    }

    static void EndingSuite()
    {
        var s = Finale("alibi_solved", "witness_saved", "machine_proven");
        Check(s.AvailableEndings().Count == 0 && !s.ChooseEnding("midnight"), "до победы над боссом концовок нет");
        s.BossDefeated("doppelganger");
        Check(s.AvailableEndings().Contains("redemption"), "искупление: все условия");
        Check(!s.AvailableEndings().Contains("last_sacrifice"), "последняя жертва требует восстановленных воспоминаний");
        s.Inventory.Fates["memory_clockmaker"] = "restore";
        s.Inventory.Fates["memory_emily"] = "restore";
        Check(s.AvailableEndings().Contains("last_sacrifice"), "последняя жертва: все условия");
        s.Inventory.Fates["memory_emily"] = "absorb";
        Check(!s.AvailableEndings().Contains("last_sacrifice"), "поглощённое воспоминание закрывает жертву");
        var poor = Finale("boss_defeated");
        Check(poor.AvailableEndings().Contains("time_lord"), "властелин времени");
        Check(poor.AvailableEndings().Contains("midnight") && !poor.ChooseEnding("redemption"), "без улик тупика нет, недоступное не выбрать");
        Check(poor.ChooseEnding("midnight") && !poor.ChooseEnding("time_lord"), "выбор один раз");
    }

    static void SaveSuite()
    {
        var path = Path.Combine(Application.temporaryCachePath, "test_save.json");
        SaveSystem.Erase(path);
        Check(SaveSystem.Read(path) == null, "нет сохранения");
        var s = New();
        s.Inventory.Add("fragment", 7);
        s.Claim("monster_1");
        s.SetFlag("witness_saved");
        s.Location = "Asylum";
        s.Restored.Add("asylum_bridge");
        Check(SaveSystem.Write(s.ToData(), path) && SaveSystem.Write(s.ToData(), path), "запись и перезапись");
        var loaded = New();
        loaded.FromData(SaveSystem.Read(path));
        loaded.FromData(SaveSystem.Read(path));
        Check(loaded.Inventory.Count("fragment") == 7 && loaded.Location == "Asylum", "повторная загрузка");
        Check(loaded.Has("witness_saved") && loaded.Restored.Contains("asylum_bridge") && !loaded.Claim("monster_1"), "решения, объекты, награды");
        foreach (var broken in new[] { "{мусор", "[]", "", "{\"version\":99}" })
        {
            File.WriteAllText(path, broken);
            Check(SaveSystem.Read(path) == null, "повреждённое сохранение: " + broken);
        }
        File.WriteAllText(path, "{\"version\":1,\"location\":\"Nowhere\",\"itemIds\":[\"fake\",\"fragment\"],\"itemCounts\":[3]}");
        loaded.FromData(SaveSystem.Read(path));
        Check(loaded.Location == "Office" && loaded.Inventory.Items.Count == 0, "чужие данные отбрасываются");
        loaded.Reset();
        Check(loaded.Flags.Count == 0 && loaded.Cycles == 0 && !Of(loaded).HasUpgrade("stop_duration_1"), "новая игра сбрасывает прогресс");
        SaveSystem.Erase(path);
        Skip("достижения", "ещё не реализованы (P1)");
    }

    static void WorldSuite()
    {
        // Флаги, которые ставит код, а не объект сцены.
        var sources = new HashSet<string> { "faceless_defeated", "armored_defeated", "mechanism_passed", "boss_defeated", "alibi_solved",
            "machine_proven", "witness_resolved", "witness_saved", "cathedral_entered", "asylum_reached", "ending_chosen", "upgrades_seen", "looped" };
        var needed = new HashSet<string>();
        foreach (var location in SaveSystem.Locations)
        {
            var scene = EditorSceneManager.OpenScene($"Assets/World/Locations/{location}.unity", OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            T[] All<T>() where T : Component => roots.SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
            var items = All<Interactable>();
            Check(roots.Count(r => r.name == "SpawnPoint") == 1, location + ": один SpawnPoint");
            Check(items.Length > 0 && items.All(i => i.Body != null && i.prompt != ""), location + ": интерактивные объекты с коллайдером и подсказкой");
            Check(items.All(i => i.item == "" || ItemDb.Items.ContainsKey(i.item)), location + ": предметы существуют");
            Check(items.Where(i => i.kind == Interactable.Kind.Door).All(i => SaveSystem.IsLocation(i.target)), location + ": двери ведут в существующие локации");
            Check(All<Main>().Length == 0 && All<GameUI>().Length == 0 && All<StubPlayer>().Length == 0, location + ": без копий персонажа и интерфейса");
            Check(All<MonoBehaviour>().All(m => m != null), location + ": нет потерянных скриптов");
            if (All<EnemySpawn>().Length > 0)
                Check(All<NavMeshSurface>().Any(n => n.navMeshData != null), location + ": навигационная сетка");
            foreach (var i in items)
            {
                if (i.flag != "") sources.Add(i.flag);
                if (i.kind == Interactable.Kind.Echo) sources.Add("seen_" + i.echoId);
                needed.UnionWith(i.requires);
            }
            foreach (var f in All<FlagSwitch>()) needed.UnionWith((f.showWhen + "," + f.hideWhen).Split(',').Where(x => x != "" && x != "witness_lost"));
        }
        needed.UnionWith(Quests.All.SelectMany(q => q.stages).Select(stage => stage[0]));
        var orphan = needed.Where(f => !sources.Contains(f)).ToArray();
        Check(orphan.Length == 0, "каждый нужный флаг где-то ставится " + string.Join(", ", orphan));
        Check(EditorBuildSettings.scenes.Length == SaveSystem.Locations.Length + 2, "все сцены в списке сборки");
    }

    class FakePlayer : IPlayer
    {
        public float energy = 100;
        public bool reject, controls = true;
        public int restored;
        readonly HashSet<string> abilities = new HashSet<string> { "unlock_echo" };
        readonly HashSet<string> upgrades = new HashSet<string>();
        public bool ApplyUpgrade(string id) => !reject && upgrades.Add(id);
        public bool HasUpgrade(string id) => upgrades.Contains(id);
        public void UnlockAbility(string id) => abilities.Add(id);
        public bool HasAbility(string id) => abilities.Contains(id);
        public bool TrySpendTime(float amount) { if (amount > energy) return false; energy -= amount; return true; }
        public void RestoreTime(float amount) => energy += amount;
        public PlayerStats GetStats() => new PlayerStats { energy = energy };
        public void SetControlsEnabled(bool enabled) => controls = enabled;
        public void SpawnAt(Vector3 position, Quaternion rotation, bool restore) { if (restore) { restored++; energy = 100; } }
        public void ResetRun() { abilities.Clear(); abilities.Add("unlock_echo"); upgrades.Clear(); energy = 100; }
    }

    class FakeObject : ITemporalObject
    {
        public bool fail;
        bool done;
        public string ObjectId => "bridge";
        public string State => done ? "restored" : "broken";
        public bool CanRestore() => !done;
        public bool RestorePast() => !fail && (done = true);
    }
}

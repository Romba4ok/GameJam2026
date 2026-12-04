using System;
using System.Diagnostics;
using System.Linq;
using UnityEditor;
using Debug = UnityEngine.Debug;

// Общий запуск проверок без лишних зависимостей.
// Unity.exe -batchmode -quit -projectPath Game -executeMethod TestRunner.RunAll
public static class TestRunner
{
    static int passed, failed, skipped;

    [MenuItem("Thirteenth Hour/Запустить тесты")]
    public static void RunAll()
    {
        passed = failed = skipped = 0;
        var total = Stopwatch.StartNew();
        Group("gameplay", TimeTests.Suites.Concat(CombatTests.Suites).Concat(PlayerTests.Suites)
            .Concat(EnemyTests.Suites).Concat(TemporalObjectTests.Suites).ToArray());
        Group("story", StoryTests.Suites);
        Group("menu", MenuTests.Suites.Concat(BoardTests.Suites).Concat(UpgradeTests.Suites).ToArray());
        Group("expired", ExpiredTests.Suites);
        Debug.Log($"TESTS PASS {passed}, FAIL {failed}, SKIP {skipped}, CHECKS {passed + failed}, TIME {total.Elapsed.TotalSeconds:0.0}s");
        if (UnityEngine.Application.isBatchMode) EditorApplication.Exit(failed > 0 || passed == 0 ? 1 : 0);
    }

    static void Group(string group, (string name, Action run)[] suites)
    {
        int p = passed, f = failed;
        var time = Stopwatch.StartNew();
        foreach (var (name, run) in suites)
        {
            Debug.Log($"--- {group}/{name}");
            try { run(); }
            catch (Exception e) { Check(false, $"набор {name} упал: {e}"); }
        }
        Debug.Log($"SUITE {group}: PASS {passed - p}, FAIL {failed - f}, TIME {time.Elapsed.TotalSeconds:0.0}s");
    }

    public static void Check(bool condition, string title)
    {
        if (condition) passed++;
        else failed++;
        Debug.Log((condition ? "TEST PASS " : "TEST FAIL ") + title);
    }

    public static void Skip(string title, string reason)
    {
        skipped++;
        Debug.Log($"TEST SKIP {title}: {reason}");
    }
}

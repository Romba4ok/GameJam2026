using System;
using UnityEngine;
using static TestRunner;

public static class TemporalObjectTests
{
    public static (string, Action)[] Suites => new (string, Action)[] { ("temporal.restore", Restore) };

    static void Restore()
    {
        var p = TestWorld.Create("unlock_restore");
        var whole = TestWorld.Box(new Vector3(20, 1, 20), Vector3.one);
        var ruin = TestWorld.Box(new Vector3(24, 1, 20), Vector3.one);
        var thing = new GameObject("Temporal").AddComponent<TemporalObject>();
        thing.objectId = "test_bridge";
        thing.restored = whole;
        thing.broken = ruin;
        thing.Apply(false);
        bool Solid(float x) => Physics.Raycast(new Vector3(x, 5, 20), Vector3.down, out var hit, 4.4f) && hit.point.y > 1f;
        Check(thing.State == "broken" && !Solid(20) && Solid(24), "сломанное состояние: проход пуст, обломки на месте");

        var events = "";
        Action<string, string> changed = (id, state) => events += $"{id}:{state};";
        GameEvents.TemporalObjectChanged += changed;
        var story = new GameState { Player = p };
        p.ApplyUpgrade("efficiency_1");
        Check(story.Restore(thing, 15f, "restored_flag") && Mathf.Approximately(p.Energy, 48f), "восстановление стоит 15, с экономией 12");
        Check(thing.State == "restored" && Solid(20) && !Solid(24), "коллизии переключаются вместе с состоянием");
        Check(!story.Restore(thing, 15f, "restored_flag") && Mathf.Approximately(p.Energy, 48f), "повторного списания нет");
        Check(!thing.RestorePast() && events == "test_bridge:restored;", "событие смены состояния одно");
        GameEvents.TemporalObjectChanged -= changed;
        thing.Apply(false);
        Check(thing.CanRestore() && !Solid(20), "состояние можно вернуть при новой игре");
    }
}

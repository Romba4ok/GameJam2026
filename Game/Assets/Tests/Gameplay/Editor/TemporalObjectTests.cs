using System;
using UnityEngine;
using static TestRunner;

public static class TemporalObjectTests
{
    public static (string, Action)[] Suites => new (string, Action)[] { ("temporal.restore", Restore), ("temporal.mechanism", Mechanism), ("animation.flight", Fly) };

    // Взятая вещь летит дугой к цели и исчезает.
    static void Fly()
    {
        TestWorld.Create();
        var thing = new GameObject("thing").transform;
        var flight = Flight.Send(thing, () => new Vector3(2f, 0, 0), 0.5f);
        flight.Step(0.25f);
        Check(thing && thing.position.x > 0.7f && thing.position.y > 0.3f, "на полпути вещь в воздухе");
        flight.Step(0.3f);
        Check(!thing, "долетев, исчезает");
    }

    static void Restore()
    {
        var p = TestWorld.Create("unlock_restore");
        var whole = TestWorld.Box(new Vector3(20, 1, 20), Vector3.one);
        var ruin = TestWorld.Box(new Vector3(24, 1, 20), Vector3.one);
        var thing = new GameObject("Temporal").AddComponent<TemporalObject>();
        thing.objectId = "test_bridge";
        var span = new Bounds(Vector3.zero, new Vector3(3, 1, 6));
        Check(TemporalObject.FromSupport(span, new Vector3(0, 0, 3)) < 0.01f && TemporalObject.FromSupport(span, Vector3.zero) > 0.99f, "доски встают от опор к середине пролёта");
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

    // Механизм с собственным временем: цикл, остановка, локальная перемотка, закрепление.
    static void Mechanism()
    {
        var p = TestWorld.Create("unlock_stop", "unlock_restore");
        var root = new GameObject("Lift");
        var part = TestWorld.Box(Vector3.zero, Vector3.one).transform;
        part.SetParent(root.transform, true);
        var m = root.AddComponent<LoopMechanism>();
        m.objectId = "test_lift";
        m.part = part;
        m.positions = new[] { Vector3.zero, new Vector3(0, 2, 0), new Vector3(0, 4, 0) };
        m.holds = new[] { 0.5f, 0.1f, 0.5f };
        m.moves = new[] { 1f, 1f, 1f };
        m.lockable = 1;
        m.tolerance = 0.15f;
        m.rewindSpeed = 0.3f;
        m.Init();
        Check(m.Pose == 0 && part.position.y == 0, "начальное положение");
        Check(!m.StartLocalRewind(3f), "без прожитого перематывать нечего");
        TestWorld.Run(p, 2.2f, dt => m.Tick(dt));
        Check(m.Pose > 1.5f, $"механизм идёт по циклу (положение {m.Pose:0.00})");
        Check(!m.TryLock(1), "мимо среднего положения закрепить нельзя");
        Check(m.StartLocalRewind(3f) && m.Reversing, "локальная перемотка запущена");
        var before = p.transform.position;
        float seen = 9;
        for (var i = 0; i < 400 && !m.Near(1); i++) { p.Tick(TestWorld.Dt); m.Tick(TestWorld.Dt); seen = Mathf.Min(seen, m.Pose); }
        Check(m.Near(1) && m.Reversing, "перемотка возвращает механизм к среднему положению");
        Check(Vector3.Distance(before, p.transform.position) < 0.01f, "мир и персонаж не перематываются");
        Check(m.TryLock(1) && m.Locked == 1 && Mathf.Abs(part.position.y - 2f) < 0.4f, "закреплён у средней защёлки");
        TestWorld.Run(p, 3f, dt => m.Tick(dt));
        Check(m.Locked == 1 && Mathf.Abs(part.position.y - 2f) < 0.4f, "закреплённый не двигается");

        var gate = new GameObject("Gate").AddComponent<LoopMechanism>();
        gate.positions = new[] { Vector3.zero, Vector3.up * 3 };
        gate.holds = new[] { 3f, 0.6f };
        gate.moves = new[] { 0.25f, 0.3f };
        gate.lockable = 1;
        gate.Init();
        for (var i = 0; i < 400 && !gate.Near(1); i++) gate.Tick(TestWorld.Dt);
        Check(!gate.TryLock(1), "открытую решётку не закрепить, пока время идёт");
        Check(p.TryStopTime() && gate.Frozen, "время остановлено");
        var pose = gate.Pose;
        TestWorld.Run(p, 1f, dt => gate.Tick(dt));
        Check(gate.Pose == pose && gate.TryLock(1), "остановленная решётка стоит и закрепляется");
        TimeController.Clear();
    }
}

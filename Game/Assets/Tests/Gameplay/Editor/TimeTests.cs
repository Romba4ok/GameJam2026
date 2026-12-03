using System;
using UnityEngine;
using static TestRunner;

public static class TimeTests
{
    public static (string, Action)[] Suites => new (string, Action)[]
    {
        ("time.stop", Stop), ("time.rewind", Rewind), ("time.sacrifice", Sacrifice), ("time.clear", Clear), ("time.upgrades", Upgrades),
    };

    static void Stop()
    {
        var p = TestWorld.Create();
        Check(!p.TryStopTime() && p.Energy == 60f, "заблокированную остановку не включить и не оплатить");
        Check(!p.TrySlowTime() && !p.TryRewind(), "замедление и перемотка тоже закрыты до разблокировки");
        p.UnlockAbility("unlock_stop");
        Check(p.TryStopTime() && Mathf.Approximately(p.Energy, 48f), "остановка после разблокировки стоит 12");
        Check(!p.TryStopTime() && Mathf.Approximately(p.Energy, 48f), "повторное нажатие во время остановки не списывает");
        Check(!p.TrySpendTime(1000f) && !p.TrySpendTime(-5f) && p.Energy >= 0, "энергию нельзя увести в минус или накрутить");
        p.DrainTime(1000f);
        Check(p.Energy == 0f, "вытягивание энергии останавливается на нуле");
        p.RestoreTime(1000f);
        Check(p.Energy == p.MaxEnergy, "энергия не выше максимума");

        TimeController.Clear();
        var enemy = TestWorld.Enemy<Faceless>("faceless", new Vector3(0, 0, 7));
        var blade = new GameObject("Trap").AddComponent<Trap>();
        blade.transform.position = new Vector3(12, 1, 12);
        blade.Tick(0.1f, p);
        p.TryStopTime();
        var enemyAt = enemy.transform.position;
        var bladeAt = blade.transform.position;
        var from = p.transform.position;
        TestWorld.Run(p, 1f, dt => { enemy.Tick(dt, p); blade.Tick(dt, p); p.Move(Vector3.right, false, dt); });
        Check(enemy.transform.position == enemyAt, "остановленный противник не двигается");
        Check(blade.transform.position == bladeAt, "остановленная ловушка не двигается");
        Check(p.transform.position.x > from.x + 3f, "персонаж ходит, пока противники стоят");
        TestWorld.Run(p, 3f, dt => { enemy.Tick(dt, p); blade.Tick(dt, p); });
        Check(!TimeController.Stopped && enemy.transform.position != enemyAt && blade.transform.position != bladeAt, "после остановки всё продолжает действовать");

        p = TestWorld.Create("unlock_slow");
        var slow = TestWorld.Enemy<Faceless>("faceless", new Vector3(0, 0, 9));
        TestWorld.Run(p, 1f, dt => slow.Tick(dt, p));
        var normal = 9f - slow.transform.position.z;
        slow.transform.position = new Vector3(0, 0, 9);
        Physics.SyncTransforms();
        Check(p.TrySlowTime() && Mathf.Approximately(p.Energy, 50f), "замедление стоит 10");
        TestWorld.Run(p, 1f, dt => slow.Tick(dt, p));
        var slowed = 9f - slow.transform.position.z;
        Check(slowed > 0 && slowed < normal * 0.6f, $"замедленный враг идёт медленнее ({slowed:0.00} против {normal:0.00})");
    }

    static void Rewind()
    {
        var p = TestWorld.Create("unlock_rewind");
        TestWorld.Run(p, 0.5f);
        var start = p.transform.position;
        TestWorld.Walk(p, Vector3.forward, 1.5f);
        p.TakeDamage(30f);
        p.Fire(p.transform.position + Vector3.forward * 20f + Vector3.up * 1.4f);
        var ammo = p.Gun.Ammo;
        TestWorld.Run(p, 0.2f);
        Check(p.TryRewind(), "перемотка срабатывает");
        Check(Vector3.Distance(p.transform.position, start) < 0.6f, $"позиция возвращена ({p.transform.position})");
        Check(p.Health == 100f, "здоровье, отнятое противником, вернулось");
        Check(p.Gun.Ammo == ammo && ammo == 5, "потраченные патроны не возвращаются");
        Check(Mathf.Approximately(p.Energy, 42f), "энергия за перемотку списана и не возвращается");

        p = TestWorld.Create("unlock_rewind");
        TestWorld.Run(p, 0.3f);
        TestWorld.Walk(p, Vector3.forward, 2f);
        var wall = TestWorld.Box(new Vector3(0, 1.5f, 1.5f), new Vector3(6, 3, 3.4f));
        Check(p.TryRewind(), "перемотка находит свободную точку в истории");
        var overlap = wall.GetComponent<Collider>().bounds.Intersects(p.GetComponent<CharacterController>().bounds);
        Check(!overlap && p.transform.position.z > 3f, $"перемотка не переносит внутрь стены (z = {p.transform.position.z:0.0})");
    }

    static void Sacrifice()
    {
        var p = TestWorld.Create("unlock_rewind");
        Check(!p.TrySacrifice() && p.Health == 100f, "при полной энергии жертва запрещена");
        p.TrySpendTime(40f);
        TestWorld.Run(p, 0.5f);
        var used = 0;
        Action<int> count = amount => used += amount;
        GameEvents.SacrificeUsed += count;
        Check(p.TrySacrifice() && p.Health == 80f && Mathf.Approximately(p.Energy, 40f), "жертва: -20 здоровья, +20 энергии");
        GameEvents.SacrificeUsed -= count;
        Check(used == 20, "событие жертвы отправлено");
        TestWorld.Run(p, 0.4f);
        Check(p.TryRewind() && p.Health == 80f, "перемотка не отменяет жертву");
        p.TakeDamage(30f);
        TestWorld.Run(p, 0.4f);
        p.RestoreTime(100f);
        Check(p.TryRewind() && p.Health <= 80f, "урон поверх жертвы возвращается не выше отданного");
        p.TakeDamage(p.Health - 15f);
        p.DrainTime(100f);
        Check(!p.TrySacrifice() && !p.IsDead, "жертва не может убить");
        p = TestWorld.Create();
        p.ApplyUpgrade("sacrifice_1");
        p.DrainTime(100f);
        Check(p.TrySacrifice() && Mathf.Approximately(p.Energy, 30f), "sacrifice_1 даёт 30 энергии");
    }

    static void Clear()
    {
        var p = TestWorld.Create("unlock_rewind", "unlock_stop");
        TestWorld.Walk(p, Vector3.forward, 1f);
        p.SpawnAt(new Vector3(5, 0.05f, 5), Quaternion.identity, false);
        Check(!p.TryRewind() && p.Energy == 60f, "после перехода история пуста и энергия не списана");
        p.TryStopTime();
        p.SpawnAt(p.transform.position, Quaternion.identity, false);
        Check(!TimeController.Stopped, "переход снимает временные эффекты");
        p.TryStopTime();
        p.ApplySlow(5f);
        p.TakeDamage(1000f);
        Check(p.IsDead && !TimeController.Stopped && !p.Slowed, "смерть завершает временные эффекты");
        Check(!p.TryRewind() && !p.TryStopTime() && !p.TrySacrifice(), "мёртвый не пользуется временем");
    }

    static void Upgrades()
    {
        var p = TestWorld.Create("unlock_stop");
        Check(p.StopDuration == 2f && p.RewindDepth == 3f, "базовые остановка 2 с и перемотка 3 с");
        p.ApplyUpgrade("stop_duration_1");
        p.ApplyUpgrade("rewind_depth_1");
        Check(p.StopDuration == 4f && p.RewindDepth == 5f, "первый уровень: 4 с и 5 с");
        p.ApplyUpgrade("stop_duration_2");
        p.ApplyUpgrade("rewind_depth_2");
        Check(p.StopDuration == 6f && p.RewindDepth == 8f, "второй уровень: 6 с и 8 с");
        p.ApplyUpgrade("capacity_1");
        Check(p.MaxEnergy == 80f, "capacity_1: запас +20");
        p.ApplyUpgrade("efficiency_1");
        var before = p.Energy;
        p.TryStopTime();
        Check(Mathf.Abs(before - p.Energy - 9.6f) < 0.01f && TimeController.StopLeft == 6f, "efficiency_1: остановка дешевле на 20%");
    }
}

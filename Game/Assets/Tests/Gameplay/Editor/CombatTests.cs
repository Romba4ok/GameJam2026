using System;
using UnityEngine;
using static TestRunner;

public static class CombatTests
{
    public static (string, Action)[] Suites => new (string, Action)[]
    {
        ("combat.shooting", Shooting), ("combat.ricochet", Ricochet), ("combat.temporal", Temporal), ("combat.boss", Boss), ("combat.boss_platform", BossPlatform),
    };

    static void Shooting()
    {
        var p = TestWorld.Create();
        var enemy = TestWorld.Enemy<Faceless>("faceless", new Vector3(0, 0, 8), "faceless_t");
        int rewards = 0, deaths = 0;
        var rewardId = "";
        Action<string, int, string> collected = (kind, amount, id) => { rewards++; rewardId = id; };
        Action<string> defeated = id => deaths++;
        GameEvents.MemoryCollected += collected;
        GameEvents.EnemyDefeated += defeated;

        TestWorld.Shoot(p, enemy.Centre);
        Check(enemy.Health == 50f && p.Gun.Ammo == 5, "выстрел ранит и тратит патрон");
        Check(p.Energy == 60f, "обычный выстрел не тратит энергию");
        Check(p.TakeDamage(10f) && p.Health == 90f, "персонаж получает урон");
        Check(p.Fire(enemy.Centre) == null && p.Gun.Ammo == 5, "темп стрельбы ограничен");
        p.DrainTime(30f);
        TestWorld.Shoot(p, enemy.Centre);
        TestWorld.Shoot(p, enemy.Centre);
        Check(enemy.IsDead && deaths == 1, "противник умирает один раз");
        Check(p.Energy > 30f, "победа возвращает энергию");
        Check(!enemy.Hit(25f, Vector3.zero, false, BulletKind.Normal) && deaths == 1, "мёртвого не добить повторно");

        var pickup = UnityEngine.Object.FindFirstObjectByType<MemoryPickup>();
        Check(pickup != null && pickup.rewardId == "memory:faceless_t", "одна награда со стабильным идентификатором");
        for (var i = 0; i < 300 && !pickup.Taken; i++) pickup.Tick(TestWorld.Dt, p);
        Check(rewards == 1 && rewardId == "memory:faceless_t", "воспоминание долетает и собирается один раз");
        GameEvents.MemoryCollected -= collected;
        GameEvents.EnemyDefeated -= defeated;

        p = TestWorld.Create();
        var far = new Vector3(0, 1.4f, 30);
        for (var i = 0; i < 6; i++) TestWorld.Shoot(p, far);
        var start = GameplayConfig.Current.reserve;
        Check(p.Gun.Ammo == 0 && p.Gun.Reserve == start, "барабан на шесть патронов");
        Check(p.Reload() && p.Fire(far) == null, "во время перезарядки не стрелять");
        TestWorld.Run(p, 1.6f);
        Check(p.Gun.Ammo == 6 && p.Gun.Reserve == start - 6, "перезарядка берёт из резерва");
        for (var i = 0; i < 60; i++)
        {
            TestWorld.Shoot(p, far);
            if (p.Gun.Ammo == 0) { p.Reload(); TestWorld.Run(p, 1.6f); }
        }
        TestWorld.Run(p, 1f);
        Check(p.Gun.Ammo == 0 && p.Gun.Reserve == 0 && p.Fire(far) == null && !p.Reload(), "без патронов стрелять нечем");
        p.SpawnAt(p.transform.position, Quaternion.identity, true);
        Check(p.Gun.Ammo == 0 && p.Gun.Reserve == 0, "телепортация и возрождение не выдают патроны");
        p.Resupply();
        Check(p.Gun.Reserve == 6, "якорь добирает только на один барабан");
        p.Resupply();
        Check(p.Gun.Reserve == 6, "повторно якорь патронов не копит");
        Check(p.Gun.Take(100) == GameplayConfig.Current.reserveMax - 6 && p.Gun.Take(6) == 0, "найденные патроны помещаются только до предела");

        // Трость: бьёт того, кто перед героем, в миг удара, а за спиной не достаёт.
        p = TestWorld.Create();
        var ahead = TestWorld.Enemy<Faceless>("faceless", new Vector3(0, 0, 1.5f));
        var behind = TestWorld.Enemy<Faceless>("faceless", new Vector3(0, 0, -2.5f), "faceless_back");
        var hp = ahead.Health;
        p.Armed = false;
        Check(p.Strike() && !p.Strike() && ahead.Health == hp, "замах тростью: урон не сразу и повторно не начать");
        TestWorld.Run(p, 1f);
        Check(ahead.Health == hp - GameplayConfig.Current.caneDamage && behind.Health == hp, "трость ранит переднего один раз, заднего не достаёт");
        Check(!p.Striking && p.Fire(far) == null, "без револьвера трость есть, а выстрела нет");
        var armored = TestWorld.Enemy<Clockwork>("clockwork", new Vector3(0, 0, 30), "clockwork_armored");
        var full = armored.Health;
        Check(!armored.CoreOpen && !armored.Hit(25f, armored.Centre, false, BulletKind.Normal) && armored.Bash(20f, armored.Centre) && armored.Health == full - 10f,
            "закрытую броню Часового пуля не берёт, а трость пробивает вполсилы");
    }

    static void Ricochet()
    {
        var p = TestWorld.Create();
        TestWorld.Box(new Vector3(5.5f, 1.5f, 5), new Vector3(1, 3, 20)).AddComponent<RicochetSurface>();
        var origin = new Vector3(0, 1.4f, 0);
        var direction = new Vector3(1, 0, 1).normalized;
        var shot = Ballistics.Fire(origin, direction, 25f, 1, 40f, BulletKind.Normal, p.transform);
        var reflected = (shot.path[2] - shot.path[1]).normalized;
        Check(shot.bounces == 1 && Vector3.Distance(reflected, new Vector3(-1, 0, 1).normalized) < 0.01f, $"отражение меняет направление ({reflected})");

        var enemy = TestWorld.Enemy<Faceless>("faceless", new Vector3(0, 0, 10), "faceless_r");
        var kills = 0;
        Action count = () => kills++;
        GameEvents.RicochetKill += count;
        shot = Ballistics.Fire(origin, direction, 100f, 1, 40f, BulletKind.Normal, p.transform);
        GameEvents.RicochetKill -= count;
        Check(shot.bounces == 1 && shot.killed && kills == 1, "убийство отскоком замечено");

        p = TestWorld.Create();
        TestWorld.Box(new Vector3(4, 1.5f, 0), new Vector3(1, 3, 4)).AddComponent<RicochetSurface>();
        TestWorld.Box(new Vector3(-4, 1.5f, 0), new Vector3(1, 3, 4)).AddComponent<RicochetSurface>();
        shot = Ballistics.Fire(origin, Vector3.right, 25f, 1, 500f, BulletKind.Normal, p.transform);
        Check(shot.bounces == 1 && shot.path.Count == 3, "без улучшения одно отражение, бесконечного цикла нет");
        shot = Ballistics.Fire(origin, Vector3.right, 25f, 2, 500f, BulletKind.Normal, p.transform);
        Check(shot.bounces == 2 && shot.path.Count == 4 && p.Health == 100f, "с улучшением два отражения, стрелок не ранен");

        p = TestWorld.Create();
        TestWorld.Box(new Vector3(5.5f, 1.5f, 5), new Vector3(1, 3, 20));
        shot = Ballistics.Fire(origin, direction, 25f, 1, 40f, BulletKind.Normal, p.transform);
        Check(shot.bounces == 0 && shot.path.Count == 2, "от обычной стены пуля не отскакивает");

        p = TestWorld.Create();
        p.ApplyUpgrade("ricochet_1");
        TestWorld.Box(new Vector3(0, 1.5f, 8.5f), new Vector3(10, 3, 1)).AddComponent<RicochetSurface>();
        TestWorld.Box(new Vector3(0, 1.5f, -8.5f), new Vector3(10, 3, 1)).AddComponent<RicochetSurface>();
        TestWorld.Run(p, 0.5f);
        Check(p.Fire(new Vector3(0, 1.4f, 8)).bounces == 2, "ricochet_1 добавляет отражение револьверу");
    }

    static void Temporal()
    {
        var p = TestWorld.Create();
        var enemy = TestWorld.Enemy<Faceless>("faceless", new Vector3(0, 0, 8));
        p.CycleAmmo();
        Check(p.AmmoMode == BulletKind.Normal, "без улучшения временных пуль нет");
        p.ApplyUpgrade("temporal_bullet_1");
        p.CycleAmmo();
        TestWorld.Shoot(p, enemy.Centre);
        Check(p.AmmoMode == BulletKind.Slow && enemy.Clock.State == TimeAffected.TimeState.Slowed && Mathf.Approximately(p.Energy, 56f), "замедляющая пуля стоит 4 энергии");
        p.ApplyUpgrade("temporal_bullet_2");
        p.CycleAmmo();
        TestWorld.Shoot(p, enemy.Centre);
        Check(p.AmmoMode == BulletKind.Freeze && enemy.Clock.Frozen, "замораживающая пуля останавливает цель");
        for (var i = 0; i < 120; i++) enemy.Tick(TestWorld.Dt, p);
        Check(!enemy.Clock.Frozen, "заморозка пулей проходит");

        p = TestWorld.Create();
        Check(!p.TryEchoShot(), "эхо выстрела требует улучшения");
        p.ApplyUpgrade("echo_shot_1");
        enemy = TestWorld.Enemy<Faceless>("faceless", new Vector3(0, 0, 8));
        TestWorld.Shoot(p, enemy.Centre);
        Check(p.TryEchoShot() && enemy.Health == 25f && p.Gun.Ammo == 5 && Mathf.Approximately(p.Energy, 52f), "эхо повторяет выстрел за энергию без патрона");
        Check(!p.TryEchoShot() && enemy.Health == 25f, "эхо не порождает новое эхо");

        p = TestWorld.Create("unlock_stop");
        var bullet = Projectile.Spawn(new Vector3(0, 1.1f, 6), Vector3.back * 10f, 12f, null);
        p.TryStopTime();
        var at = bullet.transform.position;
        TestWorld.Run(p, 1f, dt => { if (!bullet.Spent) bullet.Tick(dt, p); });
        Check(!bullet.Spent && bullet.transform.position == at && p.Health == 100f, "вражеская пуля замирает");
        TestWorld.Run(p, 2f, dt => { if (bullet != null && !bullet.Spent) bullet.Tick(dt, p); });
        Check(p.Health == 88f, "после остановки пуля долетает и ранит один раз");

        p = TestWorld.Create();
        var zone = DangerZone.Spawn(Vector3.zero, 2f, 0.5f, 18f);
        p.Dodge(Vector3.right);
        Check(!p.TakeDamage(50f) && p.Health == 100f, "во время уклонения урон не проходит");
        TestWorld.Run(p, 1f, dt => { if (zone != null && !zone.Spent) zone.Tick(dt, p); });
        Check(p.Health == 82f, "опасная зона бьёт после предупреждения");
    }

    static void Boss()
    {
        var p = TestWorld.Create("unlock_stop");
        var boss = TestWorld.Enemy<Doppelganger>("doppelganger", new Vector3(0, 0, 14), "doppelganger");
        int wins = 0, broken = 0;
        Action<string> won = id => { if (id == "doppelganger") wins++; };
        Action<int> anchorDown = i => broken++;
        GameEvents.BossDefeated += won;
        GameEvents.AnchorDestroyed += anchorDown;

        boss.Tick(TestWorld.Dt, null);
        Check(boss.Anchors.Count == 3 && boss.Phase == 1 && boss.Shielded && boss.Anchors[0].Active && !boss.Anchors[1].Active, "три якоря, работает первый");
        var health = boss.Health;
        var warned = 0;
        for (; warned < 400 && boss.Ready < 0.5f; warned++) boss.Tick(TestWorld.Dt, p);
        Check(warned * TestWorld.Dt > 1f && warned < 400, "перед выстрелом ствол заранее разгорается: " + (warned * TestWorld.Dt).ToString("0.00") + " с");
        Check(!boss.Hit(500f, boss.Centre, false, BulletKind.Normal) && boss.Health == health, "Первого Артура не ранить пулей");
        var a1 = boss.Anchors[0];
        var a2 = boss.Anchors[1];
        var a3 = boss.Anchors[2];
        Check(!a2.Hit(500f, a2.transform.position, false, BulletKind.Normal) && !a2.IsDead, "очередь якорей: второй закрыт");

        // I: защита раскрывается на миг. Остановка времени держит её открытой.
        TestWorld.Run(p, 1.2f, dt => a1.Tick(dt));
        Check(!a1.ShieldOpen && !a1.Hit(50f, Vector3.zero, false, BulletKind.Normal), "закрытую защиту не пробить");
        for (var i = 0; i < 400 && !a1.ShieldOpen; i++) { p.Tick(TestWorld.Dt); a1.Tick(TestWorld.Dt); }
        Check(a1.ShieldOpen && p.TryStopTime(), "защита раскрылась, время остановлено");
        TestWorld.Run(p, 1.5f, dt => a1.Tick(dt));
        Check(a1.ShieldOpen, "в остановленном времени защита не закрывается");
        a1.Hit(50f, Vector3.zero, false, BulletKind.Normal);
        Check(a1.IsDead && broken == 1 && boss.Phase == 2 && a2.Active, "первый якорь разбит, работает второй");

        // II: на арене открыт только в остановленном времени (в соборе — отключается с площадки).
        TestWorld.Run(p, 6f, dt => a2.Tick(dt));
        Check(!TimeController.Stopped && !a2.Hit(50f, Vector3.zero, false, BulletKind.Normal), "второй якорь не пробить в обычном времени");
        a2.PlatformMode = true;
        TimeController.Stop(3f);
        Check(!a2.Hit(50f, Vector3.zero, false, BulletKind.Normal), "якорь площадки пуля не берёт");
        a2.PlatformMode = false;
        Check(a2.Hit(50f, Vector3.zero, false, BulletKind.Normal) && a2.IsDead && boss.Phase == 3 && a3.Active, "второй якорь разбит");
        TimeController.Clear();

        // III: открыт, пока Элеонора держит заслонку; попытка повторяется.
        Check(!a3.ShieldOpen && !a3.Hit(50f, Vector3.zero, false, BulletKind.Normal), "без Элеоноры третий якорь закрыт");
        for (var i = 0; i < 400 && !a3.ShieldOpen; i++) { boss.Tick(TestWorld.Dt, null); a3.Tick(TestWorld.Dt); }
        Check(a3.ShieldOpen, "Элеонора открыла заслонку");
        for (var i = 0; i < 400 && a3.ShieldOpen; i++) { boss.Tick(TestWorld.Dt, null); a3.Tick(TestWorld.Dt); }
        Check(!a3.ShieldOpen && !boss.IsDead, "заслонка закрылась: промах не проигрыш");
        for (var i = 0; i < 800 && !a3.ShieldOpen; i++) { boss.Tick(TestWorld.Dt, null); a3.Tick(TestWorld.Dt); }
        Check(a3.ShieldOpen, "Элеонора открывает заслонку снова");
        a3.Hit(50f, Vector3.zero, false, BulletKind.Normal);
        Check(a3.IsDead && broken == 3 && boss.IsDead && wins == 1, "три якоря: Первый Артур остановлен, победа один раз");
        GameEvents.BossDefeated -= won;
        GameEvents.AnchorDestroyed -= anchorDown;
    }

    static void BossPlatform()
    {
        var anchor = BossAnchor.Spawn(Vector3.zero, 2);
        anchor.Active = true;
        anchor.PlatformMode = true;
        Check(!anchor.Hit(500f, Vector3.zero, false, BulletKind.Normal) && !anchor.IsDead, "якорь площадки не пробить");
        Check(anchor.Disable() && anchor.IsDead && !anchor.Disable(), "якорь отключается руками один раз");
    }
}

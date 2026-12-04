using System;
using System.Linq;
using UnityEngine;
using static TestRunner;

public static class PlayerTests
{
    public static (string, Action)[] Suites => new (string, Action)[] { ("player.upgrades", Upgrades), ("player.life", Life), ("player.models", Models) };

    static void Upgrades()
    {
        var p = TestWorld.Create();
        Check(Progression.All.All(u => p.ApplyUpgrade(u.id) && p.HasUpgrade(u.id)), "каждое улучшение применяется");
        Check(Progression.All.All(u => !p.ApplyUpgrade(u.id)), "повторно не применяется");
        Check(!p.ApplyUpgrade("nonsense") && !p.HasUpgrade("nonsense"), "неизвестное улучшение отклоняется");
        Check(p.HasAbility("unlock_echo") && !p.HasAbility("unlock_stop"), "в начале открыто только эхо");
        var unlocked = 0;
        Action<string> count = id => unlocked++;
        GameEvents.AbilityUnlocked += count;
        p.UnlockAbility("unlock_stop");
        p.UnlockAbility("unlock_stop");
        GameEvents.AbilityUnlocked -= count;
        Check(unlocked == 1, "событие разблокировки один раз");
    }

    static void Models()
    {
        var p = TestWorld.Create();
        var c = GameplayConfig.Current;
        Check(c.revolverModel && c.ammoNormal && c.ammoTemporal && c.ammoEcho, "модели револьвера и патронов подключены");
        int Loaded() => p.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("Round_"));
        p.Model.Animate(0, true, false, false, p.Gun, 1f);
        Check(p.Model.Muzzle.name == "Muzzle" && p.Model.Muzzle.position.z > 0.75f && p.Model.Muzzle.position.y > 1.36f,
            "в поднятой руке дуло смотрит вперёд, револьвер не перевёрнут: " + p.Model.Muzzle.position);
        Check(Loaded() == 6, "в барабане видно 6 патронов");
        Transform Bone(string name) => p.GetComponentsInChildren<Transform>().First(t => t.name == name);
        Check(Bone("LeftHand").position.y < Bone("LeftUpperArm").position.y - 0.35f, "герой не стоит в позе T: свободная рука опущена");
        Check(Bone("RightHand").position.z > Bone("RightUpperArm").position.z + 0.35f, "при прицеле правая рука вытянута вперёд");
        TestWorld.Shoot(p, new Vector3(0, 1.4f, 20));
        p.Model.Animate(0, true, false, false, p.Gun, 1f);
        Check(Loaded() == 5, "после выстрела патронов на один меньше");
    }

    static void Life()
    {
        var p = TestWorld.Create("unlock_stop");
        var stats = p.GetStats();
        Check(stats.health == 100 && stats.maxHealth == 100 && stats.energy == 60 && stats.maxEnergy == 60 && stats.ammo == 6 && stats.reserveAmmo == 36,
            "начальные характеристики");
        var changes = 0;
        Action<PlayerStats> changed = s => changes++;
        GameEvents.PlayerStatsChanged += changed;
        p.TakeDamage(10f);
        p.Tick(TestWorld.Dt);
        p.Tick(TestWorld.Dt);
        GameEvents.PlayerStatsChanged -= changed;
        Check(changes == 1, "изменение характеристик сообщается один раз");

        var deaths = 0;
        Action died = () => deaths++;
        GameEvents.PlayerDied += died;
        p.ApplyUpgrade("capacity_1");
        p.TakeDamage(500f);
        p.TakeDamage(500f);
        GameEvents.PlayerDied -= died;
        Check(p.IsDead && p.Health == 0 && deaths == 1, "смерть сообщается один раз");
        p.SpawnAt(new Vector3(3, 0.05f, 3), Quaternion.identity, false);
        Check(p.IsDead, "переход без восстановления не оживляет");
        p.SpawnAt(new Vector3(3, 0.05f, 3), Quaternion.identity, true);
        Check(!p.IsDead && p.Health == 100f && p.Energy == 80f && p.HasUpgrade("capacity_1") && p.HasAbility("unlock_stop"),
            "возрождение восстанавливает силы и сохраняет улучшения");

        p.SetControlsEnabled(false);
        var enemy = TestWorld.Enemy<Faceless>("faceless", new Vector3(3, 0, 4.5f));
        TestWorld.Run(p, 3f, dt => enemy.Tick(dt, p));
        Check(!p.InPlay && p.Health == 100f, "при открытом меню враги не нападают");
        p.SetControlsEnabled(true);
        TestWorld.Run(p, 3f, dt => enemy.Tick(dt, p));
        Check(p.InPlay && p.Health < 100f, "после закрытия меню бой продолжается");

        p.TrySpendTime(5f);
        p.ResetRun();
        Check(p.Health == 100f && p.Energy == 60f && p.Gun.Ammo == 6 && p.Gun.Reserve == 36 && !p.HasUpgrade("capacity_1")
              && !p.HasAbility("unlock_stop") && p.HasAbility("unlock_echo") && p.AmmoMode == BulletKind.Normal, "новая игра сбрасывает всё");
        Check(Controls.Map.Count == 22 && Controls.Map.Values.Distinct().Count() == 22, "22 действия без повторяющихся клавиш");
    }
}

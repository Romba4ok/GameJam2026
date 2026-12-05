using System;
using System.Linq;
using UnityEngine;
using static TestRunner;

public static class PlayerTests
{
    public static (string, Action)[] Suites => new (string, Action)[] { ("player.upgrades", Upgrades), ("player.life", Life), ("player.models", Models), ("player.dash", Dash), ("animation.people", People), ("animation.soles", Soles), ("animation.cane", Cane), ("animation.hands", Hands), ("animation.pupil", Pupil), ("animation.hero", Hero), ("animation.step", Steps), ("mechanism.threshold", Threshold), ("mechanism.shutter", Shutter) };

    // Человек шагает по тому, как сдвинулся корень; остановленное время замораживает позу.
    static void People()
    {
        var root = new GameObject("walker").transform;
        var pose = new GameObject("Pose").transform;
        pose.SetParent(root, false);
        Transform Limb(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(pose, false);
            return t;
        }
        Transform leg = Limb("Leg_L"), arm = Limb("Arm_R");
        var life = pose.gameObject.AddComponent<Lively>();
        life.Step(0.05f, null, false);
        var widest = 0f;
        for (var i = 0; i < 40; i++)
        {
            root.position += Vector3.forward * 0.05f;
            life.Step(0.05f, null, false);
            widest = Mathf.Max(widest, Quaternion.Angle(leg.localRotation, Quaternion.identity));
        }
        Check(widest > 12f, "идущий переставляет ноги: " + widest.ToString("0"));
        var held = leg.localRotation;
        root.position += Vector3.forward * 0.1f;
        life.Step(0f, null, false);
        Check(leg.localRotation == held, "в остановленном времени поза замерла");
        for (var i = 0; i < 40; i++) life.Step(0.05f, null, false);
        Check(Quaternion.Angle(leg.localRotation, Quaternion.identity) < 1f, "на месте ноги стоят прямо");
        life.Offer = 70f;
        life.Step(0.05f, null, false);
        Check(Mathf.Abs(Quaternion.Angle(arm.localRotation, Quaternion.identity) - 70f) < 6f, "сцена протягивает правую руку");
        for (var i = 0; i < 30; i++) life.Step(0.05f, new Vector3(2f, 0, 0), false);
        Check(pose.forward.x > 0.4f, "поворачивается к герою рядом");
        UnityEngine.Object.DestroyImmediate(root.gameObject);
    }

    // Нога без колена: пока стопа внизу, она стоит на месте, а тело проходит над ней.
    static void Soles()
    {
        Sole(1f / 60f);
        Sole(1f / 30f);
    }

    static void Sole(float dt)
    {
        var root = new GameObject("walker").transform;
        var pose = new GameObject("Pose").transform;
        pose.SetParent(root, false);
        var leg = new GameObject("Leg_L").transform;
        leg.SetParent(pose, false);
        leg.localPosition = new Vector3(-0.12f, 0.8f, 0);
        var life = pose.gameObject.AddComponent<Lively>();
        life.manner = "heavy";
        life.Step(dt, null, false);
        var rate = " (" + Mathf.RoundToInt(1f / dt) + " кадров/с)";
        float slip = 0, path = 0;
        var was = Vector3.zero;
        var stood = false;
        var step = 0.85f * dt; // шаг патруля: 0,85 м/с
        for (var i = 0; i < 6f / dt; i++)
        {
            root.position += Vector3.forward * step;
            life.Step(dt, null, false);
            var foot = leg.position - leg.up * 0.8f;
            var down = i > 0.6f / dt && foot.y < 0.012f;
            if (down && stood) { slip += Mathf.Abs(foot.z - was.z); path += step; }
            stood = down;
            was = foot;
        }
        Check(path > 1f, "стопа подолгу стоит на полу: " + path.ToString("0.00") + " м хода" + rate);
        Check(slip < path * 0.2f, "опорная стопа почти не скользит: " + slip.ToString("0.00") + " из " + path.ToString("0.00") + " м" + rate);
        UnityEngine.Object.DestroyImmediate(root.gameObject);
    }

    // Ученик в петле дёргает руками по кругу, спасённый лежит спокойно.
    static void Pupil()
    {
        var root = new GameObject("bed").transform;
        var pose = new GameObject("Pose").transform;
        pose.SetParent(root, false);
        var arm = new GameObject("Arm_R").transform;
        arm.SetParent(pose, false);
        var life = pose.gameObject.AddComponent<Lively>();
        life.manner = "bed";
        float Widest()
        {
            life.Step(0.05f, null, false);
            var first = arm.localRotation;
            var widest = 0f;
            for (var i = 0; i < 60; i++)
            {
                life.Step(0.05f, null, false);
                widest = Mathf.Max(widest, Quaternion.Angle(first, arm.localRotation));
            }
            return widest;
        }
        var looped = Widest();
        life.Calm = true;
        var calm = Widest();
        Check(looped > 12f && calm < 1f, "петля заметно дёргает руки, после спасения они лежат: " + looped.ToString("0") + " и " + calm.ToString("0.0"));
        UnityEngine.Object.DestroyImmediate(root.gameObject);
    }

    // Заслонка якоря III: щель в первый кадр окна даже под остановкой, закрывается после него; Элеонора доходит до рычага.
    static void Shutter()
    {
        var works = new GameObject("shutter").AddComponent<AnchorShutter>();
        works.slab = new GameObject("slab").transform;
        works.slab.SetParent(works.transform, false);
        works.holder = new GameObject("holder").transform;
        works.post = new Vector3(2f, 0, 1f);
        works.Step(false, false, 0.02f);
        Check(works.slab.localPosition.y < 0.001f && works.holder.position == Vector3.zero, "до очереди якоря всё на месте");
        works.Step(true, true, 0f);
        Check(works.slab.localPosition.y > 0.5f, "щель видна в первый кадр окна: " + works.slab.localPosition.y.ToString("0.00"));
        for (var i = 0; i < 100; i++) works.Step(true, false, 0.02f);
        Check(works.slab.localPosition.y < 0.001f && (works.holder.position - works.post).magnitude < 0.05f, "заслонка опустилась, Элеонора у рычага");
        UnityEngine.Object.DestroyImmediate(works.holder.gameObject);
        UnityEngine.Object.DestroyImmediate(works.gameObject);
    }

    // Трость: урон на середине удара — в этот миг рука уже пришла вперёд из замаха.
    static void Cane()
    {
        float At(float s) => PlayerModel.CanePitch(s);
        Check(At(0.33f) < -160f && Mathf.Abs(At(0.5f) + 62f) < 1f && At(0.5f) > At(0.45f) + 15f, "замах, а в миг урона трость впереди: " + At(0.33f).ToString("0") + " → " + At(0.5f).ToString("0"));
        var jump = 0f;
        for (var i = 1; i <= 330; i++) jump = Mathf.Max(jump, Mathf.Abs(At(i / 330f) - At((i - 1) / 330f)));
        Check(jump < 4f && Mathf.Abs(At(1f)) < 0.5f, "движение без рывков и кончается у бедра");
    }

    // Часы, перезарядка и рывок различаются по фазам, а гильзы не падают раньше открытого барабана.
    static void Hands()
    {
        float Up(PlayerModel.Gesture g, float k) => PlayerModel.WatchPose(g, k).share;
        Check(Up(PlayerModel.Gesture.Stop, 0.15f) > 0.99f && Up(PlayerModel.Gesture.Slow, 0.15f) < 0.4f, "стоп сжимает часы сразу, замедление дожимает");
        Check(PlayerModel.WatchPose(PlayerModel.Gesture.Sacrifice, 0.4f).elbow > PlayerModel.WatchPose(PlayerModel.Gesture.Look, 0.4f).elbow + 30f, "жертва ведёт часы к груди, эхо держит перед глазами");

        var dips = 0;
        var jump = 0f;
        var last = PlayerModel.ReloadPose(0);
        var down = false;
        for (var i = 1; i <= 280; i++)
        {
            var now = PlayerModel.ReloadPose(i / 280f);
            jump = Mathf.Max(jump, Mathf.Abs(now.pitch - last.pitch));
            if (!down && now.pitch > -15f) dips++;
            down = now.pitch > -15f;
            last = now;
        }
        Check(dips == 3 && jump < 5f, "перезарядка: три захода за патронами без рывков, " + dips);
        Check(PlayerModel.DashPose(0.12f).bend > 0.9f && PlayerModel.DashPose(0.5f).lean > 0.95f && PlayerModel.DashPose(0.84f).bend > 0.9f && PlayerModel.DashPose(1f).lean < 0.01f, "рывок: присед, толчок, приземление");

        var p = TestWorld.Create();
        var c = GameplayConfig.Current;
        TestWorld.Shoot(p, new Vector3(0, 1.4f, 20));
        p.Reload();
        p.Gun.Tick(0.05f);
        p.Model.Animate(false, false, false, p.Gun, 0.05f);
        Check(p.Model.Spilling == 1, "в начале перезарядки гильзы ещё в барабане");
        p.Gun.Tick(c.reloadTime * 0.3f);
        p.Model.Animate(false, false, false, p.Gun, 0.05f);
        Check(p.Model.Spilling == 0, "барабан открыт: гильзы ссыпались");
    }

    static void Hero()
    {
        var p = TestWorld.Create();
        var body = p.transform.Find("Body");
        void Live(float seconds, bool dead = false)
        {
            for (var t = 0f; t < seconds; t += 0.02f) p.Model.Animate(false, false, dead, p.Gun, 0.02f);
        }
        Live(0.5f);
        p.Model.Flinch();
        p.Model.Animate(false, false, false, p.Gun, 0.02f);
        Check(body.up.z < -0.05f, "от урона корпус отшатывается назад");
        Live(1f);
        Check(Mathf.Abs(body.up.z) < 0.03f, "и выпрямляется");
        Live(0.2f, true);
        Check(body.up.y > 0.8f, "умирая, сначала подкашивается");
        Live(1.2f, true);
        Check(body.up.y < 0.3f, "потом лежит");
    }

    // Опорная стопа держит точку на полу, пока таз проходит над ней; у стены шаг затухает.
    static void Steps()
    {
        foreach (var way in new[] { Vector3.forward, Vector3.back, Vector3.right, new Vector3(0.7f, 0, 0.7f) })
        {
            var p = TestWorld.Create();
            var feet = new[] { Fx.Find(p.transform, "LeftFoot"), Fx.Find(p.transform, "RightFoot") };
            var was = new[] { Vector3.zero, Vector3.zero };
            var stood = new bool[2];
            var from = p.transform.position;
            float slip = 0, path = 0, lifted = 0;
            var root = from;
            for (var i = 0; i < 120; i++)
            {
                TestWorld.Walk(p, way, TestWorld.Dt * 0.5f);
                p.Model.Animate(false, false, false, p.Gun, TestWorld.Dt);
                for (var f = 0; f < 2; f++)
                {
                    var moved = feet[f].position - was[f];
                    moved.y = 0;
                    var ground = feet[f].position.y - p.transform.position.y;
                    lifted = Mathf.Max(lifted, ground);
                    var planted = p.Model.Gait.Planted(f);
                    if (i > 20 && planted && stood[f]) { slip += moved.magnitude; path += (p.transform.position - root).magnitude; }
                    stood[f] = planted;
                    was[f] = feet[f].position;
                }
                root = p.transform.position;
            }
            Check(path > 0.5f && slip < path * 0.08f, $"ход {way}: опорная стопа стоит ({slip:0.00} м на {path:0.00} м пути)");
            Check(lifted > 0.16f, $"ход {way}: свободная стопа поднимается ({lifted:0.00})");
        }
        var q = TestWorld.Create();
        TestWorld.Box(new Vector3(0, 1, 1f), new Vector3(4, 2, 0.4f));
        for (var i = 0; i < 100; i++)
        {
            TestWorld.Walk(q, Vector3.forward, TestWorld.Dt * 0.5f);
            q.Model.Animate(false, false, false, q.Gun, TestWorld.Dt);
        }
        var left = Fx.Find(q.transform, "LeftFoot");
        var held = left.position;
        for (var i = 0; i < 30; i++)
        {
            TestWorld.Walk(q, Vector3.forward, TestWorld.Dt * 0.5f);
            q.Model.Animate(false, false, false, q.Gun, TestWorld.Dt);
        }
        Check(q.Model.Gait.Speed < 0.2f && Vector3.Distance(left.position, held) < 0.03f, "упершись в стену, герой не перебирает ногами");
        q.SpawnAt(new Vector3(8, 0.05f, 8), Quaternion.identity, false);
        q.Model.Animate(false, false, false, q.Gun, TestWorld.Dt);
        Check(Vector3.Distance(left.position, q.transform.position) < 0.6f, "после переноса стопы сразу под героем");
    }

    // Черта на пороге горит ровно тогда, когда зона прохода пропускает.
    static void Threshold()
    {
        TestWorld.Create();
        var root = new GameObject("gear");
        var wheel = root.AddComponent<LoopMechanism>();
        var zero = new Vector3[5];
        wheel.positions = zero;
        wheel.holds = new float[5];
        wheel.moves = new[] { 1f, 1f, 1f, 1f, 0f };
        wheel.angles = new[] { 0f, 90f, 180f, 270f, 360f };
        wheel.pingPong = false;
        wheel.lockable = 2;
        wheel.tolerance = 0.28f;
        wheel.Init();
        var gate = root.AddComponent<MechanismGate>();
        gate.mechanism = wheel;
        gate.openPose = 2;
        gate.needLock = false;
        var signal = root.AddComponent<GateSignal>();
        signal.gate = gate;
        signal.open = new GameObject("open");
        signal.shut = new GameObject("shut");
        bool Lit()
        {
            signal.Show();
            Check(signal.open.activeSelf != signal.shut.activeSelf, "на пороге ровно один сигнал");
            return signal.open.activeSelf;
        }
        wheel.Tick(0.6f);
        TimeController.Stop(5f);
        Check(!Lit(), "стоп мимо просвета: порог закрыт, положение " + wheel.Pose.ToString("0.00"));
        TimeController.Clear();
        wheel.Tick(1.4f);
        Check(wheel.Near(2) && !Lit(), "просвет внизу на ходу: порог ещё закрыт");
        TimeController.Stop(5f);
        Check(Lit(), "стоп у просвета: порог открыт");
        TimeController.Clear();
        Check(!Lit(), "время пошло: порог снова закрыт");
        var duck = new GameObject("duck").AddComponent<CameraDuck>();
        Check(duck.Limit(new Vector3(0, 2.8f, 0)).y < 2.11f && Mathf.Approximately(duck.Limit(new Vector3(0, 2.8f, 5f)).y, 2.8f)
            && Mathf.Approximately(duck.Limit(new Vector3(0, 1.5f, 0)).y, 1.5f), "камера приседает под ступицей и только там");
    }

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

    // Рывок: плавный, той же длины, и корпус наклоняется туда, куда несёт.
    static void Dash()
    {
        var p = TestWorld.Create();
        var from = p.transform.position;
        var body = p.transform.Find("Body");
        Check(!p.Dodge(Vector3.zero) && !p.Dodging, "стоя на месте, пробел не действует");
        Check(p.Dodge(Vector3.right), "рывок вбок начался");
        var leaned = 0f;
        for (var i = 0; i < 100 && p.Dodging; i++)
        {
            p.Move(Vector3.zero, false, 0.01f);
            p.Tick(0.01f);
            p.Model.Dash(p.transform.InverseTransformDirection(Vector3.right), 0.5f);
            p.Model.Animate(false, p.Dodging, false, p.Gun, 0.01f);
            leaned = Mathf.Max(leaned, body.up.x);
        }
        var gone = p.transform.position - from;
        gone.y = 0;
        var c = GameplayConfig.Current;
        Check(Mathf.Abs(gone.magnitude - c.dodgeSpeed * c.dodgeTime) < 0.35f, "длина рывка прежняя: " + gone.magnitude.ToString("0.00"));
        Check(leaned > 0.4f && body.up.y > 0.99f, "корпус наклонился в сторону рывка и выпрямился");
    }

    static void Models()
    {
        var p = TestWorld.Create();
        var c = GameplayConfig.Current;
        Check(c.revolverModel && c.ammoNormal && c.ammoTemporal && c.ammoEcho, "модели револьвера и патронов подключены");
        int Loaded() => p.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("Round_"));
        p.Model.Animate(true, false, false, p.Gun, 1f);
        var head = Fx.Find(p.transform, "Head").position.y;
        Check(p.Model.Muzzle.position.y < head - 0.15f, "выстрел идёт из пистолета у груди, а не от головы: дуло " + p.Model.Muzzle.position.y + ", голова " + head);
        // Не перевёрнут: дуло выше кисти, а верх револьвера смотрит вверх. Порог высоты общий для обеих моделей героя.
        Check(p.Model.Muzzle.name == "Muzzle" && p.Model.Muzzle.position.z > 0.75f && p.Model.Muzzle.position.y > 1.28f
            && p.Model.Muzzle.position.y > Fx.Find(p.transform, "RightHand").position.y && p.Model.Muzzle.up.y > 0.9f,
            "в поднятой руке дуло смотрит вперёд, револьвер не перевёрнут: " + p.Model.Muzzle.position);
        Check(Loaded() == 6, "в барабане видно 6 патронов");
        var cane = p.GetComponentsInChildren<Transform>(true).First(t => t.name == "Cane");
        p.Model.Cane(0.55f);
        p.Model.Animate(false, false, false, p.Gun, 1f);
        var tip = cane.GetComponentInChildren<Renderer>().bounds.max;
        Check(cane.gameObject.activeSelf && tip.z > 1f && tip.y > 0.5f, "в миг удара трость в руке и смотрит вперёд: " + tip);
        p.Model.Cane(0f);
        Check(!cane.gameObject.activeSelf, "после удара трость убрана");
        Transform Bone(string name) => p.GetComponentsInChildren<Transform>().First(t => t.name == name);
        Check(Bone("LeftHand").position.y < Bone("LeftUpperArm").position.y - 0.35f, "герой не стоит в позе T: свободная рука опущена");
        Check(Bone("RightHand").position.z > Bone("RightUpperArm").position.z + 0.35f, "при прицеле правая рука вытянута вперёд");
        TestWorld.Shoot(p, new Vector3(0, 1.4f, 20));
        p.Model.Animate(true, false, false, p.Gun, 1f);
        Check(Loaded() == 5, "после выстрела патронов на один меньше");
    }

    static void Life()
    {
        var p = TestWorld.Create("unlock_stop");
        var stats = p.GetStats();
        Check(stats.health == 100 && stats.maxHealth == 100 && stats.energy == 60 && stats.maxEnergy == 60 && stats.ammo == 6 && stats.reserveAmmo == 12,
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
        Check(p.Health == 100f && p.Energy == 60f && p.Gun.Ammo == 6 && p.Gun.Reserve == 12 && !p.HasUpgrade("capacity_1")
              && !p.HasAbility("unlock_stop") && p.HasAbility("unlock_echo") && p.AmmoMode == BulletKind.Normal, "новая игра сбрасывает всё");
        Check(Controls.Map.Count == 26 && Controls.Map.Values.Distinct().Count() == 26, "26 действий без повторяющихся клавиш");
    }
}

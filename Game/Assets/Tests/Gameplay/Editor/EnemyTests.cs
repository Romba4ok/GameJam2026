using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static TestRunner;

public static class EnemyTests
{
    public static (string, Action)[] Suites => new (string, Action)[] { ("enemies.ai", Brain), ("enemies.kinds", Kinds), ("enemies.stuck", Stuck), ("enemies.gap", Gap), ("enemies.models", Models), ("world.models", World), ("animation.enemies", Motion) };

    // Первый Артур, касающийся стены, уходит от неё, а не дрожит на месте.
    static void Stuck()
    {
        var p = TestWorld.Create();
        var boss = TestWorld.Enemy<Doppelganger>("doppelganger", new Vector3(0, 0, 3), "doppelganger");
        TestWorld.Box(new Vector3(0, 1.5f, 3.8f), new Vector3(12, 3, 0.9f)); // стена за спиной, вплотную
        var start = boss.transform.position;
        var last = start;
        var heading = 0f;
        var turns = 0;
        TestWorld.Run(p, 3f, dt =>
        {
            boss.Tick(dt, p);
            var x = boss.transform.position.x - last.x;
            last = boss.transform.position;
            if (Mathf.Abs(x) < 0.001f) return;
            if (heading * x < 0) turns++;
            heading = x;
        });
        Check(Vector3.Distance(boss.transform.position, start) > 1f && turns <= 3, $"у стены уходит в сторону без дрожи: разворотов {turns}");
    }

    // Через провал враг не идёт, пока на нём нет моста.
    static void Gap()
    {
        var p = TestWorld.Create();
        TestWorld.Box(new Vector3(0, 9.5f, 0), new Vector3(8, 1, 8));  // берег героя: z до 4
        TestWorld.Box(new Vector3(0, 9.5f, 12), new Vector3(8, 1, 8)); // берег врага: z от 8
        p.SpawnAt(new Vector3(0, 10.05f, 2), Quaternion.identity, true);
        var ghost = TestWorld.Enemy<Forgotten>("forgotten", new Vector3(0, 10, 10));
        TestWorld.Run(p, 4f, dt => ghost.Tick(dt, p));
        var edge = ghost.transform.position.z;
        Check(edge > 7.8f && edge < 8.6f, "без моста враг останавливается у края: z " + edge.ToString("0.00"));
        TestWorld.Box(new Vector3(0, 9.5f, 6), new Vector3(3, 1, 4.2f));
        TestWorld.Run(p, 3f, dt => ghost.Tick(dt, p));
        Check(ghost.transform.position.z < 6f, "по мосту враг идёт к герою: z " + ghost.transform.position.z.ToString("0.00"));
    }

    // Модели из Assets/Art: стоят на полу, смотрят вперёд (+Z) и сохранили части для анимации.
    static void Models()
    {
        TestWorld.Create();
        Transform Part(Component owner, string name) => Fx.Find(owner.transform, name);
        Vector3 Local(Component owner, string name) => owner.transform.InverseTransformPoint(Part(owner, name).position);
        Enemy Make<T>(string id) where T : Enemy => TestWorld.Enemy<T>(id, new Vector3(0, 0, 9));
        void Stands(Component owner, float height)
        {
            var shapes = owner.GetComponentsInChildren<Renderer>().Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
            var box = shapes[0].bounds;
            foreach (var s in shapes) box.Encapsulate(s.bounds);
            Check(box.min.y > -0.15f && box.min.y < 0.3f && Mathf.Abs(box.size.y - height) < 0.35f,
                owner.GetType().Name + " стоит на полу, рост " + box.size.y.ToString("0.00"));
        }

        var clockwork = Make<Clockwork>("clockwork");
        Check(Local(clockwork, "Core").z > 0.2f && Local(clockwork, "Gear").z < -0.2f, "Часовой: ядро спереди, шестерня на спине");
        Stands(clockwork, 2.2f);
        var faceless = Make<Faceless>("faceless");
        Check(Part(faceless, "Shards") && Local(faceless, "Arm_R").x > 0, "Безликий: осколки и руки на местах");
        Stands(faceless, 2.3f);
        var forgotten = Make<Forgotten>("forgotten");
        Check(Part(forgotten, "Memory_6") && Local(forgotten, "Arm_R").x > 0, "Забытый: шесть воспоминаний");
        Stands(forgotten, 2.45f);
        var eater = Make<TimeEater>("time_eater");
        Check(Local(eater, "Light_Magic").z > 0.4f, "Пожиратель времени: пасть спереди");
        Stands(eater, 2f);
        var c = GameplayConfig.Current;
        Check(new[] { c.clockworkWalk, c.clockworkAttack, c.eaterIdle, c.eaterWalk, c.eaterAttack }.All(clip => clip && clip.legacy && clip.length > 0),
            "анимации врагов проигрываются и в собранной игре (legacy-копии)");
        var boss = Make<Doppelganger>("doppelganger");
        Check(Part(boss, "Gear_1") && Part(boss, "Gear_2") && Local(boss, "Muzzle").z > 0.4f, "Первый Артур: шестерни и револьвер вперёд");
        Stands(boss, 2.2f);
        var anchor = BossAnchor.Spawn(new Vector3(4, 0, 9), 1);
        Check(Part(anchor, "TimeAnchor_Crystal") && Part(anchor, "TimeAnchor_Ring_3"), "якорь босса: кристалл и кольца");
        var hero = TestWorld.Create();
        Check(Part(hero, "Watch").position.z > hero.transform.position.z && Part(hero, "RightUpperArm").position.x > Part(hero, "LeftUpperArm").position.x,
            "герой смотрит вперёд, свет часов спереди");
        var skin = hero.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name == "Body").bounds;
        Check(skin.min.y > -0.15f && skin.min.y < 0.25f && skin.max.y > 1.55f && skin.max.y < 2.1f, "герой стоит на полу, рост " + skin.size.y.ToString("0.00"));
    }

    // Люди и мебель из Assets/Art: материалы URP на месте, части, на которые опирается SceneBuilder, не пропали.
    static void World()
    {
        GameObject Load(string path) => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/{path}.fbx");
        var folders = new[] { "Assets/Art/Characters/Artur", "Assets/Art/Characters/Bosses", "Assets/Art/Characters/Enemies", "Assets/Art/Characters/People", "Assets/Art/Locations", "Assets/Art/Props" };
        // Модель героя «Артур (II)» лежит у художника без материалов: они назначаются в префабе (SceneBuilder.Hero).
        var bare = AssetDatabase.FindAssets("t:Model", folders).Select(AssetDatabase.GUIDToAssetPath).Where(path => !path.Contains("/SecondArtur/"))
            .Where(path => AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<Renderer>(true)
                .Any(r => r.sharedMaterials.Any(m => !m || !AssetDatabase.GetAssetPath(m).StartsWith("Assets/Art/Materials/")))).ToArray();
        Check(bare.Length == 0, "модели используют материалы URP из Art/Materials: " + string.Join(", ", bare));
        var own = GameplayConfig.Current.heroModel.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).ToArray();
        Check(own.Length > 0 && own.All(m => m && AssetDatabase.GetAssetPath(m).EndsWith(".mat") && m.shader.name.StartsWith("Universal Render Pipeline")),
            "у героя все материалы свои, URP");
        var lady = UnityEngine.Object.Instantiate(Load("Characters/Eleanor/Eleanor"));
        var step = GameplayConfig.Current.eleanorWalk;
        var feet = new[] { "LeftFoot", "RightFoot" }.Select(n => Fx.Find(lady.transform, n)).ToArray();
        var spread = 0f;
        var low = 9f;
        var high = -9f;
        for (var i = 0; step && i < 16; i++)
        {
            step.SampleAnimation(lady, step.length * i / 16f);
            spread = Mathf.Max(spread, Mathf.Abs(feet[0].position.z - feet[1].position.z));
            var floor = Mathf.Min(feet[0].position.y, feet[1].position.y);
            low = Mathf.Min(low, floor);
            high = Mathf.Max(high, floor);
        }
        Check(step && spread > 0.25f && spread < 0.9f && low > -0.02f && high < 0.22f,
            $"ходьба Элеоноры: ноги шагают ({spread:0.00} м), опорная стопа у пола ({low:0.00}..{high:0.00})");
        UnityEngine.Object.DestroyImmediate(lady);
        bool Has(string model, string part) => Fx.Find(Load(model).transform, part);
        Check(Has("Characters/People/Constable", "Light_Warm") && Has("Characters/People/Eleanor", "Arm_R")
              && Has("Characters/People/Witness", "Afterimage_1") && Has("Characters/People/Witness", "Afterimage_2"), "люди: фонарь констебля и повторы свидетеля");
        Check(Has("Props/Furniture/Mirror", "Mirror_Crack") && Has("Props/Furniture/AjarDoor", "AjarDoor_Hinge") && Has("Props/Furniture/Banner", "Banner_Cloth")
              && Has("Props/Furniture/Workbench", "Light_Warm"), "мебель: подвижные части и пустышки");
        var heroine = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/Eleanor/Eleanor.fbx");
        var tall = heroine.GetComponentsInChildren<SkinnedMeshRenderer>().Max(r => r.bounds.max.y);
        Check(new[] { "LeftUpperArm", "RightLowerArm", "RightHand", "LeftUpperLeg", "RightLowerLeg" }.All(n => Fx.Find(heroine.transform, n))
              && Mathf.Abs(tall - 1.76f) < 0.12f, "Элеонора: гуманоидный скелет, рост " + tall.ToString("0.00"));
        var lantern = Fx.Find(Load("Props/Furniture/GrandDoor").transform, "Light_Warm").position;
        Check(lantern.z > 0.5f && lantern.y > 2.8f, "дверь: фонарь над входом спереди");
        Check(Mathf.Abs(Fx.Find(Load("Props/Furniture/StreetLamp").transform, "Light_Warm").position.y - 3.45f) < 0.1f, "уличный фонарь горит на высоте 3,45");
    }

    // Удар виден, гибель доигрывает уже без самого врага и убирается; клипы художника находят кости модели.
    static void Motion()
    {
        var p = TestWorld.Create();
        var enemy = TestWorld.Enemy<TimeEater>("time_eater", new Vector3(0, 0, 9));
        var stage = enemy.transform.Find("Stage");
        for (var i = 0; i < 60; i++) enemy.React(TestWorld.Dt);
        enemy.Hit(10f, enemy.Centre + Vector3.back, false, BulletKind.Normal);
        Check(Quaternion.Angle(stage.localRotation, Quaternion.identity) > 8f && stage.up.z > 0.1f, "от попадания откидывается прочь");
        for (var i = 0; i < 60; i++) enemy.React(TestWorld.Dt);
        Check(Quaternion.Angle(stage.localRotation, Quaternion.identity) < 0.5f, "и выпрямляется");

        enemy.Hit(1000f, enemy.Centre, false, BulletKind.Normal);
        var remains = UnityEngine.Object.FindAnyObjectByType<Remains>();
        Check(!enemy && remains && !remains.GetComponentInChildren<Collider>(), "враг убран сразу, остался только вид без преград");
        var size = remains.Body.localScale.x;
        TimeController.Clear();
        for (var i = 0; i < 25; i++) remains.Step(TestWorld.Dt);
        Check(remains.Body.localScale.x < size * 0.8f, "Пожиратель схлопывается");
        for (var i = 0; i < 200 && remains; i++) remains.Step(TestWorld.Dt);
        Check(!remains, "останки исчезают");

        var anchor = BossAnchor.Spawn(new Vector3(4, 0, 9), 1);
        anchor.Active = true;
        anchor.Disable();
        Check(UnityEngine.Object.FindAnyObjectByType<Remains>(), "якорь разлетается");

        var c = GameplayConfig.Current;
        foreach (var (model, clips) in new[] { (c.timeEaterModel, new[] { c.eaterIdle, c.eaterWalk, c.eaterAttack }), (c.clockworkModel, new[] { c.clockworkWalk, c.clockworkAttack }) })
        {
            var lost = clips.SelectMany(clip => AnimationUtility.GetCurveBindings(clip)).Select(b => b.path).Distinct()
                .Where(path => path != "" && !model.transform.Find(path)).ToArray();
            Check(lost.Length == 0, model.name + ": клипы находят все кости: " + string.Join(", ", lost.Take(5)));
        }

        var ghost = TestWorld.Enemy<Forgotten>("forgotten", new Vector3(0, 0, 9));
        var body = ghost.transform.Find("Stage/Visual");
        for (var i = 0; i < 500 && ghost.Visible; i++) ghost.Tick(TestWorld.Dt, null);
        ghost.Fade(0.1f);
        Check(body.gameObject.activeSelf && body.localScale.x < 0.95f, "Забытый тает не мгновенно");
        ghost.Fade(1f);
        Check(!body.gameObject.activeSelf, "и растворяется целиком");
    }

    static void Brain()
    {
        var p = TestWorld.Create("unlock_stop");
        var enemy = TestWorld.Enemy<Faceless>("faceless", new Vector3(0, 0, 8));
        bool chased = false, attacked = false, recovered = false;
        TestWorld.Run(p, 5f, dt =>
        {
            enemy.Tick(dt, p);
            chased |= enemy.Current == Enemy.State.Chase;
            attacked |= enemy.Current == Enemy.State.Attack;
            recovered |= enemy.Current == Enemy.State.Recover;
        });
        Check(chased && attacked && recovered && p.Health < 100f, "преследует, атакует и восстанавливается");

        // Взгляд: камера смотрит на Безликого — он стоит; отвернулся — подкрадывается.
        p = TestWorld.Create();
        var shy = TestWorld.Enemy<Faceless>("faceless", new Vector3(0, 0, 8));
        shy.shy = true;
        p.View.Apply(1f);
        TestWorld.Run(p, 1.5f, dt => shy.Tick(dt, p));
        Check(shy.Watched(p) && Mathf.Abs(shy.transform.position.z - 8f) < 0.01f && shy.Current == Enemy.State.Idle, "под взглядом Безликий замирает");
        p.View.Yaw = 180;
        p.View.Apply(5f);
        TestWorld.Run(p, 1.5f, dt => shy.Tick(dt, p));
        Check(!shy.Watched(p) && shy.transform.position.z < 7.5f, "за спиной Безликий подкрадывается: " + shy.transform.position.z);

        p = TestWorld.Create("unlock_stop");
        enemy = TestWorld.Enemy<Faceless>("faceless", new Vector3(0, 0, 1.4f));
        for (var i = 0; i < 100 && enemy.Current != Enemy.State.Attack; i++) enemy.Tick(TestWorld.Dt, p);
        p.TryStopTime();
        TestWorld.Run(p, 1.8f, dt => enemy.Tick(dt, p));
        Check(enemy.Current == Enemy.State.Attack && p.Health == 100f, "замах замирает вместе со временем");
        TestWorld.Run(p, 1.5f, dt => enemy.Tick(dt, p));
        Check(p.Health < 100f, "после остановки атака завершается");

        p = TestWorld.Create();
        TestWorld.Box(new Vector3(0, 1.5f, 4), new Vector3(30, 3, 0.5f));
        enemy = TestWorld.Enemy<Faceless>("faceless", new Vector3(0, 0, 8));
        TestWorld.Run(p, 2f, dt => enemy.Tick(dt, p));
        Check(enemy.Current != Enemy.State.Chase && p.Health == 100f, "сквозь стену не видит");
    }

    static void Kinds()
    {
        var p = TestWorld.Create("unlock_stop");
        var guard = TestWorld.Enemy<Clockwork>("clockwork", new Vector3(0, 0, 9));
        Check(!guard.CoreOpen && !guard.Hit(25f, guard.Centre, false, BulletKind.Normal) && guard.Health == 90f, "закрытое ядро не пробить");
        var early = false;
        for (var i = 0; i < 500 && !guard.CoreOpen; i++)
        {
            early |= guard.Gap > 0;
            guard.Tick(TestWorld.Dt, null);
        }
        Check(!early && guard.Gap >= 0.45f, "щель появляется ровно в первый кадр окна: " + guard.Gap.ToString("0.00"));
        Check(guard.CoreOpen && guard.Hit(25f, guard.Centre, false, BulletKind.Normal) && guard.Health == 65f, "открытое ядро уязвимо");
        p.TryStopTime();
        for (var i = 0; i < 200; i++) guard.Tick(TestWorld.Dt, p);
        Check(guard.CoreOpen && guard.Hit(25f, guard.Centre, false, BulletKind.Normal), "остановка держит ядро открытым");

        p = TestWorld.Create("unlock_stop");
        var ghost = TestWorld.Enemy<Forgotten>("forgotten", new Vector3(0, 0, 9));
        for (var i = 0; i < 500 && ghost.Visible; i++) ghost.Tick(TestWorld.Dt, null);
        Check(!ghost.Visible && !ghost.Hit(25f, ghost.Centre, false, BulletKind.Normal), "растворившегося не задеть");
        p.TryStopTime();
        Check(ghost.Visible && ghost.Hit(25f, ghost.Centre, false, BulletKind.Normal), "в остановленном времени виден и уязвим");

        p = TestWorld.Create();
        var eater = TestWorld.Enemy<TimeEater>("time_eater", new Vector3(0, 0, 1.4f));
        TestWorld.Run(p, 1.2f, dt => eater.Tick(dt, p));
        Check(p.Energy < 60f && p.Health < 100f, "пожиратель крадёт энергию");
        p.DrainTime(100f);
        eater.Hit(1000f, eater.Centre, false, BulletKind.Normal);
        Check(Mathf.Approximately(p.Energy, 30f), "и возвращает после смерти");

        foreach (var type in EnemyFactory.Types)
            Check(EnemyFactory.Create(type, type + "_f", Vector3.one * 20).Health > 0, "создаётся враг " + type);

        var state = new GameState { Player = p };
        state.CollectMemory("fragment", 2, "memory:faceless_9");
        state.EnemyDefeated("faceless_9");
        var loaded = new GameState { Player = p };
        loaded.FromData(state.ToData());
        loaded.CollectMemory("fragment", 2, "memory:faceless_9");
        Check(loaded.Inventory.Count("fragment") == 2 && loaded.Claimed.Contains("faceless_9"), "после загрузки награда не повторяется");
    }
}

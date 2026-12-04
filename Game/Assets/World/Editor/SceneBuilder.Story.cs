using System;
using System.Linq;
using Unity.AI.Navigation;
using UnityEngine;
using Kind = Interactable.Kind;

// Объекты нового сценария: люди, эхо, временные механизмы, точки взаимодействия без мебели.
public static partial class SceneBuilder
{
    // Невидимая точка взаимодействия (дверь, поднос, место эха). Подсвечена искрой, чтобы её было видно в темноте.
    static GameObject Zone(string name, Vector3 floor, Vector3 size, string glint = "8FD6F0")
    {
        var go = Group(name, floor);
        var box = go.AddComponent<BoxCollider>();
        box.center = Vector3.up * size.y / 2;
        box.size = size;
        box.isTrigger = true;
        if (glint != "") Glint(go.transform, floor + Vector3.up * (size.y + 0.15f), glint);
        return go;
    }

    // Место эха прошлого: голубой круг на полу.
    static GameObject EchoMark(string name, Vector3 floor)
    {
        var spot = Zone(name, floor, new Vector3(1f, 1.2f, 1f), "");
        var mark = Node("Mark", floor + Vector3.up * 0.02f, 0, spot.transform);
        L(mark, Vector3.zero, blue, 32, P(0.56f, 0), P(0.56f, 0.015f), P(0.6f, 0.015f), P(0.6f, 0));
        var hours = Node("Hours", mark.position, 0, mark);
        for (var i = 0; i < 12; i++) B(hours, Rot(0, i * 30, 0) * new Vector3(0, 0.012f, 0.45f), new Vector3(0.022f, 0.008f, 0.11f), blue, Rot(0, i * 30, 0), 0);
        hours.gameObject.AddComponent<Spinner>().speed = new Vector3(0, -14, 0);
        Point(mark, new Vector3(0, 0.5f, 0), "62C8F0", 3.5f, 1.2f).gameObject.AddComponent<Flicker>().speed = 2f;
        Particles("Echo motes", floor + Vector3.up * 0.6f, new Vector3(0.9f, 1f, 0.9f), 24, 3f, 0.02f, 0.045f, new Vector3(0, 0.2f, 0), spark).transform.SetParent(spot.transform, true);
        return spot;
    }

    static GameObject Eleanor(string name, Vector3 at, float yaw) => Person(name, at, yaw, body => Human(body, "Eleanor"));

    // Призрачная фигура прошлого: без коллизий, мерцает.
    static GameObject Ghost(string name, Vector3 at, float yaw, bool dress = false, string show = "")
    {
        var ghostly = Person(name, at, yaw, dress ? (Action<Transform>)SpectralEleanor : Spectral, false);
        ghostly.transform.Find("Body").gameObject.AddComponent<Shimmer>();
        Manner(ghostly, "echo");
        Point(ghostly.transform, new Vector3(0, 1.3f, 0.3f), "6FC4EA", 3.5f, 0.9f).gameObject.AddComponent<Shimmer>();
        if (show != "") When(ghostly, show);
        return ghostly;
    }

    static void SpectralEleanor(Transform body) => Haunt(Human(body, "Eleanor"));

    static void Haunt(Transform model)
    {
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            r.sharedMaterials = Enumerable.Repeat(ghost, r.sharedMaterials.Length).ToArray();
    }

    // Декорации кат-сцен: спрятаны, пока сцена их не включит.
    static void PassageStage(Vector3 at)
    {
        var stage = Group("Cutscene thirteen", at);
        Model(Node("Door", at, 180, stage.transform), "Props/ClockDoor", yaw: 0);
        Decor("Void", at + new Vector3(0, 1.3f, 0.13f), new Vector3(1.34f, 2.56f, 0.02f), soot, stage.transform);
        Point(stage.transform, new Vector3(0, 2.9f, -0.8f), "8966B5", 6f, 2.5f);
        stage.SetActive(false);
    }

    // Эмили у машины: нужна только концовке «Снова полночь».
    static void EndingStage(Vector3 at)
    {
        var stage = Group("Cutscene ending", at);
        var girl = Node("Emily", at, 180, stage.transform);
        Haunt(Human(girl, "Eleanor"));
        girl.localScale = Vector3.one * 0.62f;
        girl.gameObject.AddComponent<Shimmer>();
        Point(stage.transform, new Vector3(0, 1.5f, -0.7f), "6FC4EA", 4.5f, 1.8f);
        stage.SetActive(false);
    }

    // Вещь лежит на столе и берётся из окна стола: сама в мире не выбирается.
    static void OnDesk(GameObject table, GameObject thing)
    {
        thing.transform.SetParent(table.transform, true);
        thing.GetComponent<Interactable>().enabled = false;
        foreach (var spark in thing.GetComponentsInChildren<global::Glint>()) UnityEngine.Object.DestroyImmediate(spark.gameObject);
    }

    // Элеонора на пороге кабинета с письмом: нужна только кат-сцене «Стук в дверь».
    static void VisitStage()
    {
        var stage = Group("Cutscene visit");
        var guest = Node("Guest", new Vector3(3.9f, 0, 4f), -90, stage.transform);
        Human(Living(guest), "Eleanor");
        Point(stage.transform, new Vector3(3.2f, 2.4f, 5f), "FFC98A", 4f, 1.4f);
        stage.SetActive(false);
    }

    // Ходит по улице туда и обратно. Поворачивается весь человек, поэтому тело смотрит прямо по корню.
    static void Walks(GameObject person, Vector3 to, float speed)
    {
        person.transform.Find("Body").localRotation = Quaternion.identity;
        var walk = person.AddComponent<Patrol>();
        walk.from = person.transform.position;
        walk.to = to;
        walk.speed = speed;
    }

    // Зеркало, девочка Эмили и предыдущий Артур — плоским отражением в стекле.
    static void PastStage(Vector3 at)
    {
        var stage = Group("Cutscene truth", at);
        var mirror = Furniture(Node("Mirror", at + Vector3.up * 1.45f, 180, stage.transform), "Mirror", new Vector3(2f, 2.2f, 1f));
        Fx.Find(mirror, "Mirror_Crack").gameObject.SetActive(true);
        var girl = Node("Emily", at + new Vector3(-1.4f, 0, -1.3f), 150, stage.transform);
        Haunt(Human(girl, "Eleanor"));
        girl.localScale = Vector3.one * 0.62f;
        girl.gameObject.AddComponent<Shimmer>();
        Drawing(stage.transform, at + new Vector3(-1.22f, 0.78f, -1.6f), Rot(-24, -30, 0)); // её узнают по рисунку
        var before = Node("Previous", at + new Vector3(0, 0.15f, -0.13f), 180, stage.transform);
        Haunt(Model(before, "Characters/Artur/Artur", yaw: 0));
        before.localScale = new Vector3(1f, 1f, 0.12f);
        Point(stage.transform, new Vector3(-1.2f, 2f, -1.8f), "6FC4EA", 6f, 2f);
        stage.SetActive(false);
    }

    // Механизм с локальным временем. part — подвижная деталь; её коллизии движутся вместе с ней.
    static LoopMechanism Loop(GameObject root, string id, Transform part, Vector3[] positions, float[] holds, float[] moves, int lockable, bool pingPong = true, float[] angles = null)
    {
        var m = root.AddComponent<LoopMechanism>();
        m.objectId = id;
        m.part = part;
        m.positions = positions;
        m.holds = holds;
        m.moves = moves;
        m.lockable = lockable;
        m.pingPong = pingPong;
        m.angles = angles ?? new float[0];
        if (angles != null) m.tolerance = 0.28f; // шестерне хватает ±25°: просвет всё ещё внизу
        root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        return m;
    }

    static MechanismGate Crossing(GameObject root, LoopMechanism m, Vector3 entry, float from, float to, int openPose, bool needLock, string passFlag, string fail)
    {
        var g = root.AddComponent<MechanismGate>();
        g.mechanism = m;
        g.entry = Group("Entry", entry).transform;
        g.entry.SetParent(root.transform, true);
        g.zoneStart = from;
        g.zoneEnd = to;
        g.openPose = openPose;
        g.needLock = needLock;
        g.passFlag = passFlag;
        g.failText = fail;
        return g;
    }

    // Решётка во всю ширину улицы: подъёмная часть посередине и неподвижные ограды по бокам.
    static LoopMechanism Portcullis(string id, float z, float half, float height)
    {
        var root = Group("Северные ворота", new Vector3(0, 0, z));
        foreach (var s in new[] { -1, 1 })
        {
            var fence = Box("Fence", new Vector3(s * (half + 1.6f) / 2, height / 2, z), new Vector3(half - 1.6f, height, 0.3f), stone, root.transform);
            for (var x = 1.8f; x < half; x += 0.35f) Decor("Bar", new Vector3(s * x, height / 2, z), new Vector3(0.06f, height, 0.08f), iron, fence.transform);
        }
        Decor("Lintel", new Vector3(0, height + 0.2f, z), new Vector3(3.6f, 0.4f, 0.5f), stone, root.transform);
        var bars = Node("Bars", new Vector3(0, 0, z), 0, root.transform);
        Solid(bars, new Vector3(0, 1.6f, 0), new Vector3(3.2f, 3.2f, 0.25f));
        for (var x = -1.4f; x <= 1.41f; x += 0.35f) L(bars, new Vector3(x, 0, 0), iron, 8, P(0.045f, 0), P(0.045f, 3.1f), P(0, 3.2f));
        foreach (var y in new[] { 0.4f, 1.6f, 2.8f }) B(bars, new Vector3(0, y, 0), new Vector3(3.1f, 0.1f, 0.14f), iron);
        // Закрыта долго, открыта на миг: бегом не успеть, остановкой времени — да.
        return Loop(root, id, bars, new[] { Vector3.zero, new Vector3(0, 3.3f, 0) }, new[] { 2.8f, 1.7f }, new[] { 0.35f, 0.4f }, 1);
    }

    // Вертикальная шестерня-колесо со спицами; в одном месте нет ни спиц, ни обода — это просвет.
    // Всё колесо собрано на ступице и вращается вокруг неё; оси и размер прохода от оформления не зависят.
    static LoopMechanism Wheel(string id, Vector3 centre, float radius, float speed, Material mat)
    {
        var root = Group("Шестерня", centre);
        var hub = Node("Hub", centre, 0, root.transform);
        Disc(hub, Vector3.zero, brass, 32, P(0.5f, -0.17f), P(0.54f, -0.13f), P(0.54f, 0.13f), P(0.5f, 0.17f));
        Disc(hub, new Vector3(0, 0, -0.19f), mat, 32, P(0.41f, -0.03f), P(0.41f, 0.02f));
        Disc(hub, new Vector3(0, 0, -0.25f), brass, 20, P(0.17f, -0.05f), P(0.2f, 0.01f), P(0.2f, 0.04f));
        for (var i = 0; i < 8; i++) Bolt(hub, Rot(0, 0, i * 45 + 22.5f) * new Vector3(0, 0.31f, -0.23f), 0.055f);
        for (var a = 60; a <= 300; a += 20)
        {
            var spoke = Node("Spoke", centre, 0, hub);
            spoke.localRotation = Rot(0, 0, a);
            B(spoke, new Vector3(0, (radius + 0.42f) / 2, 0), new Vector3(0.2f, radius - 0.52f, 0.2f), mat, null, 0.045f);
            B(spoke, new Vector3(0, (radius + 0.42f) / 2, -0.11f), new Vector3(0.055f, radius - 0.75f, 0.03f), brass, null, 0.01f); // кант ловит свет ламп
            B(spoke, new Vector3(0, 0.62f, 0), new Vector3(0.32f, 0.2f, 0.3f), brass, null, 0.05f);
            B(spoke, new Vector3(0, radius, 0), new Vector3(0.46f, 0.36f, 0.36f), brass, null, 0.06f);
            Bolt(spoke, new Vector3(0, radius, -0.2f), 0.07f);
            if (a == 300) continue;
            // Дуга обода до следующей спицы: хорда чуть выше её середины.
            var arc = Node("Rim", centre, 0, hub);
            arc.localRotation = Rot(0, 0, a + 10);
            var chord = 2f * radius * Mathf.Sin(10f * Mathf.Deg2Rad) + 0.03f;
            B(arc, new Vector3(0, radius - 0.04f, 0.02f), new Vector3(chord, 0.22f, 0.22f), mat, null, 0.04f);
            B(arc, new Vector3(0, radius + 0.1f, 0.02f), new Vector3(chord + 0.04f, 0.06f, 0.26f), brass, null, 0.015f);
        }
        // Края просвета: тяжёлые башмаки с двумя болтами, по ним видно, где дуга кончается.
        foreach (var (a, into) in new[] { (60, -1f), (300, 1f) })
        {
            var shoe = Node("Shoe", centre, 0, hub);
            shoe.localRotation = Rot(0, 0, a);
            B(shoe, new Vector3(into * 0.26f, radius, 0), new Vector3(0.2f, 0.56f, 0.46f), brass, null, 0.06f);
            foreach (var y in new[] { -0.15f, 0.15f }) Bolt(shoe, new Vector3(into * 0.26f, radius + y, -0.25f), 0.05f);
        }
        var angles = new[] { 0f, 90f, 180f, 270f, 360f };
        var zero = new[] { Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero };
        return Loop(root, id, hub, zero, new[] { 0f, 0f, 0f, 0f, 0f }, new[] { speed, speed, speed, speed, 0f }, 2, false, angles);
    }

    // Тело вращения с осью вдоль взгляда (колесо смотрит в -Z).
    static GameObject Disc(Transform parent, Vector3 at, Material mat, int sides, params Vector2[] profile)
    {
        var all = new Vector2[profile.Length + 2];
        all[0] = P(0, profile[0].y);
        profile.CopyTo(all, 1);
        all[all.Length - 1] = P(0, profile[profile.Length - 1].y);
        var go = L(parent, Vector3.zero, mat, sides, all);
        go.transform.localPosition = at;
        go.transform.localRotation = Rot(90, 0, 0);
        return go;
    }

    // Шестигранная головка болта на лицевой грани (локальные координаты родителя).
    static void Bolt(Transform parent, Vector3 at, float size) => Disc(parent, at, iron, 6, P(size, -0.03f), P(size, 0.02f), P(size * 0.6f, 0.035f));

    // Крепления колеса мастерской: каретка за ступицей на двух направляющих у косяков. После прохода уезжает вместе с колесом.
    static void WheelMounts(LoopMechanism wheel, float wall, float ceiling, Material mat)
    {
        var at = wheel.transform.position;
        var carriage = Node("Carriage", at, 0, wheel.transform);
        const float side = 3.85f;
        Disc(carriage, new Vector3(0, 0, 0.27f), mat, 24, P(0.28f, -0.12f), P(0.28f, 0.12f)); // подшипник и ось
        B(carriage, new Vector3(0, 0, wall - at.z - 0.09f), new Vector3(side * 2f, 0.2f, 0.12f), mat, null, 0.03f);
        foreach (var s in new[] { -1, 1 })
        {
            var shoe = new Vector3(s * side, 0, wall - at.z - 0.2f);
            B(carriage, shoe, new Vector3(0.42f, 0.7f, 0.16f), brass, null, 0.04f);
            foreach (var y in new[] { -0.24f, 0.24f }) Bolt(carriage, shoe + new Vector3(0, y, -0.1f), 0.065f);
            var rail = Group("Направляющая колеса", new Vector3(s * side, 0, wall - 0.07f)).transform;
            B(rail, new Vector3(0, ceiling / 2, 0.02f), new Vector3(0.22f, ceiling, 0.1f), mat, null, 0.02f);
            foreach (var y in new[] { 0.14f, 1.5f, 2.15f, ceiling - 0.14f })
            {
                B(rail, new Vector3(0, y, -0.01f), new Vector3(0.38f, 0.16f, 0.12f), brass, null, 0.025f);
                Bolt(rail, new Vector3(s * 0.13f, y, -0.08f), 0.035f);
            }
        }
        // Щели в полу и потолке: спицы уходят в приямок, а не сквозь доски.
        foreach (var (y, height) in new[] { (0.006f, 0.012f), (ceiling - 0.2f, 0.05f) })
        {
            var slot = Group("Щель колеса", new Vector3(0, y, at.z));
            Decor("Pit", new Vector3(0, y, at.z), new Vector3(7.3f, height, 0.54f), coal, slot.transform);
            foreach (var edge in new[] { -0.31f, 0.31f }) Decor("Lip", new Vector3(0, y + 0.004f, at.z + edge), new Vector3(7.4f, height + 0.012f, 0.08f), mat, slot.transform);
        }
    }

    // Порог прохода показывает то же, что решает MechanismGate: сплошная голубая черта и косяки — можно идти,
    // рваная тусклая черта — отбросит. Различается формой, а не только цветом.
    static void Threshold(MechanismGate gate, float z, float jamb, float half = 1.5f, float floor = 0f)
    {
        var root = Group("Порог прохода", new Vector3(0, floor, z));
        var open = Group("Open", root.transform.position).transform;
        var shut = Group("Shut", root.transform.position).transform;
        open.SetParent(root.transform, true);
        shut.SetParent(root.transform, true);
        var dim = Mat("ShutLine", "8A4430", 0.3f, 0f, 0.7f);
        var lit = Mat("OpenLine", "22B4F0", 0.5f, 0f, 1.5f); // насыщеннее обычного голубого: под эффектом остановки не выцветает в белый
        Decor("Line", new Vector3(0, floor + 0.022f, z), new Vector3(half * 2f, 0.016f, 0.07f), lit, open);
        foreach (var s in new[] { -1, 1 })
        {
            Decor("Jamb light", new Vector3(s * (half - 0.04f), floor + 0.62f, jamb), new Vector3(0.045f, 1.22f, 0.045f), lit, open);
            Decor("Corner", new Vector3(s * (half - 0.04f), floor + 0.022f, (z + jamb) / 2), new Vector3(0.05f, 0.016f, Mathf.Abs(jamb - z)), lit, open);
        }
        Point(open, new Vector3(0, 0.35f, 0.2f), "62C8F0", 3.2f, 1.1f);
        for (var x = -half + 0.2f; x <= half - 0.19f; x += 0.52f)
        {
            Decor("Dash", new Vector3(x, floor + 0.022f, z), new Vector3(0.2f, 0.016f, 0.06f), dim, shut);
            Decor("Cross dash", new Vector3(x + 0.26f, floor + 0.022f, z), new Vector3(0.045f, 0.016f, 0.26f), dim, shut);
        }
        open.gameObject.SetActive(false);
        var signal = root.AddComponent<GateSignal>();
        signal.gate = gate;
        signal.open = open.gameObject;
        signal.shut = shut.gameObject;
    }

    // Латунная табличка без букв: колесо с разрывом внизу и стрелка в него. Что делать, говорят цель и циферблат.
    static void GapPlaque(Vector3 wall, Vector3 outward)
    {
        var root = Node("Plaque", wall, Mathf.Atan2(-outward.x, -outward.z) * Mathf.Rad2Deg);
        B(root, Vector3.zero, new Vector3(0.72f, 0.72f, 0.04f), darkwood, null, 0.02f);
        B(root, new Vector3(0, 0, -0.025f), new Vector3(0.62f, 0.62f, 0.02f), soot);
        for (var a = -130; a <= 130; a += 26)
            B(root, Rot(0, 0, a) * new Vector3(0, 0.22f, -0.045f), new Vector3(0.11f, 0.04f, 0.02f), brass, Rot(0, 0, a), 0.006f);
        for (var a = -120; a <= 120; a += 60)
            B(root, Rot(0, 0, a) * new Vector3(0, 0.1f, -0.045f), new Vector3(0.024f, 0.2f, 0.018f), brass, Rot(0, 0, a), 0.005f);
        B(root, new Vector3(0, -0.13f, -0.045f), new Vector3(0.035f, 0.14f, 0.02f), brass);
        foreach (var s in new[] { -1, 1 }) B(root, new Vector3(s * 0.037f, -0.18f, -0.045f), new Vector3(0.03f, 0.11f, 0.02f), brass, Rot(0, 0, s * 42), 0.005f);
    }

    // Настенный фонарь на торцевой стене: латунная пластина, кронштейн и стеклянный колпак.
    static void Sconce(Vector3 wall, Vector3 outward, float range, float intensity, string hex = "FFB45E")
    {
        var root = Node("Sconce", wall);
        var face = Quaternion.LookRotation(outward);
        B(root, Vector3.zero, new Vector3(0.22f, 0.46f, 0.07f), brass, face);
        Rod(root, outward * 0.2f + Vector3.up * 0.14f, 0.022f, 0.4f, brass, face * Rot(90, 0, 0));
        Lantern(root, outward * 0.4f + Vector3.down * 0.04f, hex, 1.15f);
        Point(root, outward * 0.55f, hex, range, intensity).gameObject.AddComponent<Flicker>().amount = 0.05f;
    }

    // Стул, которым подпёрта дверь камеры: без коллизий, чтобы не загораживать проход.
    static void PropChair(Vector3 floor)
    {
        var root = Group("Стул у двери камеры", floor);
        var holder = Node("Chair", floor + Vector3.up * 0.039f, 0, root.transform); // наклонённый стул стоит на двух ножках, а не тонет в полу
        foreach (var s in new[] { -1, 1 })
        {
            B(holder, new Vector3(s * 0.2f, 0.24f, -0.16f), new Vector3(0.05f, 0.48f, 0.05f), darkwood);
            B(holder, new Vector3(s * 0.2f, 0.5f, 0.17f), new Vector3(0.05f, 1.0f, 0.05f), darkwood);
        }
        B(holder, new Vector3(0, 0.49f, 0), new Vector3(0.46f, 0.05f, 0.4f), wood);
        foreach (var y in new[] { 0.72f, 0.94f }) B(holder, new Vector3(0, y, 0.17f), new Vector3(0.42f, 0.07f, 0.04f), wood);
        holder.localRotation = Rot(-14, 0, 0); // спинкой в дверь
        When(root, "cell_door_held");
    }

    // Упавший поднос: латунное блюдо с бортом, опрокинутые чашки и лужа.
    static void FallenTray(Transform parent, Vector3 at)
    {
        var n = Node("Tray", at, 18, parent);
        L(n, Vector3.up * 0.01f, brass, 28, P(0, 0), P(0.42f, 0), P(0.46f, 0.07f), P(0.43f, 0.075f), P(0.4f, 0.025f), P(0, 0.025f));
        var china = Plain("China", "D9D4C6", 0.55f);
        foreach (var (x, z, tip) in new[] { (0.62f, 0.1f, 90f), (-0.18f, 0.52f, 74f), (0.12f, -0.08f, 0f) })
            L(n, new Vector3(x, tip > 0 ? 0.07f : 0.04f, z), china, 14, P(0, 0), P(0.05f, 0), P(0.075f, 0.13f), P(0.065f, 0.13f), P(0.04f, 0.015f)).transform.localRotation = Rot(tip, x * 300, 0);
        L(n, new Vector3(0.5f, 0.006f, 0.34f), Mat("Saline", "6C8A86", 0.9f), 18, P(0, 0.002f), P(0.27f, 0), P(0, 0.003f));
        Point(n, new Vector3(0, 0.7f, 0), "E3C27E", 2.2f, 1.1f);
    }

    static Transform Chain(Transform parent, Vector3 top, float length)
    {
        var links = Node("Links", Vector3.zero, 0, parent);
        links.localPosition = Vector3.zero;
        links.localRotation = Quaternion.identity;
        for (var y = 0f; y < length; y += 0.14f)
            B(links, top - new Vector3(0, y, 0), new Vector3(0.05f, 0.12f, y % 0.28f < 0.14f ? 0.1f : 0.03f), iron, null, 0.01f);
        return links;
    }

    static GameObject Arch(Vector3 at, float half, float height)
    {
        var root = Group("Соборная арка", at);
        foreach (var s in new[] { -1, 1 })
        {
            Box("Pier", at + new Vector3(s * half, height / 2, 0), new Vector3(0.9f, height, 0.9f), stone, root.transform);
            Decor("Cap", at + new Vector3(s * half, height + 0.1f, 0), new Vector3(1.1f, 0.2f, 1.1f), stone, root.transform);
        }
        Decor("Lintel", at + new Vector3(0, height + 0.5f, 0), new Vector3(half * 2 + 1.2f, 0.8f, 0.9f), stone, root.transform);
        Decor("Keystone", at + new Vector3(0, height + 0.5f, -0.48f), new Vector3(0.6f, 0.9f, 0.1f), brass, root.transform);
        return root;
    }

    // Сбитый фонарь читается силуэтом: целый цоколь, надломленный ствол, пустая рама головы и стекло на мостовой.
    static void BrokenLamp(Vector3 floor)
    {
        var n = Node("Разбитый фонарь", floor);
        L(n, Vector3.zero, iron, 12, P(0, 0), P(0.25f, 0), P(0.21f, 0.12f), P(0.11f, 0.3f), P(0.085f, 0.72f), P(0, 0.66f));
        var post = Node("Bent", floor + Vector3.up * 0.7f, 0, n);
        post.localRotation = Rot(0, 0, 25);
        Rod(post, Vector3.up * 1.1f, 0.06f, 2.2f, iron);
        B(post, Vector3.up * 0.05f, new Vector3(0.17f, 0.09f, 0.17f), iron, Rot(0, 20, 14));
        var head = Node("Head", post.TransformPoint(Vector3.up * 2.2f), 0, post);
        head.localRotation = Rot(0, 0, 22);
        B(head, Vector3.zero, new Vector3(0.26f, 0.05f, 0.26f), iron);
        B(head, Vector3.up * 0.46f, new Vector3(0.42f, 0.05f, 0.42f), iron);
        L(head, Vector3.up * 0.48f, iron, 4, P(0.27f, 0), P(0.06f, 0.18f), P(0, 0.24f));
        foreach (var x in new[] { -1, 1 })
        foreach (var z in new[] { -1, 1 })
            B(head, new Vector3(x * 0.15f, 0.23f, z * 0.15f), new Vector3(0.025f, 0.47f, 0.025f), iron, Rot(-z * 8, 0, x * 8), 0.004f);
        B(head, new Vector3(-0.08f, 0.12f, -0.16f), new Vector3(0.09f, 0.2f, 0.008f), GlassOf("9FD8C8"), Rot(0, 0, 24), 0);
        Point(head, Vector3.up * 0.2f, "FFB45E", 2.8f, 0.8f).gameObject.AddComponent<Flicker>().amount = 0.75f;
        for (var i = 0; i < 18; i++)
            B(n, new Vector3(Roll(-1.5f, 0.5f), 0.015f, Roll(-0.7f, 0.7f)), new Vector3(Roll(0.05f, 0.14f), 0.012f, Roll(0.03f, 0.09f)), GlassOf("9FD8C8"), Rot(0, Roll(0, 180), 0), 0.002f);
    }

    // Каменная арка северных ворот: устои с фонарями, клинчатый свод, прутья над перемычкой и блок аварийной цепи.
    static void GateArch(float z)
    {
        foreach (var s in new[] { -1, 1 })
        {
            Box("Gate pier", new Vector3(s * 1.92f, 2.05f, z), new Vector3(0.52f, 4.1f, 0.72f), stone);
            Decor("Plinth", new Vector3(s * 1.92f, 0.22f, z), new Vector3(0.66f, 0.44f, 0.86f), stone);
            Decor("Capital", new Vector3(s * 1.92f, 4.14f, z), new Vector3(0.72f, 0.2f, 0.92f), stone);
            Sconce(new Vector3(s * 1.92f, 2.95f, z - 0.395f), Vector3.back, 5.5f, 0.6f);
        }
        const float rx = 1.92f, ry = 1.25f, foot = 4.24f;
        var arch = Node("Gate arch", new Vector3(0, foot, z));
        for (var a = 10; a < 180; a += 20)
        {
            var at = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * rx, Mathf.Sin(a * Mathf.Deg2Rad) * ry, 0);
            var along = Mathf.Atan2(Mathf.Cos(a * Mathf.Deg2Rad) * ry, -Mathf.Sin(a * Mathf.Deg2Rad) * rx) * Mathf.Rad2Deg;
            B(arch, at, new Vector3(0.66f, 0.38f, a == 90 ? 0.7f : 0.56f), stone, Rot(0, 0, along), 0.03f);
        }
        for (var x = -1.4f; x <= 1.41f; x += 0.35f)
        {
            var top = ry * Mathf.Sqrt(1f - x * x / (rx * rx)) - 0.12f;
            Rod(arch, new Vector3(x, top / 2, 0), 0.032f, top, iron);
        }
        // Блок над цепью: видно, что она идёт к перемычке решётки.
        var pulley = Node("Pulley", new Vector3(2.3f, 3.34f, z - 0.55f));
        Disc(pulley, Vector3.zero, iron, 14, P(0.15f, -0.04f), P(0.17f, -0.015f), P(0.12f, 0f), P(0.17f, 0.015f), P(0.15f, 0.04f));
        Bolt(pulley, new Vector3(0, 0, -0.06f), 0.04f);
        B(pulley, new Vector3(-0.13f, 0.02f, 0.1f), new Vector3(0.36f, 0.07f, 0.06f), brass);
        B(pulley, new Vector3(-0.27f, 0.02f, 0.18f), new Vector3(0.09f, 0.2f, 0.2f), brass);
    }
}

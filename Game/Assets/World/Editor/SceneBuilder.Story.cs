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

    // Вертикальная шестерня-колесо со спицами; в одном месте спиц нет — это просвет.
    static LoopMechanism Wheel(string id, Vector3 centre, float radius, float speed, Material mat)
    {
        var root = Group("Шестерня", centre);
        var hub = Node("Hub", centre, 0, root.transform);
        L(hub, Vector3.zero, brass, 24, P(0.4f, -0.2f), P(0.45f, 0), P(0.4f, 0.2f)).transform.localRotation = Rot(90, 0, 0);
        for (var a = 0; a < 360; a += 20)
        {
            if (a <= 50 || a >= 310) continue; // просвет у верхней спицы: внизу, когда колесо повёрнуто на 180°
            var spoke = Node("Spoke", centre, 0, hub);
            spoke.localRotation = Rot(0, 0, a);
            B(spoke, new Vector3(0, radius / 2, 0), new Vector3(0.22f, radius, 0.3f), mat);
            B(spoke, new Vector3(0, radius, 0), new Vector3(0.6f, 0.35f, 0.4f), brass);
        }
        var angles = new[] { 0f, 90f, 180f, 270f, 360f };
        var zero = new[] { Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero };
        return Loop(root, id, hub, zero, new[] { 0f, 0f, 0f, 0f, 0f }, new[] { speed, speed, speed, speed, 0f }, 2, false, angles);
    }

    // Стул, которым подпёрта дверь камеры: без коллизий, чтобы не загораживать проход.
    static void PropChair(Vector3 floor)
    {
        var root = Group("Стул у двери камеры", floor);
        var holder = Node("Chair", floor, 0, root.transform);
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

    static void BrokenLamp(Vector3 floor)
    {
        var n = Node("Разбитый фонарь", floor);
        Rod(n, Vector3.up * 1.7f, 0.06f, 3.4f, iron);
        B(n, new Vector3(0, 3.5f, 0), new Vector3(0.45f, 0.5f, 0.45f), soot);
        for (var i = 0; i < 7; i++)
            B(n, new Vector3(Roll(-0.7f, 0.7f), 0.01f, Roll(-0.7f, 0.7f)), new Vector3(0.12f, 0.01f, 0.08f), GlassOf("9FD8C8"), Rot(0, Roll(0, 180), 0));
    }
}

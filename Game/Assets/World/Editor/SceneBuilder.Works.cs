using UnityEngine;

// Видимые крепления механизмов мастерской и лечебницы. Коллайдеры и состояния задаются там же, где раньше.
public static partial class SceneBuilder
{
    // Лезвие стоит на стойке с башмаком в пазу; паз кончается упорами у стен.
    static void BladeMounts(Transform blade, float z)
    {
        B(blade, new Vector3(0, -0.73f, 0.09f), new Vector3(0.11f, 0.5f, 0.07f), iron, null, 0.02f);
        B(blade, new Vector3(0, -0.5f, 0.09f), new Vector3(0.18f, 0.12f, 0.1f), brass, null, 0.02f);
        B(blade, new Vector3(0, -0.955f, 0.05f), new Vector3(0.42f, 0.07f, 0.24f), brass, null, 0.02f);
        var track = Group("Направляющая лезвия", new Vector3(0, 0, z)).transform;
        Decor("Slot", new Vector3(0, 0.008f, z + 0.05f), new Vector3(10.4f, 0.016f, 0.14f), coal, track);
        foreach (var edge in new[] { -0.07f, 0.17f }) Decor("Rail", new Vector3(0, 0.022f, z + edge), new Vector3(10.4f, 0.036f, 0.045f), iron, track);
        foreach (var s in new[] { -1, 1 })
        {
            Decor("Buffer", new Vector3(s * 5.35f, 0.13f, z + 0.05f), new Vector3(0.22f, 0.26f, 0.4f), brass, track);
            Decor("Wall shoe", new Vector3(s * 5.75f, 0.13f, z + 0.05f), new Vector3(0.6f, 0.1f, 0.18f), iron, track);
        }
    }

    // Привод противовеса: балка с двумя шкивами над платформой, вал по потолку и тяга к часам привода.
    static void DriveWorks(Vector3 lift, Vector3 drive, float ceiling)
    {
        var root = Group("Тяги привода", lift).transform;
        var top = ceiling - 0.28f;
        Decor("Beam", new Vector3(lift.x, top + 0.08f, lift.z), new Vector3(3f, 0.18f, 0.22f), darkwood, root);
        foreach (var s in new[] { -1, 1 })
        {
            var at = new Vector3(lift.x + s * 1.1f, top - 0.1f, lift.z + s * 1.1f);
            Decor("Cross beam", new Vector3(at.x, top + 0.08f, lift.z + s * 0.55f), new Vector3(0.14f, 0.14f, 1.2f), darkwood, root);
            Disc(Node("Pulley", at, 90, root), Vector3.zero, iron, 14, P(0.16f, -0.05f), P(0.19f, -0.02f), P(0.13f, 0f), P(0.19f, 0.02f), P(0.16f, 0.05f));
            // Направляющие платформы с зубом на среднем положении.
            var post = new Vector3(lift.x + s * 1.32f, 0, lift.z - s * 1.32f);
            Decor("Guide", post + Vector3.up * top / 2, new Vector3(0.1f, top, 0.1f), iron, root);
            Decor("Notch", post + new Vector3(-s * 0.07f, 1.08f, 0), new Vector3(0.1f, 0.1f, 0.18f), brass, root);
        }
        var shaft = Node("Shaft", Vector3.zero, 0, root);
        var corner = new Vector3(drive.x, top, lift.z);
        Decor("Shaft x", (new Vector3(lift.x, top, lift.z) + corner) / 2, new Vector3(Mathf.Abs(drive.x - lift.x), 0.07f, 0.07f), brass, shaft);
        Decor("Shaft z", new Vector3(drive.x, top, (lift.z + drive.z) / 2), new Vector3(0.07f, 0.07f, Mathf.Abs(lift.z - drive.z)), brass, shaft);
        Decor("Drop", new Vector3(drive.x, (top + 0.55f) / 2, drive.z + 0.24f), new Vector3(0.05f, top - 0.55f, 0.05f), brass, shaft);
        foreach (var at in new[] { corner, new Vector3(drive.x, top, drive.z + 0.24f) })
            Decor("Gearbox", at, new Vector3(0.22f, 0.22f, 0.22f), iron, shaft);

        // Средний фиксатор: стойка с защёлкой. До фиксации она отведена, после — входит под настил.
        var stand = Group("Стойка фиксатора", new Vector3(-1.85f, 0, lift.z)).transform;
        Decor("Post", new Vector3(-1.85f, 0.55f, lift.z), new Vector3(0.16f, 1.1f, 0.16f), iron, stand);
        Decor("Base", new Vector3(-1.85f, 0.04f, lift.z), new Vector3(0.4f, 0.08f, 0.4f), brass, stand);
        Decor("Collar", new Vector3(-1.85f, 1.08f, lift.z), new Vector3(0.24f, 0.2f, 0.24f), brass, stand);
        var open = Group("Защёлка отведена", new Vector3(-1.85f, 1.08f, lift.z));
        Decor("Bolt", new Vector3(-1.93f, 1.08f, lift.z), new Vector3(0.28f, 0.09f, 0.09f), iron, open.transform);
        Decor("Handle", new Vector3(-1.8f, 1.32f, lift.z), new Vector3(0.06f, 0.34f, 0.06f), brass, open.transform).transform.rotation = Rot(0, 0, -34);
        When(open, "", "workshop_platform_fixed");
        var shut = Group("Защёлка в пазу", new Vector3(-1.85f, 1.08f, lift.z));
        Decor("Bolt", new Vector3(-2.2f, 1.08f, lift.z), new Vector3(0.6f, 0.09f, 0.09f), iron, shut.transform);
        Decor("Handle", new Vector3(-1.9f, 1.32f, lift.z), new Vector3(0.06f, 0.34f, 0.06f), brass, shut.transform).transform.rotation = Rot(0, 0, 34);
        When(shut, "workshop_platform_fixed");
    }

    // Колокола маятника: настоящий удар качает свой колокол, эхо звучит при неподвижном.
    static void BellFrame(Pendulum pendulum, Vector3 pivot)
    {
        var root = Group("Звонница", pivot).transform;
        Decor("Beam", pivot + Vector3.up * 0.12f, new Vector3(2.3f, 0.2f, 0.24f), darkwood, root);
        foreach (var s in new[] { -1, 1 })
        {
            Decor("Hanger", pivot + new Vector3(s * 1.05f, 1.7f, 0), new Vector3(0.05f, 3f, 0.05f), iron, root);
            Decor("Cap", pivot + new Vector3(s * 1.15f, 0.12f, 0), new Vector3(0.14f, 0.28f, 0.3f), brass, root);
        }
        var dial = Node("Dial", pivot + new Vector3(0, 0.55f, -0.02f), 0, root);
        Disc(dial, Vector3.zero, brass, 28, P(0.36f, -0.06f), P(0.4f, -0.02f), P(0.4f, 0.05f), P(0.34f, 0.07f));
        Disc(dial, new Vector3(0, 0, -0.07f), Mat("Dial", "E8E0CC", 0.2f), 24, P(0.31f, -0.01f), P(0.31f, 0.01f));
        B(dial, new Vector3(0, 0.1f, -0.095f), new Vector3(0.025f, 0.22f, 0.01f), soot);
        B(dial, new Vector3(0.07f, 0, -0.095f), new Vector3(0.15f, 0.025f, 0.01f), soot);
        pendulum.bells = new Transform[2];
        for (var i = 0; i < 2; i++)
        {
            var bell = Node("Bell", pivot + new Vector3(i == 0 ? -0.72f : 0.72f, 0.02f, 0), 0, root);
            L(bell, Vector3.zero, brass, 18, P(0, -0.5f), P(0.24f, -0.48f), P(0.21f, -0.42f), P(0.14f, -0.28f), P(0.12f, -0.12f), P(0.05f, -0.07f), P(0.025f, 0), P(0, 0));
            L(bell, Vector3.zero, iron, 8, P(0, -0.58f), P(0.045f, -0.54f), P(0.012f, -0.49f), P(0, -0.2f));
            pendulum.bells[i] = bell;
        }
    }

    // Крылья различаются с порога: южное — каменные устои и тёплые фонари, северное — холодный свет и ржавые трубы.
    static void WingFacades()
    {
        var south = Group("Устои южного крыла", new Vector3(0, 0, 11.6f)).transform;
        foreach (var s in new[] { -1, 1 })
        {
            Box("Pier", new Vector3(s * 1.82f, 1.9f, 11.6f), new Vector3(0.5f, 3.8f, 0.66f), stone, south);
            Decor("Capital", new Vector3(s * 1.82f, 3.88f, 11.6f), new Vector3(0.66f, 0.18f, 0.82f), stone, south);
            Sconce(new Vector3(s * 1.82f, 2.55f, 11.24f), Vector3.back, 5.5f, 0.8f);
        }
        var north = Group("Трубы северного крыла", new Vector3(-6.8f, 0, 9.5f)).transform;
        var rust = Mat("Rust", "6E3F26", 0.25f, 0.7f);
        foreach (var z in new[] { 7.55f, 7.8f })
            Decor("Pipe", new Vector3(-6.82f, 2.2f, z), new Vector3(0.11f, 4.4f, 0.11f), rust, north);
        foreach (var y in new[] { 0.5f, 2.1f, 3.9f }) Decor("Clamp", new Vector3(-6.82f, y, 7.67f), new Vector3(0.15f, 0.1f, 0.46f), iron, north);
        Sconce(new Vector3(-6.82f, 2.6f, 11.15f), Vector3.right, 5.5f, 1f, "8FE0B8");
    }

    // Решётка вместо сплошной плиты: коллайдер тот же, но сквозь прутья видно камеру и ученика.
    static GameObject Grille(string name, Vector3 centre, Vector3 size)
    {
        var root = Group(name, centre);
        root.AddComponent<BoxCollider>().size = size;
        Bars(root.transform, Vector3.zero, size.x > size.z, Mathf.Max(size.x, size.z), size.y);
        return root;
    }

    static void Bars(Transform parent, Vector3 centre, bool alongX, float length, float height)
    {
        var along = alongX ? Vector3.right : Vector3.forward;
        Vector3 Sized(float run, float tall, float deep) => alongX ? new Vector3(run, tall, deep) : new Vector3(deep, tall, run);
        var count = Mathf.Max(2, Mathf.RoundToInt(length / 0.19f));
        for (var i = 1; i < count; i++) Rod(parent, centre + along * (length * (i / (float)count - 0.5f)), 0.02f, height, iron);
        foreach (var y in new[] { -height / 2 + 0.07f, -height * 0.12f, height / 2 - 0.16f })
            B(parent, centre + Vector3.up * y, Sized(length, 0.07f, 0.075f), iron, null, 0.015f);
        foreach (var s in new[] { -1, 1 }) B(parent, centre + along * (s * (length / 2 - 0.04f)), Sized(0.09f, height, 0.1f), iron, null, 0.02f);
    }

    // Створка камеры: рама с прутьями, замочный щит и петли — двигается вместе с петлёй времени.
    static void CellDoor(Transform slab)
    {
        Bars(slab, new Vector3(0, 1.3f, 0), false, 1.6f, 2.6f);
        B(slab, new Vector3(0, 1.1f, -0.52f), new Vector3(0.11f, 0.34f, 0.26f), brass, null, 0.025f);
        B(slab, new Vector3(0.07f, 1.1f, -0.52f), new Vector3(0.04f, 0.1f, 0.05f), soot);
        foreach (var y in new[] { 0.45f, 2.15f }) B(slab, new Vector3(0, y, 0.74f), new Vector3(0.13f, 0.16f, 0.16f), brass, null, 0.03f);
    }

    // Ключ от архива с бумажной биркой лежит на вернувшемся листке.
    static void ArchiveKey(Transform sheet, Vector3 at)
    {
        Decor("Key shaft", at, new Vector3(0.025f, 0.018f, 0.2f), brass, sheet);
        foreach (var z in new[] { 0.06f, 0.095f }) Decor("Key bit", at + new Vector3(0.03f, 0, z), new Vector3(0.045f, 0.018f, 0.018f), brass, sheet);
        foreach (var (x, z, w, d) in new[] { (0f, -0.15f, 0.09f, 0.018f), (0f, -0.1f, 0.09f, 0.018f), (-0.037f, -0.125f, 0.018f, 0.06f), (0.037f, -0.125f, 0.018f, 0.06f) })
            Decor("Key bow", at + new Vector3(x, 0, z), new Vector3(w, 0.018f, d), brass, sheet);
        Decor("Key tag", at + new Vector3(-0.08f, -0.004f, -0.13f), new Vector3(0.07f, 0.008f, 0.1f), wine, sheet);
    }

    // Печь: дверца с задвижкой, труба в стену.
    static void StoveWorks(Transform stove, Vector3 at)
    {
        var rust = Mat("Rust", "6E3F26", 0.25f, 0.7f);
        var face = at.x + 0.47f;
        Decor("Top plate", new Vector3(at.x, 1.19f, at.z), new Vector3(1.02f, 0.05f, 1.02f), iron, stove);
        Decor("Firebox frame", new Vector3(face, 0.55f, at.z), new Vector3(0.05f, 0.56f, 0.6f), iron, stove);
        // Дверца закрыта, пока в топке пепел; после перемотки она распахнута.
        var shut = Group("Дверца закрыта", new Vector3(face, 0.55f, at.z));
        shut.transform.SetParent(stove, true);
        Decor("Firebox door", new Vector3(face + 0.03f, 0.55f, at.z), new Vector3(0.03f, 0.44f, 0.48f), rust, shut.transform);
        Decor("Latch", new Vector3(face + 0.07f, 0.55f, at.z - 0.16f), new Vector3(0.05f, 0.05f, 0.14f), brass, shut.transform);
        When(shut, "", "stove_restored");
        var open = Group("Дверца открыта", new Vector3(face, 0.55f, at.z));
        open.transform.SetParent(stove, true);
        Decor("Firebox mouth", new Vector3(face + 0.032f, 0.55f, at.z), new Vector3(0.012f, 0.42f, 0.46f), coal, open.transform);
        Decor("Firebox door", new Vector3(face + 0.27f, 0.55f, at.z + 0.25f), new Vector3(0.48f, 0.44f, 0.03f), rust, open.transform);
        Decor("Latch", new Vector3(face + 0.42f, 0.55f, at.z + 0.29f), new Vector3(0.14f, 0.05f, 0.05f), brass, open.transform);
        When(open, "stove_restored");
        foreach (var y in new[] { 0.43f, 0.5f }) Decor("Ember slit", new Vector3(face + 0.05f, y - 0.06f, at.z + 0.06f), new Vector3(0.012f, 0.025f, 0.22f), flame, stove);
        Decor("Pipe", new Vector3(at.x - 0.28f, 2.3f, at.z + 0.25f), new Vector3(0.2f, 2.2f, 0.2f), iron, stove);
        Decor("Elbow", new Vector3(at.x - 0.65f, 3.35f, at.z + 0.25f), new Vector3(0.95f, 0.2f, 0.2f), iron, stove);
        Point(stove, stove.InverseTransformPoint(new Vector3(face + 0.35f, 0.45f, at.z)), "FF8A3C", 2.4f, 0.7f).gameObject.AddComponent<Flicker>().amount = 0.3f;
    }
}

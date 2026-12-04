using System;
using UnityEngine;

// Архив и собор: различимые документы, сейф, рисунок Эмили, рычаги и заслонки.
public static partial class SceneBuilder
{
    // Плоский значок в плоскости XY узла, лицом в +Z: ключ, луна, песочные часы, колокол.
    static void Symbol(Transform parent, Vector3 at, string kind, float s, Material mat, Material back)
    {
        void Bar(float x, float y, float w, float h, float turn = 0) =>
            B(parent, at + new Vector3(x, y, 0) * s, new Vector3(w * s, h * s, 0.006f), mat, Rot(0, 0, turn), 0);
        if (kind == "key")
        {
            foreach (var d in new[] { -1, 1 }) { Bar(-0.28f, d * 0.17f, 0.34f, 0.09f); Bar(-0.28f + d * 0.14f, 0, 0.09f, 0.34f); }
            Bar(0.14f, 0, 0.56f, 0.1f);
            Bar(0.38f, -0.14f, 0.09f, 0.22f);
            Bar(0.2f, -0.11f, 0.09f, 0.16f);
        }
        else if (kind == "moon")
        {
            Disc(parent, at, mat, 18, P(0.36f * s, -0.003f), P(0.36f * s, 0.003f));
            Disc(parent, at + new Vector3(0.18f, 0.1f, 0) * s + Vector3.forward * 0.004f, back, 18, P(0.3f * s, -0.003f), P(0.3f * s, 0.003f));
        }
        else if (kind == "hourglass")
        {
            foreach (var d in new[] { -1, 1 }) { Bar(0, d * 0.38f, 0.58f, 0.09f); Bar(0, 0, 0.08f, 0.9f, d * 31f); }
        }
        else
        {
            Bar(0, 0.28f, 0.2f, 0.12f);
            Bar(0, 0.1f, 0.36f, 0.26f);
            Bar(0, -0.12f, 0.46f, 0.2f);
            Bar(0, -0.25f, 0.68f, 0.09f);
            Bar(0, -0.37f, 0.14f, 0.12f);
        }
    }

    // Три газеты: дата на одном и том же месте, а метка своя — штамп, подпалина или надрыв с обведённой датой.
    static Action<Transform> News(string flag) => item =>
    {
        var floor = -item.GetComponent<BoxCollider>().size.y / 2;
        Sheet("newspaper", "D8D0BC", 0.38f, 0.48f)(item);
        var top = floor + 0.017f;
        B(item, new Vector3(0, top, -0.17f), new Vector3(0.24f, 0.003f, 0.035f), soot, null, 0);
        if (flag == "news_dead_read")
        {
            var red = Plain("WaxRed", "8E2028", 0.55f);
            L(item, new Vector3(0.09f, top, 0.1f), red, 20, P(0.062f, 0), P(0.075f, 0), P(0.075f, 0.004f), P(0.062f, 0.004f), P(0.062f, 0));
            B(item, new Vector3(0.09f, top + 0.002f, 0.1f), new Vector3(0.1f, 0.004f, 0.022f), red, Rot(0, 28, 0), 0);
        }
        else if (flag == "news_fire_read")
        {
            var scorch = Mat("Scorch", "6A3A1C", 0.05f);
            foreach (var (x, z, w, turn) in new[] { (0.17f, 0.22f, 0.1f, 20f), (0.11f, 0.235f, 0.07f, 55f), (0.185f, 0.15f, 0.07f, 74f), (0.13f, 0.18f, 0.05f, 10f) })
            {
                B(item, new Vector3(x - 0.012f, top, z - 0.012f), new Vector3(w * 1.25f, 0.004f, w * 0.9f), scorch, Rot(0, turn, 0), 0);
                B(item, new Vector3(x, top + 0.003f, z), new Vector3(w, 0.004f, w * 0.7f), soot, Rot(0, turn, 0), 0);
            }
        }
        else
        {
            var ink = Mat("Ink", "27406E", 0.2f);
            L(item, new Vector3(0.06f, top + 0.002f, -0.17f), ink, 18, P(0.04f, 0), P(0.05f, 0), P(0.05f, 0.003f), P(0.04f, 0.003f), P(0.04f, 0));
            for (var i = 0; i < 6; i++)
                B(item, new Vector3(-0.17f + i * 0.036f, top, 0.07f + (i % 2) * 0.022f), new Vector3(0.05f, 0.004f, 0.008f), coal, Rot(0, i % 2 == 0 ? -34 : 34, 0), 0);
        }
    };

    // Направляющий свет: подвесная лампа и тёплое пятно под ней. Без источника света — кадр не дорожает.
    static void Pendant(Vector3 floor)
    {
        var root = Group("Лампа над находкой", floor).transform;
        Decor("Cord", floor + Vector3.up * 3.2f, new Vector3(0.015f, 1.4f, 0.015f), soot, root);
        L(Node("Shade", floor + Vector3.up * 2.35f, 0, root), Vector3.zero, brass, 18, P(0.26f, 0), P(0.24f, 0.05f), P(0.12f, 0.16f), P(0.03f, 0.19f), P(0, 0.19f));
        L(Node("Bulb", floor + Vector3.up * 2.31f, 0, root), Vector3.zero, flame, 10, P(0, -0.055f), P(0.05f, -0.03f), P(0.06f, 0.02f), P(0, 0.05f));
        Quad(root, new Vector3(0, 0.035f, 0), 2.3f, 2.3f, Soft("LampPool", new Color(1f, 0.68f, 0.32f, 0.3f), true), Rot(90, 0, 0));
    }

    // Сейф: четыре отдельных диска, под каждым свой знак; стрелка сверху показывает чтение с конца.
    static Action<Transform> SafeCase => item =>
    {
        var size = item.GetComponent<BoxCollider>().size;
        var front = size.z / 2;
        B(item, Vector3.zero, size, iron, null, 0.025f);
        B(item, new Vector3(0, 0, front + 0.006f), new Vector3(size.x - 0.05f, size.y - 0.05f, 0.012f), soot, null, 0.004f);
        var signs = new[] { "moon", "bell", "key", "hourglass" };
        for (var i = 0; i < 4; i++)
        {
            var x = -0.165f + i * 0.11f;
            Disc(item, new Vector3(x, 0.055f, front + 0.026f), brass, 20, P(0.046f, -0.014f), P(0.046f, 0.006f), P(0.03f, 0.016f));
            B(item, new Vector3(x, 0.083f, front + 0.046f), new Vector3(0.008f, 0.022f, 0.004f), soot, null, 0);
            B(item, new Vector3(x, -0.085f, front + 0.016f), new Vector3(0.09f, 0.09f, 0.006f), brass, null, 0.004f);
            B(item, new Vector3(x, -0.085f, front + 0.021f), new Vector3(0.076f, 0.076f, 0.004f), coal, null, 0);
            Symbol(item, new Vector3(x, -0.085f, front + 0.027f), signs[i], 0.075f, Mat("SafeSign", "E3C27E", 0.3f, 0.2f, 0.7f), coal);
        }
        // Для смотрящего правая сторона сейфа — его -X: стрелка идёт справа налево.
        B(item, new Vector3(0, 0.165f, front + 0.018f), new Vector3(0.38f, 0.01f, 0.006f), brass, null, 0);
        foreach (var d in new[] { -1, 1 }) B(item, new Vector3(0.175f, 0.165f + d * 0.016f, front + 0.018f), new Vector3(0.05f, 0.01f, 0.006f), brass, Rot(0, 0, -d * 38), 0);
        Point(item, new Vector3(0, 0.34f, front + 0.4f), "FFC98A", 1.8f, 0.9f); // свет только у сейфа: диски и знаки читаются
        foreach (var y in new[] { -0.14f, 0.14f }) B(item, new Vector3(-size.x / 2 - 0.012f, y, front - 0.02f), new Vector3(0.03f, 0.09f, 0.03f), brass, null, 0.01f);
    };

    // Детский рисунок: дом, солнце и дерево цветными карандашами.
    static void Drawing(Transform parent, Vector3 at, Quaternion turn)
    {
        var node = Node("Рисунок Эмили", at, 0, parent);
        node.rotation = turn;
        B(node, Vector3.zero, new Vector3(0.24f, 0.17f, 0.004f), Mat("CrayonPaper", "8F877A", 0.05f), null, 0);
        var sun = Mat("CrayonSun", "C98612", 0.05f);
        var roof = Mat("CrayonRoof", "A8362E", 0.1f);
        var leaf = Mat("CrayonLeaf", "3F7D46", 0.1f);
        Disc(node, new Vector3(0.075f, 0.045f, 0.004f), sun, 12, P(0.022f, -0.001f), P(0.022f, 0.001f));
        B(node, new Vector3(-0.035f, -0.03f, 0.004f), new Vector3(0.075f, 0.055f, 0.002f), Mat("CrayonWall", "4A6FA5", 0.1f), null, 0);
        foreach (var d in new[] { -1, 1 }) B(node, new Vector3(-0.035f + d * 0.022f, 0.012f, 0.005f), new Vector3(0.062f, 0.012f, 0.002f), roof, Rot(0, 0, -d * 36), 0);
        B(node, new Vector3(0.062f, -0.045f, 0.004f), new Vector3(0.008f, 0.04f, 0.002f), roof, null, 0);
        Disc(node, new Vector3(0.062f, -0.012f, 0.004f), leaf, 10, P(0.024f, -0.001f), P(0.024f, 0.001f));
    }

    // Рычаг на тумбе. Свой — с шестернёй часовщика; подменный — с красным завитком Первого Артура.
    static Action<Transform> LeverCase(bool forged) => item =>
    {
        var size = item.GetComponent<BoxCollider>().size;
        var floor = -size.y / 2;
        var front = size.z / 2;
        B(item, new Vector3(0, floor + 0.09f, 0), new Vector3(size.x, 0.18f, size.z), forged ? darkwood : iron, null, 0.03f);
        B(item, new Vector3(0, floor + 0.2f, 0), new Vector3(0.07f, 0.05f, size.z + 0.03f), brass, null, 0.012f);
        var arm = Node("Arm", item.position, 0, item);
        arm.localPosition = new Vector3(0, floor + 0.2f, 0);
        arm.localRotation = Rot(forged ? 26 : -26, 0, 0);
        Rod(arm, new Vector3(0, 0.22f, 0), 0.024f, 0.44f, forged ? brass : iron);
        L(arm, new Vector3(0, 0.45f, 0), forged ? Plain("WaxRed", "8E2028", 0.55f) : brass, 12, P(0, -0.05f), P(0.045f, -0.03f), P(0.052f, 0.01f), P(0.03f, 0.045f), P(0, 0.05f));
        if (forged)
        {
            var red = Plain("WaxRed", "8E2028", 0.55f);
            for (var i = 0; i < 11; i++)
            {
                var a = i * 0.72f;
                var r = 0.07f - i * 0.0052f;
                B(item, new Vector3(Mathf.Cos(a) * r, floor + 0.09f + Mathf.Sin(a) * r, front + 0.008f), new Vector3(0.018f, 0.018f, 0.008f), red, null, 0.004f);
            }
            return;
        }
        Disc(item, new Vector3(0, floor + 0.09f, front + 0.01f), brass, 16, P(0.052f, -0.008f), P(0.052f, 0.006f));
        for (var i = 0; i < 8; i++) B(item, Rot(0, 0, i * 45) * new Vector3(0, 0.062f, 0) + new Vector3(0, floor + 0.09f, front + 0.01f), new Vector3(0.022f, 0.022f, 0.012f), brass, Rot(0, 0, i * 45), 0);
        Disc(item, new Vector3(0, floor + 0.09f, front + 0.018f), soot, 10, P(0.016f, -0.003f), P(0.016f, 0.003f));
    };

    static void Slats(Transform slab, float width, float height)
    {
        for (var y = 0.14f; y < height; y += 0.28f) B(slab, new Vector3(0, y, 0), new Vector3(width, 0.25f, 0.09f), iron, null, 0.025f);
        foreach (var s in new[] { -1, 1 }) B(slab, new Vector3(s * (width / 2 - 0.12f), height / 2, -0.06f), new Vector3(0.08f, height, 0.03f), brass, null, 0.008f);
    }

    static void Posts(Transform root, float half, float height)
    {
        foreach (var s in new[] { -1, 1 }) B(root, new Vector3(s * half, height / 2, 0), new Vector3(0.14f, height, 0.18f), darkwood, null, 0.03f);
    }

    // Левая заслонка пробного запуска: поднимается, когда метки шестерни сошлись.
    static void TrialShutter(Vector3 floor)
    {
        var frame = Group("Рама левой заслонки", floor).transform;
        Posts(frame, 0.86f, 3.6f);
        var slab = Group("Левая заслонка", floor);
        Slats(slab.transform, 1.55f, 1.7f);
        var raise = slab.AddComponent<FlagRaise>();
        raise.flag = "trial_gear_stopped";
        raise.height = 1.75f;
    }

    // Заслонка третьего якоря с рычагом: у рычага встаёт Элеонора.
    static void ThirdShutter(Vector3 floor, GameObject eleanor)
    {
        var root = Group("Заслонка", floor);
        Posts(root.transform, 1.18f, 5.9f);
        var slab = Node("Slab", floor, 0, root.transform);
        Slats(slab, 2.2f, 3.1f);
        var stand = floor + new Vector3(1.55f, 0, -0.1f);
        Decor("Lever post", stand + Vector3.up * 0.55f, new Vector3(0.2f, 1.1f, 0.2f), iron, root.transform);
        var lever = Node("Lever", stand + new Vector3(0.14f, 1.05f, 0), 0, root.transform);
        Rod(lever, new Vector3(0, 0.22f, 0), 0.025f, 0.46f, brass);
        L(lever, new Vector3(0, 0.47f, 0), darkwood, 10, P(0, -0.05f), P(0.05f, -0.02f), P(0.045f, 0.03f), P(0, 0.05f));
        var works = root.AddComponent<AnchorShutter>();
        works.slab = slab;
        works.lever = lever;
        works.holder = eleanor.transform;
        works.post = new Vector3(stand.x + 0.65f, eleanor.transform.position.y, stand.z - 0.3f);
    }

    // Невысокий каменный блок: за ним можно переждать выстрел.
    static void Cover(Vector3 floor, float yaw)
    {
        var block = Box("Укрытие", floor + Vector3.up * 0.55f, new Vector3(1.25f, 1.1f, 0.65f), stone);
        block.transform.rotation = Rot(0, yaw, 0);
        Decor("Cap", floor + Vector3.up * 1.14f, new Vector3(1.38f, 0.1f, 0.76f), stone, block.transform).transform.rotation = Rot(0, yaw, 0);
        foreach (var s in new[] { -1, 1 })
            Decor("Chip", floor + Rot(0, yaw, 0) * new Vector3(s * 0.86f, 0.13f, -0.12f), new Vector3(0.34f, 0.26f, 0.3f), stone, block.transform).transform.rotation = Rot(s * 8, yaw + s * 23, 6);
    }
}

using UnityEngine;

// Временная викторианская фигура: пальто, ремень, перчатки, ботинки, цилиндр. Заменяется моделью целиком.
public static class Figure
{
    public struct Look
    {
        public Material coat, trousers, leather, skin, hair, metal;
        public bool hat;
    }

    static Vector2 P(float radius, float y) => new Vector2(radius, y);

    // Полы, торс, воротник, пуговицы и пояс. Основание фигуры в начале координат parent.
    public static void Torso(Transform parent, Look look)
    {
        var coat = Shapes.Make(parent, "Coat", Shapes.Lathe(20,
            P(0, 0.5f), P(0.35f, 0.5f), P(0.355f, 0.53f), P(0.29f, 0.8f), P(0.245f, 1.0f), P(0.255f, 1.08f),
            P(0.315f, 1.32f), P(0.305f, 1.42f), P(0.2f, 1.5f), P(0.1f, 1.53f), P(0, 1.53f)), look.coat, Vector3.zero);
        coat.transform.localScale = new Vector3(1f, 1f, 0.7f);
        var belt = Shapes.Make(parent, "Belt", Shapes.Lathe(20, P(0.258f, 0.98f), P(0.262f, 1.0f), P(0.262f, 1.045f), P(0.258f, 1.065f)), look.leather, Vector3.zero);
        belt.transform.localScale = new Vector3(1.03f, 1f, 0.74f);
        Shapes.Make(parent, "Buckle", Shapes.Box(new Vector3(0.085f, 0.07f, 0.025f)), look.metal, new Vector3(0, 1.022f, 0.195f));
        for (var i = 0; i < 3; i++)
            Shapes.Make(parent, "Button", Shapes.Box(new Vector3(0.028f, 0.028f, 0.018f)), look.metal, new Vector3(0.05f, 1.13f + i * 0.1f, 0.19f + i * 0.012f));
        foreach (var side in new[] { -1, 1 })
        {
            Shapes.Make(parent, "Lapel", Shapes.Box(new Vector3(0.075f, 0.3f, 0.02f)), look.leather, new Vector3(side * 0.08f, 1.31f, 0.212f), Quaternion.Euler(-5, 0, side * -17));
            Shapes.Make(parent, "Pocket", Shapes.Box(new Vector3(0.15f, 0.035f, 0.03f)), look.leather, new Vector3(side * 0.17f, 0.83f, 0.175f), Quaternion.Euler(0, side * 32, 0));
            Shapes.Make(parent, "Collar", Shapes.Box(new Vector3(0.14f, 0.11f, 0.05f)), look.coat, new Vector3(side * 0.1f, 1.53f, 0.04f), Quaternion.Euler(12, side * 35, side * -14));
        }
        Shapes.Make(parent, "Back seam", Shapes.Box(new Vector3(0.02f, 0.46f, 0.02f)), look.leather, new Vector3(0, 0.73f, -0.222f), Quaternion.Euler(11, 0, 0));
    }

    public static void Head(Transform parent, Look look)
    {
        Shapes.Make(parent, "Neck", Shapes.Lathe(12, P(0.07f, 1.5f), P(0.065f, 1.6f)), look.skin, Vector3.zero);
        Fx.Part(parent, PrimitiveType.Sphere, new Vector3(0, 1.69f, 0), new Vector3(0.235f, 0.27f, 0.245f), look.skin, "Head");
        Fx.Part(parent, PrimitiveType.Sphere, new Vector3(0, 1.715f, -0.025f), new Vector3(0.255f, 0.245f, 0.245f), look.hair, "Hair");
        Fx.Part(parent, PrimitiveType.Sphere, new Vector3(0, 1.675f, 0.122f), new Vector3(0.035f, 0.055f, 0.04f), look.skin, "Nose");
        foreach (var side in new[] { -1, 1 })
            Fx.Part(parent, PrimitiveType.Sphere, new Vector3(side * 0.045f, 1.71f, 0.108f), new Vector3(0.028f, 0.016f, 0.014f), look.hair, "Eye");
        if (!look.hat) return;
        Shapes.Make(parent, "Brim", Shapes.Lathe(24, P(0, 1.79f), P(0.235f, 1.79f), P(0.245f, 1.806f), P(0.225f, 1.81f), P(0.135f, 1.806f)), look.hair, Vector3.zero);
        Shapes.Make(parent, "Crown", Shapes.Lathe(24, P(0.138f, 1.805f), P(0.128f, 1.9f), P(0.146f, 2.03f), P(0.135f, 2.045f), P(0, 2.045f)), look.hair, Vector3.zero);
        Shapes.Make(parent, "Band", Shapes.Lathe(24, P(0.141f, 1.822f), P(0.137f, 1.865f)), look.leather, Vector3.zero);
    }

    // Нога от бедра: pivot стоит на высоте 0.8.
    public static void Leg(Transform hip, Look look)
    {
        Shapes.Make(hip, "Leg", Shapes.Lathe(12, P(0.062f, -0.72f), P(0.074f, -0.45f), P(0.095f, -0.05f), P(0, 0.02f)), look.trousers, Vector3.zero);
        Shapes.Make(hip, "Boot shaft", Shapes.Lathe(12, P(0.076f, -0.76f), P(0.073f, -0.58f), P(0.082f, -0.56f)), look.leather, Vector3.zero);
        Shapes.Make(hip, "Boot", Shapes.Box(new Vector3(0.15f, 0.085f, 0.27f), 0.035f), look.leather, new Vector3(0, -0.755f, 0.055f));
    }

    // Рука от плеча: кисть примерно на -0.58.
    public static void Arm(Transform shoulder, Look look)
    {
        Shapes.Make(shoulder, "Sleeve", Shapes.Lathe(12, P(0.05f, -0.5f), P(0.058f, -0.28f), P(0.078f, -0.04f), P(0.06f, 0.04f), P(0, 0.055f)), look.coat, Vector3.zero);
        Shapes.Make(shoulder, "Cuff", Shapes.Lathe(12, P(0.062f, -0.52f), P(0.062f, -0.465f)), look.leather, Vector3.zero);
        Shapes.Make(shoulder, "Glove", Shapes.Box(new Vector3(0.075f, 0.11f, 0.09f), 0.032f), look.leather, new Vector3(0, -0.57f, 0.008f));
    }
}

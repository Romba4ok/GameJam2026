using UnityEngine;

// Безликий: высокий, потерявший прошлое. Преследует и бьёт вблизи.
public class Faceless : Enemy
{
    protected override void Configure()
    {
        Title = "Безликий";
        MaxHealth = 75f;
        height = 2.2f;
        color = Fx.Hex("8C9199");
    }

    protected override void Build()
    {
        var skin = Fx.Mat(color);
        var rag = Fx.Look("Cloth", Fx.Hex("34383F"));
        var look = new Figure.Look { coat = rag, trousers = rag, leather = Fx.Look("Leather", Fx.Hex("3A3030")), metal = Fx.Look("Iron", Fx.Hex("707478")), skin = skin, hair = rag };
        var body = Fx.Pivot(visual, "Body", Vector3.zero);
        body.localScale = new Vector3(0.95f, 1.22f, 0.95f);
        Figure.Torso(body, look);
        // Лица нет: гладкий вытянутый овал.
        Part(PrimitiveType.Sphere, new Vector3(0, 2.08f, 0.02f), new Vector3(0.27f, 0.4f, 0.29f), skin);
        foreach (var side in new[] { -1, 1 })
        {
            var hip = Fx.Pivot(visual, "Leg", new Vector3(side * 0.13f, 0.82f, 0));
            Figure.Leg(hip, look);
            var arm = Fx.Pivot(visual, "Arm", new Vector3(side * 0.36f, 1.66f, 0.02f));
            arm.localRotation = Quaternion.Euler(-9, 0, side * 7);
            arm.localScale = new Vector3(0.9f, 1.55f, 0.9f);
            Figure.Arm(arm, look);
            for (var i = -1; i <= 1; i++)
                Shapes.Make(arm, "Claw", Shapes.Box(new Vector3(0.016f, 0.17f, 0.016f), 0.006f), skin, new Vector3(i * 0.03f, -0.69f, 0.02f), Quaternion.Euler(0, 0, i * 9));
        }
        for (var i = 0; i < 5; i++)
            Shapes.Make(body, "Tatter", Shapes.Box(new Vector3(0.1f, 0.2f + i % 2 * 0.1f, 0.02f)), rag, new Vector3(-0.24f + i * 0.12f, 0.43f, -0.2f), Quaternion.Euler(8, 0, (i - 2) * 6));
    }
}

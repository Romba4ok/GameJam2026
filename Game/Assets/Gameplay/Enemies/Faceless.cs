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
        var rag = Fx.Mat(Fx.Hex("2A2D33"));
        Part(PrimitiveType.Capsule, new Vector3(0, 1.1f, 0), new Vector3(0.5f, 0.75f, 0.36f), rag);
        Part(PrimitiveType.Sphere, new Vector3(0, 2.05f, 0), new Vector3(0.34f, 0.42f, 0.34f), skin);
        foreach (var side in new[] { -1, 1 })
        {
            Part(PrimitiveType.Capsule, new Vector3(side * 0.38f, 0.98f, 0.06f), new Vector3(0.11f, 0.62f, 0.11f), skin);
            Part(PrimitiveType.Capsule, new Vector3(side * 0.14f, 0.35f, 0), new Vector3(0.14f, 0.38f, 0.14f), rag);
        }
    }
}

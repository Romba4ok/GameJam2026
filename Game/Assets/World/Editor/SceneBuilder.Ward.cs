using System.Linq;
using UnityEngine;

// Лечебница: свидетель на койке в камере 13 и обжитые следы в палате.
public static partial class SceneBuilder
{
    // Ученик лежит на койке: головой к высокой спинке, ноги под одеялом, руки не находят покоя.
    static GameObject BedWitness(string name, Vector3 floor, float yaw)
    {
        var bed = Node("Bed", floor, yaw);
        var frame = Furniture(bed, "Bed");
        // Изголовье — там, где модель кровати выше всего.
        var mesh = frame.GetComponentInChildren<MeshFilter>();
        var highest = mesh.sharedMesh.vertices.Select(v => mesh.transform.TransformPoint(v)).OrderByDescending(v => v.y).First();
        var head = Mathf.Sign(Vector3.Dot(highest - bed.position, bed.right));
        var along = bed.right * head;
        Solid(bed, new Vector3(0, 0.35f, 0), new Vector3(1.8f, 0.5f, 0.9f));

        var root = Witness(name, floor, yaw, false);
        Object.DestroyImmediate(root.transform.Find("Coat").gameObject);
        var touch = root.AddComponent<BoxCollider>();
        touch.center = Vector3.up * 0.75f;
        touch.size = yaw % 180 == 0 ? new Vector3(1.9f, 0.5f, 0.9f) : new Vector3(0.9f, 0.5f, 1.9f);
        var body = root.transform.Find("Body");
        body.position = floor - along * 0.86f + Vector3.up * 0.74f;
        body.rotation = Quaternion.LookRotation(Vector3.up, along);
        var breath = body.GetComponent<Sway>();
        breath.axis = Vector3.right;
        breath.angle = 0.6f;
        breath.speed = 1.7f;
        foreach (var arm in body.GetComponentsInChildren<Sway>().Where(s => s.name.StartsWith("Arm_")))
        {
            arm.angle = 6f;
            arm.speed = 2.6f;
        }

        var wool = Mat("Blanket", "5C6A62", 0.05f);
        B(bed, new Vector3(-head * 0.36f, 0.86f, 0), new Vector3(1.08f, 0.1f, 0.9f), wool, null, 0.04f);
        foreach (var side in new[] { -1, 1 }) B(bed, new Vector3(-head * 0.36f, 0.68f, side * 0.45f), new Vector3(1.08f, 0.34f, 0.05f), wool, null, 0.02f);
        B(bed, new Vector3(head * 0.16f, 0.9f, 0), new Vector3(0.1f, 0.06f, 0.92f), linen, null, 0.02f); // отворот
        B(bed, new Vector3(head * 0.7f, 0.64f, 0), new Vector3(0.34f, 0.12f, 0.66f), linen, null, 0.05f); // подушка
        // Дощечка с записями в ногах.
        B(bed, new Vector3(-head * 0.955f, 0.74f, 0.1f), new Vector3(0.025f, 0.34f, 0.26f), darkwood);
        Quad(bed, new Vector3(-head * 0.972f, 0.73f, 0.1f), 0.22f, 0.28f, paper, Rot(0, head * 90, 0));
        return root;
    }

    // Столик у изголовья, капельница, рисунки на стене.
    static void CellDetails()
    {
        Crate(new Vector3(-6.2f, 0, 38.9f), 0.55f, 8, false);
        Candle(new Vector3(-6.3f, 0.56f, 38.85f), 0.2f, true);
        Cup(new Vector3(-6.05f, 0.56f, 39.05f));
        Bottle(new Vector3(-6.1f, 0.56f, 38.75f));
        Bottle(new Vector3(-5.98f, 0.56f, 38.92f));
        DripStand(new Vector3(-4.25f, 0, 39.1f));
        foreach (var (y, z, w, h) in new[] { (1.5f, 36.9f, 0.42f, 0.56f), (2.1f, 37.5f, 0.3f, 0.4f), (1.35f, 38.1f, 0.36f, 0.46f), (1.95f, 38.8f, 0.4f, 0.5f) })
            Decal(new Vector3(-7f, y, z), Vector3.right, w, h, "letter");
        Decal(new Vector3(-7f, 2.6f, 35.8f), Vector3.right, 1.4f, 1.4f, "damp");
        WallClock(new Vector3(-7f, 2.75f, 38f), Vector3.right, 0.22f, true);
        Loose(new Vector3(-3.6f, 0, 36.6f), 0.9f, 9);
        Chair(new Vector3(-3.2f, 0, 39f), 150);
    }

    static void DripStand(Vector3 floor)
    {
        var n = Node("Drip stand", floor);
        Rod(n, new Vector3(0, 0.95f, 0), 0.016f, 1.9f, iron);
        foreach (var turn in new[] { 0, 90 }) B(n, new Vector3(0, 0.03f, 0), new Vector3(0.5f, 0.04f, 0.05f), iron, Rot(0, turn + 45, 0));
        B(n, new Vector3(0, 1.88f, 0), new Vector3(0.28f, 0.025f, 0.025f), iron);
        var bag = Node("Bag", n.position + new Vector3(0.12f, 1.86f, 0), 0, n);
        L(bag, new Vector3(0, -0.3f, 0), Mat("Saline", "9FB8A8", 0.85f), 10, P(0, 0), P(0.06f, 0.02f), P(0.065f, 0.2f), P(0.012f, 0.28f), P(0, 0.28f));
        Rod(bag, new Vector3(-0.06f, -0.62f, 0), 0.004f, 0.66f, soot, Rot(0, 0, -11));
        Swing(bag, Vector3.forward, 4f, 1.4f);
    }

    static void Wheelchair(Vector3 floor, float yaw)
    {
        var n = Node("Wheelchair", floor, yaw);
        B(n, new Vector3(0, 0.52f, 0), new Vector3(0.54f, 0.06f, 0.5f), leather, null, 0.02f);
        B(n, new Vector3(0, 0.9f, -0.26f), new Vector3(0.54f, 0.66f, 0.05f), leather, Rot(-8, 0, 0), 0.02f);
        B(n, new Vector3(0, 0.16f, 0.42f), new Vector3(0.36f, 0.04f, 0.18f), darkwood);
        foreach (var s in new[] { -1, 1 })
        {
            B(n, new Vector3(s * 0.3f, 0.74f, -0.02f), new Vector3(0.06f, 0.05f, 0.46f), darkwood);
            Rod(n, new Vector3(s * 0.29f, 0.62f, 0.18f), 0.018f, 0.24f, iron);
            Rod(n, new Vector3(s * 0.16f, 0.34f, 0.32f), 0.016f, 0.42f, iron, Rot(-30, 0, 0));
            var wheel = Node("Wheel", n.TransformPoint(new Vector3(s * 0.36f, 0.34f, -0.08f)), yaw, n);
            L(wheel, Vector3.zero, iron, 20, P(0.3f, -0.02f), P(0.34f, -0.02f), P(0.34f, 0.02f), P(0.3f, 0.02f), P(0.3f, -0.02f)).transform.localRotation = Rot(0, 0, 90);
            for (var a = 0; a < 180; a += 45) Rod(wheel, Vector3.zero, 0.007f, 0.62f, brass, Rot(a, 0, 0));
            // Одно колесо тихо проворачивается само.
            if (s > 0) wheel.gameObject.AddComponent<Spinner>().speed = new Vector3(14, 0, 0);
            L(n, new Vector3(s * 0.2f, 0.09f, 0.32f), iron, 12, P(0, -0.02f), P(0.09f, -0.02f), P(0.09f, 0.02f), P(0, 0.02f)).transform.localRotation = Rot(0, 0, 90);
        }
    }

    static void Trolley(Vector3 floor, float yaw)
    {
        var n = Node("Trolley", floor, yaw);
        foreach (var y in new[] { 0.35f, 0.82f }) B(n, new Vector3(0, y, 0), new Vector3(0.9f, 0.035f, 0.46f), iron);
        foreach (var x in new[] { -0.42f, 0.42f })
            foreach (var z in new[] { -0.2f, 0.2f }) Rod(n, new Vector3(x, 0.47f, z), 0.014f, 0.86f, iron);
        for (var i = 0; i < 6; i++) Bottle(n.TransformPoint(new Vector3(-0.32f + i * 0.12f, 0.84f, i % 2 * 0.12f - 0.08f)), n);
        B(n, new Vector3(0.25f, 0.38f, 0), new Vector3(0.28f, 0.03f, 0.2f), brass);
        Quad(n, new Vector3(-0.2f, 0.37f, 0), 0.24f, 0.3f, paper, Rot(-90, 20, 0));
    }

    static void WardDetails()
    {
        Screen(new Vector3(5.9f, 0, 5.4f), -70);
        Wheelchair(new Vector3(4.7f, 0, 9.6f), -52);
        Trolley(new Vector3(6.1f, 0, 20f), -90);
        Trolley(new Vector3(-3.9f, 0, 24.9f), 70);
        Cabinet(new Vector3(6.5f, 0, 27.8f), -90);
        Chair(new Vector3(4.6f, 0, 23.2f), 35, true);
        Chair(new Vector3(5.9f, 0, 12.2f), -100);
        Crate(new Vector3(6.35f, 0, 1.4f), 0.7f, 12, false);
        Crate(new Vector3(6.4f, 0, 18.9f), 0.5f, -20, false);
        Candle(new Vector3(6.35f, 0.71f, 1.4f), 0.22f, true);
        Furniture(Node("Suitcase", new Vector3(-4.3f, 0, 21.3f), 24), "Suitcase");
        Furniture(Node("Coat stand", new Vector3(6.4f, 0, 14.2f), -90), "CoatStand");
        DripStand(new Vector3(5.7f, 0, 22.4f));
        foreach (var (x, z) in new[] { (4.8f, 6.8f), (-3.4f, 9.8f), (3.9f, 21.5f), (-3.6f, 26.2f), (5.2f, 29.4f) }) Loose(new Vector3(x, 0, z), 1f, 8);
        foreach (var (z, y, texture, size) in new[] { (4f, 2.1f, "letter", 0.5f), (12f, 1.8f, "letter", 0.6f), (12.8f, 2.3f, "damp", 1.3f), (20f, 2f, "letter", 0.55f), (28f, 2.4f, "crack", 1.1f) })
            Decal(new Vector3(7f, y, z), Vector3.left, size, size * 1.3f, texture);
    }
}

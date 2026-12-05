using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

// Сцены, которые объясняют, что и где происходит: письмо из рук в руки, газета, отпечаток, приходы Элеоноры,
// порядок эхо у камеры и три концовки. Движок сцен — в GameUI.Cutscene.cs.
public partial class GameUI
{
    // Настоящая фигура из локации на время сцены: ходит и жестикулирует, потом возвращается на место.
    class Actor
    {
        public Transform root, body, left, right, umbrella;
        public Quaternion restLeft, restRight;
        public Lively life; // шаг, дыхание и руки: сцена только ведёт фигуру и просит протянуть руку

        public void Walk(float share, float time, params Vector3[] path)
        {
            if (Walls.Watching) Walls.Check(root, path);
            var total = 0f;
            for (var n = 1; n < path.Length; n++) total += Vector3.Distance(path[n - 1], path[n]);
            var passed = Mathf.Clamp01(share) * total;
            var i = 1;
            while (i < path.Length - 1 && passed > Vector3.Distance(path[i - 1], path[i]))
            {
                passed -= Vector3.Distance(path[i - 1], path[i]);
                i++;
            }
            var moving = share > 0 && share < 1;
            root.position = Vector3.MoveTowards(path[i - 1], path[i], passed);
            if (moving) Turn(path[i] - path[i - 1]);
        }

        void Turn(Vector3 way)
        {
            way.y = 0;
            if (way.sqrMagnitude > 0.001f) body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(way), 360f * Time.deltaTime);
        }

        public void Face(Vector3 target) => Turn(target - root.position);

        // Правая рука вперёд на pitch градусов.
        public void Offer(float pitch)
        {
            if (life) life.Offer = pitch;
            else if (right) right.localRotation = restRight * Quaternion.Euler(-pitch, 0, 0);
        }

        // Кисть: своей кости у модели нет, поэтому берём дальний конец руки.
        public Vector3 Hand()
        {
            var palm = Fx.Find(root, "RightHand");
            if (palm) return palm.position;
            var shape = right ? right.GetComponentsInChildren<Renderer>().FirstOrDefault(r => !r.name.Contains("Umbrella")) : null;
            return shape ? right.position + (shape.bounds.center - right.position) * 1.8f : root.position + Vector3.up * 1.1f + body.forward * 0.4f;
        }
    }

    Actor Cast(Transform figure)
    {
        if (!figure) return null;
        // Покачивание перебивало бы позы сцены. Включается обратно последним, когда позы уже возвращены.
        foreach (var sway in figure.GetComponentsInChildren<Sway>(true))
        {
            if (!sway.enabled) continue;
            sway.enabled = false;
            undo.Add(() => { if (sway) sway.enabled = true; });
        }
        var body = figure.Find("Body");
        var actor = new Actor { root = figure, life = figure.GetComponentInChildren<Lively>(true), body = body ? body : figure, left = Fx.Find(figure, "Arm_L"), right = Fx.Find(figure, "Arm_R"), umbrella = Fx.Find(figure, "Eleanor_Umbrella") };
        if (actor.left) actor.restLeft = actor.left.localRotation;
        if (actor.right) actor.restRight = actor.right.localRotation;
        var at = figure.position;
        var turned = actor.body.localRotation;
        var shown = figure.gameObject.activeSelf;
        var held = actor.umbrella && actor.umbrella.gameObject.activeSelf;
        undo.Add(() =>
        {
            if (!figure) return;
            figure.position = at;
            actor.body.localRotation = turned;
            if (actor.left) actor.left.localRotation = actor.restLeft;
            if (actor.right) actor.right.localRotation = actor.restRight;
            if (actor.umbrella) actor.umbrella.gameObject.SetActive(held);
            figure.gameObject.SetActive(shown);
            if (actor.life) actor.life.Settle();
        });
        return actor;
    }

    GameObject Root(string name) => SceneManager.GetSceneByName(M.LoadedLocation).GetRootGameObjects().FirstOrDefault(r => r.name == name);

    Actor Eleanor()
    {
        var found = Root("Элеонора");
        return found ? Cast(found.transform) : null;
    }

    // Спрятать фигуру или вещь до конца сцены.
    Renderer[] Hide(Transform what)
    {
        var shown = what ? what.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray() : new Renderer[0];
        foreach (var r in shown) r.enabled = false;
        undo.Add(() => { foreach (var r in shown) if (r) r.enabled = true; });
        return shown;
    }

    // Створки двери по имени: открываются в сцене и закрываются после неё.
    Action<float> DoorLeaves(string name)
    {
        var found = Root(name);
        var swing = found ? found.GetComponent<DoorSwing>() : null;
        if (!swing) return share => { };
        undo.Add(() => { if (swing) swing.Pose(0); });
        return share => { if (swing) swing.Pose(Mathf.Clamp01(share)); };
    }

    // За этой дверью на время сцены нет комнаты: только чернота.
    void Blackness(string name)
    {
        var found = Root(name);
        var dark = found ? found.transform.Find("Frame/Doorway") : null;
        if (!dark) return;
        dark.gameObject.SetActive(true);
        undo.Add(() => { if (dark) dark.gameObject.SetActive(false); });
    }

    // Все шестерни локации: power 1 — как обычно, 0 — стоят, меньше нуля — назад.
    Action<float> Wheels()
    {
        var wheels = SceneManager.GetSceneByName(M.LoadedLocation).GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Spinner>()).ToList();
        var rest = wheels.Select(w => w.speed).ToList();
        undo.Add(() => { for (var i = 0; i < wheels.Count; i++) if (wheels[i]) wheels[i].speed = rest[i]; });
        return power => { for (var i = 0; i < wheels.Count; i++) if (wheels[i]) wheels[i].speed = rest[i] * power; };
    }

    void Watching(Vector3 target)
    {
        var cam = Hero.View.transform;
        cam.rotation = Quaternion.LookRotation(target - cam.position);
    }

    void Reaching(float share) => Hero.Model.Reach = Mathf.Clamp01(share);

    static float Span(float t, float from, float length) => Mathf.SmoothStep(0, 1, (t - from) / length);

    // ---------- пролог ----------

    // Места пролога. Передача идёт сбоку: правая рука Элеоноры и левая Артура обе на ближней к камере стороне.
    static readonly Vector3 Porch = V(6.9f, 0, 4f), HerMark = V(3.62f, 0, 3.93f), HisMark = V(2.68f, 0.05f, 3.93f);
    static readonly Vector3 Between = V(3.145f, 1.17f, 4.08f); // середина конверта в момент передачи
    public static readonly Vector3 DeskStand = V(-0.45f, 0.05f, 4.3f); // где Артур остаётся после письма

    public Transform CutEnvelope { get; private set; } // конверт сцены: за кистями следит автопроверка
    public HandReach GiverHand { get; private set; }
    public HandReach TakerHand { get; private set; }

    HandReach Reach(Transform figure, string side)
    {
        var reach = HandReach.On(figure, side);
        undo.Add(() => { if (reach) Destroy(reach); });
        return reach;
    }

    // Элеонора стучит, входит с конвертом в руке, отдаёт его из рук в руки и уходит; Артур кладёт письмо на стол.
    IEnumerator Visit()
    {
        var stage = Stage("visit");
        var guest = Cast(stage ? stage.transform.Find("Guest") : null);
        var desk = Root("Стол");
        var real = desk ? desk.transform.Find("Письмо/Object") : null;
        if (guest == null || !real) yield break;
        if (guest.umbrella) guest.umbrella.gameObject.SetActive(false);
        Place(HisMark, HerMark);
        var hero = Hero.transform;
        var capsule = Hero.GetComponent<CharacterController>();
        capsule.enabled = false; // в сцене героя ведём по отметкам
        undo.Add(() => { if (capsule) capsule.enabled = true; });
        var door = DoorLeaves("Дверь на улицу");

        // Тот самый конверт, что потом лежит на столе: на время сцены настоящий спрятан.
        var envelope = Instantiate(real.gameObject).transform;
        envelope.name = "Envelope";
        foreach (var box in envelope.GetComponentsInChildren<Collider>()) DestroyImmediate(box);
        undo.Add(() => { if (envelope) Destroy(envelope.gameObject); });
        Hide(real);
        CutEnvelope = envelope;

        var give = GiverHand = Reach(guest.root, "Right");
        var take = TakerHand = Reach(hero, "Left");
        Vector3 Carry() => guest.root.position + guest.body.forward * 0.3f + guest.body.right * 0.2f + Vector3.up * 1.12f;
        Vector3 Chest() => hero.position + hero.forward * 0.3f - hero.right * 0.2f + Vector3.up * 1.12f;
        void Hers(Vector3 at, float share) { give.target = at; give.elbow = guest.body.right * 0.7f + Vector3.down; give.share = share; }
        void His(Vector3 at, float share) { take.target = at; take.elbow = -hero.right * 0.7f + Vector3.down; take.share = share; }
        var herWrist = Between + Vector3.right * 0.185f;
        var hisWrist = Between - Vector3.right * 0.185f;

        // Положение конверта в её кисти берётся из позы передачи: там он стоит ребром к камере, края — в двух ладонях.
        guest.root.position = HerMark;
        guest.body.rotation = Quaternion.LookRotation(Vector3.left);
        Hers(herWrist, 1);
        give.Apply();
        envelope.SetPositionAndRotation(Between, Quaternion.LookRotation(Vector3.up, Vector3.forward));
        if (give.Ready) envelope.SetParent(give.hand, true);
        Hers(Carry(), 0);
        guest.root.position = Porch;
        guest.root.gameObject.SetActive(false);

        var knocked = 0;
        yield return CutShot(V(0.9f, 1.8f, 5.9f), V(1.5f, 1.72f, 5.7f), V(5f, 1.5f, 4f), V(5f, 1.45f, 4f), "",
            "Стук в дверь.", 3.5f,
            (k, t) =>
            {
                envelope.gameObject.SetActive(false);
                if (knocked > 1 || t < 0.3f + knocked * 1.4f) return;
                knocked++;
                global::Sounds.Knock();
            });
        Sounds.Play(Sfx.Door);
        guest.root.gameObject.SetActive(true);
        envelope.gameObject.SetActive(true);
        yield return CutShot(V(2.2f, 1.7f, 5.95f), V(2.45f, 1.62f, 5.75f), V(5.1f, 1.15f, 4f), V(4.2f, 1.15f, 4f), "Элеонора",
            "«Артур, меня просили отдать это ровно в полночь».", 5f,
            (k, t) =>
            {
                door(t / 0.8f);
                guest.Walk((t - 0.7f) / 3.4f, t, Porch, HerMark);
                if (t > 4.1f) guest.Face(HisMark);
                Hers(Carry(), 1);
            });
        // Обе кисти держат разные края; конверт переходит в кисть Артура, не меняя положения в кадре.
        var passed = false;
        yield return CutShot(V(3.1f, 1.42f, 5.3f), V(3.15f, 1.36f, 5.12f), V(3.15f, 1.17f, 4.05f), V(3.14f, 1.16f, 4.05f), "",
            "", 6.5f,
            (k, t) =>
            {
                guest.Face(HisMark);
                var back = Span(t, 4.2f, 1.2f);
                Hers(Vector3.Lerp(Vector3.Lerp(Carry(), herWrist, Span(t, 0.2f, 1.2f)), Carry() + Vector3.down * 0.35f, back), 1f - Span(t, 5.4f, 0.8f));
                His(hisWrist, Span(t, 0.9f, 1.4f));
                if (passed || t < 3.4f) return;
                passed = true;
                // Кисти ставим на место до смены крепления: аниматор уже вернул их в обычную позу.
                give.Apply();
                take.Apply();
                if (take.Ready) envelope.SetParent(take.hand, true);
                Sounds.Play(Sfx.Paper);
            }, 38f);
        yield return CutShot(V(3.75f, 1.72f, 5.2f), V(3.6f, 1.68f, 5f), V(2.75f, 1.35f, 4f), V(2.75f, 1.32f, 4.02f), "Артур",
            "«Мой почерк».", 3.5f, (k, t) => His(Vector3.Lerp(hisWrist, Chest(), Span(t, 0.2f, 1.2f)), 1), 42f);
        yield return CutShot(V(1.4f, 1.8f, 6.2f), V(1.5f, 1.75f, 6.1f), V(3.8f, 1.2f, 4f), V(4.4f, 1.2f, 4f), "Элеонора",
            "«Прочти. Услышишь стук — впусти меня».", 5f,
            (k, t) =>
            {
                guest.Walk((t - 0.8f) / 2.8f, t, HerMark, Porch);
                His(Chest(), 1);
                door(1f - (t - 3.8f) / 0.9f); // створки сходятся уже за её спиной
            });
        guest.root.gameObject.SetActive(false);
        door(0);
        Sounds.Play(Sfx.Door);

        var path = new[] { HisMark, V(2.0f, 0.05f, 4.4f), V(0.6f, 0.05f, 4.45f), V(-0.45f, 0.05f, 4.3f) };
        if (Walls.Watching) Walls.Check(hero, path);
        yield return CutShot(V(2.5f, 2.05f, 6.1f), V(0.7f, 1.95f, 5.9f), V(1.8f, 1f, 4f), V(-0.3f, 1f, 3.9f), "", "", 3.6f,
            (k, t) =>
            {
                Along(hero, path, t / 3.2f, t > 3.2f ? Vector3.back : (Vector3?)null);
                His(Chest(), 1);
            });
        var rest = (real.position, real.rotation);
        var held = (Vector3.zero, Quaternion.identity);
        var laid = false;
        var near = V(-0.45f, 0.05f, 4.12f);
        // Камера со стороны левой руки: слева на столе стопка книг и лампа, они заслонили бы конверт.
        yield return CutShot(V(0.8f, 1.8f, 4.3f), V(0.65f, 1.7f, 4.18f), V(-0.45f, 0.95f, 3.72f), V(-0.45f, 0.86f, 3.65f), "", "", 4.4f,
            (k, t) =>
            {
                Along(hero, new[] { V(-0.45f, 0.05f, 4.3f), near }, t / 0.6f, Vector3.back);
                take.axis = hero.right;
                take.lean = 28f * Span(t, 0.4f, 1.1f) * (1f - Span(t, 3.1f, 0.9f));
                His(Vector3.Lerp(Chest(), rest.position + new Vector3(0, 0.07f, 0.17f), Span(t, 0.5f, 1.3f)), 1f - Span(t, 3.1f, 0.9f));
                if (t < 1.9f) return;
                if (!laid)
                {
                    laid = true;
                    take.Apply();
                    envelope.SetParent(null, true);
                    held = (envelope.position, envelope.rotation);
                    Sounds.Play(Sfx.Paper);
                }
                var down = Span(t, 1.9f, 0.7f);
                envelope.SetPositionAndRotation(Vector3.Lerp(held.Item1, rest.position, down), Quaternion.Slerp(held.Item2, rest.rotation, down));
            }, 45f);
    }

    // Артур идёт по отметкам сцены; face — куда повернуться вместо хода.
    void Along(Transform hero, Vector3[] path, float share, Vector3? face = null)
    {
        var total = 0f;
        for (var n = 1; n < path.Length; n++) total += Vector3.Distance(path[n - 1], path[n]);
        var passed = Mathf.Clamp01(share) * total;
        var i = 1;
        while (i < path.Length - 1 && passed > Vector3.Distance(path[i - 1], path[i]))
        {
            passed -= Vector3.Distance(path[i - 1], path[i]);
            i++;
        }
        hero.position = Vector3.MoveTowards(path[i - 1], path[i], passed);
        var way = face ?? path[i] - path[i - 1];
        way.y = 0;
        hero.rotation = Quaternion.RotateTowards(hero.rotation, Quaternion.LookRotation(way), 300f * Time.deltaTime);
    }

    // Элеонора входит с завтрашней газетой, кладёт её на столик у двери и проходит в кабинет.
    IEnumerator News()
    {
        var her = Eleanor();
        var news = Root("Газета");
        if (her == null || !news) yield break;
        var item = news.transform.Find("Object");
        var real = Hide(item);
        var spot = item ? item.position : V(2.9f, 0.94f, 1.2f);
        var seat = her.root.position;
        if (her.umbrella) her.umbrella.gameObject.SetActive(false);
        Place(V(2.2f, 0.05f, 3.9f), V(4.6f, 0, 3.4f));
        var door = DoorLeaves("Дверь на улицу");
        // В руке газета свёрнута трубкой и лежит поперёк ладони, на столике она развёрнута.
        var paper = Temporary("Paper", spot).transform;
        var sheet = new GameObject("Sheet").transform;
        var roll = new GameObject("Roll").transform;
        sheet.SetParent(paper, false);
        roll.SetParent(paper, false);
        Material white = Fx.Mat(Hex("D8D0BC"), false), ink = Fx.Mat(Hex("3A342C"), false);
        Fx.Part(sheet, PrimitiveType.Cube, Vector3.zero, new Vector3(0.3f, 0.012f, 0.4f), white);
        for (var i = 0; i < 4; i++)
            Fx.Part(sheet, PrimitiveType.Cube, new Vector3(0, 0.008f, 0.14f - i * 0.085f), new Vector3(0.25f, 0.004f, i == 0 ? 0.05f : 0.018f), ink);
        Fx.Part(roll, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.05f, 0.16f, 0.05f), white);
        foreach (var y in new[] { -0.09f, 0.07f }) Fx.Part(roll, PrimitiveType.Cylinder, new Vector3(0, y, 0), new Vector3(0.052f, 0.012f, 0.052f), ink);
        var elbow = Fx.Find(her.root, "RightLowerArm");
        Vector3 Along() => elbow ? (her.Hand() - elbow.position).normalized : her.body.forward;
        Vector3 Held() => her.Hand() + Along() * 0.07f;
        void Carry(bool rolled)
        {
            roll.gameObject.SetActive(rolled);
            sheet.gameObject.SetActive(!rolled);
            var across = Vector3.Cross(Vector3.up, Along());
            if (across.sqrMagnitude > 0.01f) roll.rotation = Quaternion.FromToRotation(Vector3.up, across.normalized);
        }
        Carry(true);
        Sounds.Play(Sfx.Door);
        var table = V(3.2f, 0, 1.95f);
        yield return CutShot(V(0.4f, 2.1f, 6.4f), V(0.9f, 2f, 6.1f), V(4.2f, 1.2f, 3.6f), V(4f, 1.2f, 3.4f), "",
            "Элеонора входит. С пальто стекает вода, в руке свёрнутая газета.", 4.5f,
            (k, t) =>
            {
                door(t / 0.8f);
                her.Walk((t - 0.5f) / 3f, t, V(6.9f, 0, 4f), V(4.6f, 0, 4f), V(3.3f, 0, 3.7f));
                her.Offer(40f);
                Carry(true);
                paper.position = Held();
            });
        yield return CutShot(V(0.8f, 2.25f, 0.45f), V(1.3f, 2.05f, 0.35f), V(3.5f, 1.15f, 2.4f), V(3.05f, 1f, 1.6f), "Элеонора",
            "«Артур, посмотри на дату. Она завтрашняя».", 5f,
            (k, t) =>
            {
                door(1f - t / 0.9f); // сначала дверь закрывается за ней, потом она идёт к столику
                her.Walk((t - 0.9f) / 2.4f, t, V(3.3f, 0, 3.7f), V(3.2f, 0, 2.6f), table);
                if (t > 3.3f) her.Face(spot);
                her.Offer(40f);
                Carry(true);
                paper.position = Held();
            });
        var placed = false;
        yield return CutShot(V(2.1f, 1.95f, 0.3f), V(2.35f, 1.7f, 0.45f), V(3f, 1f, 1.5f), V(2.92f, 0.95f, 1.25f), "",
            "Она кладёт газету на столик у двери, под лампу.", 4.5f,
            (k, t) =>
            {
                her.Face(spot);
                her.Offer(40f + 25f * Span(t, 0.3f, 0.8f) - 65f * Span(t, 2.4f, 0.8f));
                if (placed) return;
                Carry(t < 1.5f); // разворачивает над столиком
                paper.position = Vector3.Lerp(Held(), spot, Span(t, 0.8f, 1.4f));
                if (t < 2.2f) return;
                placed = true;
                paper.gameObject.SetActive(false);
                foreach (var r in real) if (r) r.enabled = true;
                Sounds.Play(Sfx.Pickup);
            }, 45f);
        yield return CutShot(V(3.6f, 2.35f, 7.3f), V(1.4f, 2.2f, 7.3f), V(3f, 1.2f, 3f), V(-1f, 1.2f, 5.4f), "",
            "Газета ждёт на столике.", 6f,
            (k, t) =>
            {
                her.Walk(t / 5.2f, t, table, V(3.2f, 0, 4.9f), V(1f, 0, 5.8f), seat);
                if (t > 5.2f) her.Face(Hero.transform.position);
                Watching(her.root.position + V(0, 1.1f, 0));
            });
    }

    // После второго стука: за дверью пустая чернота, а на стекле проступает ладонь.
    IEnumerator Palm()
    {
        var door = DoorLeaves("Дверь на улицу");
        Blackness("Дверь на улицу");
        var mark = Root("Отпечаток ладони");
        HideHero();
        var prints = new List<Material>();
        foreach (var r in mark ? mark.GetComponentsInChildren<MeshRenderer>() : new MeshRenderer[0])
        {
            if (!r.sharedMaterial || !r.sharedMaterial.name.StartsWith("Palm")) continue;
            var shared = r.sharedMaterial;
            var own = r.material;
            prints.Add(own);
            undo.Add(() => { if (r) r.sharedMaterial = shared; Destroy(own); });
        }
        Action<float> show = share => { foreach (var m in prints) { var c = m.color; c.a = 0.9f * share; m.color = c; } };
        show(0);
        Sounds.Play(Sfx.Door);
        yield return CutShot(V(1.6f, 1.75f, 4.9f), V(2.6f, 1.65f, 4.4f), V(5f, 1.5f, 4f), V(5f, 1.45f, 4f), "",
            "Артур распахивает дверь. За ней ни улицы, ни коридора. Только чернота.", 5f, (k, t) => door(t / 1.2f));
        Sounds.Play(Sfx.Mystic);
        // Весь ответ слышит только тот, кто спросил, который час, как велело письмо.
        var asked = S.Has("voice_heard");
        yield return CutShot(V(2.6f, 1.65f, 4.4f), V(3.5f, 1.6f, 4.15f), V(5f, 1.45f, 4f), V(5f, 1.45f, 4f), "Голос Элеоноры",
            asked ? "«Здесь уже тринадцать. Скажи ей: подальше от правого рычага»." : "«Здесь уже тринадцать…»", asked ? 6f : 4f);
        yield return CutShot(V(2.9f, 1.75f, 3.4f), V(3.7f, 1.6f, 2.2f), V(5f, 1.55f, 2.8f), V(4.95f, 1.55f, 1.75f), "",
            S.Has("watch_taken") ? "На стекле проступает узкая ладонь. Коснитесь: часы покажут, чья." : "На стекле проступает узкая ладонь. Часы на столе покажут, чья.", 6.5f,
            (k, t) =>
            {
                show(Span(t, 1.2f, 2.5f));
                door(1f - (t - 4.5f));
            }, 48f);
    }

    // ---------- Элеонора рядом ----------

    IEnumerator Street()
    {
        var her = Eleanor();
        if (her == null) yield break;
        var door = DoorLeaves("Дверь кабинета");
        Place(V(4.2f, 0.2f, -3.1f), V(4.2f, 0, 6f));
        Sounds.Play(Sfx.Door);
        var step = V(4.7f, 0.1f, -1.6f);
        var inside = V(8.3f, 0.15f, -2f); // за дверью кабинета
        yield return CutShot(V(1.1f, 2.1f, -4.4f), V(1.6f, 2f, -4f), V(5.2f, 1.2f, -2f), V(4.6f, 1.2f, -1.8f), "Элеонора",
            "«Не вздумай идти один. Это и моя ночь».", 5f,
            (k, t) =>
            {
                door(t / 0.8f);
                her.Walk((t - 0.5f) / 2.6f, t, inside, V(5.8f, 0.15f, -2f), step);
                if (t > 3.1f) her.Face(Hero.transform.position);
            });
        yield return CutShot(V(0.5f, 2.7f, -3.2f), V(0.2f, 2.7f, 3f), step, step, "Элеонора",
            "«Расспроси констебля. А я буду ждать у соборной арки: там мы с тобой слышали колокол».", 6.5f,
            (k, t) =>
            {
                door(1f - t);
                her.Walk(t / 6f, t, step, V(1.2f, 0.05f, 1.5f), V(0.6f, 0, 9f));
                Watching(her.root.position + V(0, 1.2f, 0));
            });
        yield return CutShot(V(-0.4f, 2.5f, 8.6f), V(0.6f, 2.1f, 11.6f), V(2.8f, 1.3f, 10f), V(3.6f, 1.3f, 15f), "",
            "Она встаёт у арки. Золотая метка на экране всегда показывает, куда идти дальше.", 6f,
            (k, t) =>
            {
                her.Walk(t / 4.2f, t, V(0.6f, 0, 9f), V(0.9f, 0, 13f), V(3.6f, 0, 15f));
                if (t > 4.2f) her.Face(V(0, 0, 13f));
                Watching(her.root.position + V(0, 1.2f, 0));
            });
    }

    // Элеонора доходит до своего места: видно, откуда она взялась.
    IEnumerator Arrives(Vector3 from, Vector3 to, string how, string line, params Vector3[] path)
    {
        var her = Eleanor();
        if (her == null) yield break;
        HideHero();
        var end = path[path.Length - 1];
        yield return CutShot(from, to, path[0], end, "", how, 6f,
            (k, t) =>
            {
                her.Walk(t / 5.2f, t, path);
                Watching(her.root.position + V(0, 1.2f, 0));
            });
        var toward = to - end;
        toward.y = 0;
        toward.Normalize();
        yield return CutShot(end + toward * 2.8f + V(0, 1.65f, 0), end + toward * 2.1f + V(0, 1.6f, 0), end + V(0, 1.3f, 0), end + V(0, 1.4f, 0),
            "Элеонора", line, 5f, (k, t) => her.Face(Hero.View.transform.position), 45f);
    }

    IEnumerator WorkshopEleanor() => Arrives(V(-1.2f, 2.3f, 55f), V(-0.6f, 2.1f, 56.5f),
        "Шаги за спиной. Элеонора прошла в мастерскую следом за вами и догнала вас у машины.",
        "«Третья пластина пуста. Кто-то вынул её раньше нас, Артур».", V(0.4f, 0, 69f), V(1f, 0, 64f), V(2.6f, 0, 60.5f));

    IEnumerator AsylumEleanor() => Arrives(V(-0.4f, 2.2f, 39.2f), V(0f, 2f, 39f),
        "Пока вы разбирали приказ, Элеонора прошла через южное крыло и нашла вас у камеры.",
        "«Ключ от архива у тебя. Поговори со мной, прежде чем идти вниз».", V(0.8f, 0, 31.5f), V(1.7f, 0, 35.5f), V(2.6f, 0, 38.6f));

    IEnumerator CathedralEleanor() => Arrives(V(0.4f, 3.1f, 24f), V(2f, 2.6f, 24f), // с юга её закрывала статуя
        "Элеонора спускается в собор следом и обходит площадки, чтобы встать у правого рычага машины.",
        "«Я буду держать заслонку. Только скажи какую».", V(3f, 0, 15f), V(3f, 0, 21.4f), V(4.6f, 0, 22.4f), V(7.2f, 0, 22.5f));

    // Порядок трёх мест у камеры: куда смотреть и где совмещать.
    IEnumerator Cell()
    {
        HideHero();
        IEnumerator Spot3(string name, Vector3 fallback, Vector3 from, string text)
        {
            var found = Root(name);
            var at = found ? found.transform.position : fallback;
            var pin = Temporary("Pin", at + V(0, 1.35f, 0)).transform;
            var gold = Hex("FFC24A");
            Fx.Part(pin, PrimitiveType.Cube, Vector3.zero, Vector3.one * 0.14f, Fx.Mat(gold, true)).transform.localRotation = Quaternion.Euler(45, 0, 45);
            Fx.Part(pin, PrimitiveType.Cylinder, V(0, -0.65f, 0), V(0.015f, 0.55f, 0.015f), Fx.Mat(gold, true));
            var light = Glow(pin, gold, 3f);
            Sounds.Play(Sfx.Mystic);
            yield return CutShot(from, Vector3.Lerp(from, at + V(0, 1.2f, 0), 0.25f), at + V(0, 0.5f, 0), at + V(0, 0.4f, 0), "", text, 5f,
                (k, t) =>
                {
                    pin.position = at + V(0, 1.35f + Mathf.Sin(t * 4f) * 0.07f, 0);
                    pin.Rotate(0, 90f * Time.deltaTime, 0, Space.World);
                    light.intensity = 2f + Mathf.Sin(t * 5f);
                });
            pin.gameObject.SetActive(false);
        }
        yield return Spot3("Эхо у матраса", V(-3.4f, 0, 38.4f), V(-2.1f, 2.5f, 36f), "Первое: эхо у матраса. Там ученик прячет листок.");
        yield return Spot3("Эхо в стекле", V(-4.4f, 0, 33.4f), V(-2f, 2.1f, 35.6f), "Второе: эхо в стекле шкафа. В отражении видно то, чего не видно прямо.");
        yield return Spot3("Упавший поднос", V(-2.6f, 0, 37.2f), V(-4.1f, 2.6f, 35.1f),
            "Третье: упавший поднос. Он звенит в обоих эхо, по этому звуку их и совмещают. Метка на экране ведёт по порядку.");
    }

    // ---------- концовки ----------

    IEnumerator EndDawn()
    {
        var her = Eleanor();
        Place(V(0.9f, 0.05f, 26.4f), V(0, 0, 28f));
        undo.Add(() => Reaching(0));
        var spin = Wheels();
        Sounds.Play(Sfx.CycleStop);
        yield return CutShot(V(-2.4f, 1.9f, 23.4f), V(-1.6f, 1.7f, 24.4f), V(0.7f, 1.2f, 27.4f), V(0.7f, 1.2f, 27.4f), "",
            "Артур берётся за настоящий тормоз и тянет его на себя.", 5f,
            (k, t) =>
            {
                Reaching(Span(t, 0.2f, 1f));
                spin(Mathf.Lerp(6f, 0f, (t - 1.2f) / 3.2f));
            });
        var sun = Glow(Temporary("Dawn", V(0, 12f, 20f)).transform, Hex("FFCE8E"), 40f);
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(32f, -28f, 0);
        Sounds.Play(Sfx.CaseClosed);
        yield return CutShot(V(0, 2.8f, 17f), V(0, 5f, 13f), V(0, 4f, 30f), V(0, 7f, 34f), "",
            "Шестерни встают одна за другой. Дождь над Лондоном прекращается. Впервые за много ночей наступает рассвет.", 6.5f,
            (k, t) => { spin(0); Reaching(0); sun.intensity = 2.6f * k; }, 62f);
        yield return CutShot(V(-1.9f, 1.9f, 23.2f), V(-1.4f, 1.75f, 23.9f), V(2f, 1.3f, 25f), V(1.4f, 1.3f, 26.1f), "Элеонора",
            "«Слышишь, Артур? Бьют семь. Самые обычные семь».", 6f,
            (k, t) =>
            {
                spin(0);
                sun.intensity = 2.6f;
                if (her == null) return;
                her.Walk(t / 4f, t, V(7.2f, 0, 22.5f), V(4.4f, 0, 22.4f), V(1.9f, 0, 25.9f)); // в обход колонны
                if (t > 4f) her.Face(Hero.transform.position);
            });
    }

    IEnumerator EndSacrifice()
    {
        var her = Eleanor();
        Place(V(0.9f, 0.05f, 26.4f), V(0, 0, 28f));
        undo.Add(() => Reaching(0));
        var spin = Wheels();
        Sounds.Play(Sfx.CycleRewind);
        yield return CutShot(V(-2.4f, 1.9f, 23.4f), V(-1.6f, 1.7f, 24.4f), V(0.7f, 1.2f, 27.4f), V(0.7f, 1.3f, 27.4f), "",
            "Артур открывает аварийный протокол: колокол, песочные часы, луна, ключ.", 5f,
            (k, t) => { Reaching(Span(t, 0.2f, 1f)); spin(1f + 8f * k); });
        var heart = V(0, 1.4f, 27.4f);
        var memories = Enumerable.Range(0, 28).Select(i =>
        {
            var one = Temporary("Memory " + i, heart).transform;
            Fx.Part(one, PrimitiveType.Sphere, Vector3.zero, Vector3.one * (0.09f + i % 3 * 0.04f), Fx.Mat(i % 4 == 0 ? Fx.Present : Fx.Past, true));
            return one;
        }).ToArray();
        var glow = Glow(Temporary("Heart", heart).transform, Fx.Past, 14f);
        Sounds.Play(Sfx.Mystic);
        yield return CutShot(V(0, 2.4f, 18f), V(0, 4.2f, 15f), V(0, 2.5f, 28f), V(0, 6f, 28f), "",
            "Машина отдаёт городу всё, что забрала: чужие минуты, имена, голоса.", 6.5f,
            (k, t) =>
            {
                spin(9f);
                Reaching(0);
                glow.intensity = 3f + 4f * k;
                for (var i = 0; i < memories.Length; i++)
                {
                    var way = Mathf.Max(0, t - i * 0.12f);
                    var a = i * 2.4f + way * 1.3f;
                    memories[i].position = heart + V(Mathf.Cos(a) * way * 1.2f, way * (1f + i % 5 * 0.25f), Mathf.Sin(a) * way * 0.9f - way * 0.6f);
                }
            }, 62f);
        foreach (var m in memories) m.gameObject.SetActive(false);
        var shape = Hero.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
        undo.Add(() => { foreach (var r in shape) if (r) r.enabled = true; });
        var self = Glow(Temporary("Fade", Hero.transform.position + V(0, 1.2f, 0)).transform, Fx.Past, 5f);
        Sounds.Play(Sfx.CycleShatter);
        yield return CutShot(V(-1.4f, 1.8f, 24f), V(-0.8f, 1.6f, 24.7f), V(0.9f, 1.1f, 26.4f), V(0.9f, 1.2f, 26.4f), "",
            "Цена — его собственное место в этой временной линии.", 6f,
            (k, t) =>
            {
                spin(2f);
                var gone = Mathf.RoundToInt(Span(t, 0.8f, 3.6f) * shape.Length);
                for (var i = 0; i < shape.Length; i++) if (shape[i]) shape[i].enabled = i >= gone;
                self.intensity = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 5f)) * 5f;
            }, 45f);
        yield return CutShot(V(-1.8f, 2.5f, 22f), V(-1.2f, 2.3f, 16f), V(7f, 1.2f, 22f), V(1.2f, 1.2f, 9f), "",
            "Элеонора выходит из собора одна. Она всё ещё помнит, что должна кого-то дождаться.", 7f,
            (k, t) =>
            {
                spin(0.3f);
                if (her == null) return;
                her.Walk(t / 6.5f, t, V(7.2f, 0, 22.5f), V(4.4f, 0, 22.4f), V(3f, 0, 21f), V(3f, 0, 15f), V(1.2f, 0, 9f));
                Watching(her.root.position + V(0, 1.2f, 0));
            });
    }

    IEnumerator EndMidnight()
    {
        var stage = Stage("ending");
        Place(V(0, 0.05f, 24.4f), V(0, 0, 26.4f));
        var spin = Wheels();
        Sounds.Play(Sfx.Mystic);
        yield return CutShot(V(2f, 1.55f, 23.8f), V(1.35f, 1.35f, 24.7f), V(0, 0.9f, 26.4f), V(0, 0.9f, 26.4f), "Эмили",
            "«Папа, посмотри рисунок…»", 5.5f, (k, t) => spin(0.2f), 45f);
        StartCoroutine(M.Sounds.ThirteenBells());
        yield return CutShot(V(0.8f, 2.8f, 20f), V(0, 4.4f, 16f), V(0, 2f, 28f), V(0, 5f, 30f), "",
            "Прежде чем он успевает ответить, звучит тринадцатый удар. Машина раскручивается назад.", 6.5f,
            (k, t) => spin(-1f - 22f * k), 62f);
        if (stage) stage.SetActive(false);
        yield return CutShot(V(1.4f, 1.7f, 22.2f), V(1f, 1.65f, 23f), V(0, 1.4f, 24.4f), V(0, 1.5f, 24.4f), "",
            "Темнота. Дождь. Где-то в кабинете часы снова идут назад.", 5.5f,
            (k, t) => { spin(-23f); eyes = Span(t, 1f, 4f); }, 45f);
    }
}

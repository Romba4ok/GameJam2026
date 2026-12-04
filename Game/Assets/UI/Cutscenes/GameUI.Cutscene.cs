using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

// Сюжетные кат-сцены: камера сама показывает событие, внизу субтитры. Мир живёт, персонаж и враги ждут.
// Пробел, Enter или щелчок — следующий кадр, Esc — пропустить всю сцену.
public partial class GameUI
{
    public static readonly (string id, string title)[] Cutscenes =
    {
        ("wake", "Пробуждение"), ("visit", "Стук в дверь"), ("thirteen", "Тринадцатый час"), ("creature", "Первое существо"),
        ("memory", "Потерянное воспоминание"), ("truth", "Раскрытие истины"), ("meeting", "Финальная встреча"),
    };

    // Сцены, которые начинаются сами, когда в локации появился сюжетный флаг. Остальные зовут напрямую.
    static readonly (string id, string location, string flag)[] CutTriggers =
    {
        ("thirteen", "London", "london_reached"), ("creature", "Clockmaker", "workshop_entered"),
        ("memory", "Clockmaker", "faceless_defeated"), ("truth", "Archive", "first_launch_heard"),
    };

    public string CutsceneId { get; private set; } = "";
    public string Subtitle { get; private set; } = "";
    string speaker = "";
    Action cutDone;
    Coroutine cutRun;
    bool cutNext;
    float cutStart, eyes;
    readonly List<Action> undo = new List<Action>();

    public void PlayCutscene(string id, Action done = null)
    {
        EndCutscene(false);
        Open("cutscene");
        CutsceneId = id;
        cutDone = done;
        cutStart = Time.unscaledTime;
        notices.Clear();
        S.SetFlag("cut_" + id); // каждая сцена показывается один раз за ночь
        var view = Hero.View;
        view.enabled = false;
        undo.Add(() => view.enabled = true);
        HideMarkers();
        cutRun = StartCoroutine(Scene(id));
    }

    public void SkipCutscene() => EndCutscene(true);
    public void NextShot() => cutNext = true;

    void EndCutscene(bool finished)
    {
        if (CutsceneId == "") return;
        if (cutRun != null) StopCoroutine(cutRun);
        for (var i = undo.Count - 1; i >= 0; i--) undo[i]();
        undo.Clear();
        CutsceneId = Subtitle = speaker = "";
        eyes = 0;
        var then = cutDone;
        cutDone = null;
        if (Panel == "cutscene") Close();
        if (finished) then?.Invoke();
    }

    void PollCutscenes()
    {
        if (Panel != "" || !M.Playing || M.Busy || S.Dead) return;
        foreach (var (id, location, flag) in CutTriggers)
            if (M.LoadedLocation == location && S.Has(flag) && !S.Has("cut_" + id))
            {
                PlayCutscene(id);
                return;
            }
    }

    void UpdateCutscene()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) SkipCutscene();
        else if (Time.unscaledTime - cutStart > 0.4f && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0))) NextShot();
    }

    IEnumerator Scene(string id)
    {
        yield return id == "wake" ? Wake() : id == "visit" ? Visit() : id == "thirteen" ? Thirteen() : id == "creature" ? Creature()
            : id == "memory" ? Memory() : id == "truth" ? Truth() : Meeting();
        EndCutscene(true);
    }

    // Один кадр: камера плавно идёт из from в to, взгляд — из look в lookTo.
    IEnumerator CutShot(Vector3 from, Vector3 to, Vector3 look, Vector3 lookTo, string who, string text, float seconds = 6f, Action<float, float> act = null, float fov = 55f)
    {
        speaker = who;
        Subtitle = text;
        cutNext = false;
        var cam = Hero.View.transform;
        for (var t = 0f; ; t += Time.deltaTime)
        {
            var k = Mathf.SmoothStep(0, 1, t / seconds);
            Hero.View.Lens.fieldOfView = fov;
            cam.position = Vector3.Lerp(from, to, k);
            cam.rotation = Quaternion.LookRotation(Vector3.Lerp(look, lookTo, k) - cam.position);
            act?.Invoke(k, t);
            if (t >= seconds || cutNext) break;
            yield return null;
        }
        act?.Invoke(1f, seconds);
    }

    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    // ---------- помощники ----------

    // Искры над предметами и надписи-подсказки — часть игры, в кино им не место.
    void HideMarkers()
    {
        foreach (var root in SceneManager.GetSceneByName(M.LoadedLocation).GetRootGameObjects())
        {
            foreach (var spark in root.GetComponentsInChildren<global::Glint>())
            {
                var go = spark.gameObject;
                go.SetActive(false);
                undo.Add(() => { if (go) go.SetActive(true); });
            }
            foreach (var label in root.GetComponentsInChildren<TextMesh>())
            {
                var view = label.GetComponent<Renderer>();
                if (!view.enabled) continue;
                view.enabled = false;
                undo.Add(() => { if (view) view.enabled = true; });
            }
        }
    }

    GameObject Stage(string id)
    {
        var stage = SceneManager.GetSceneByName(M.LoadedLocation).GetRootGameObjects().FirstOrDefault(r => r.name == "Cutscene " + id);
        if (!stage) return null;
        stage.SetActive(true);
        undo.Add(() => { if (stage) stage.SetActive(false); });
        return stage;
    }

    void HideHero()
    {
        var shown = Hero.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToList();
        foreach (var r in shown) r.enabled = false;
        undo.Add(() => { foreach (var r in shown) if (r) r.enabled = true; });
    }

    // Поставить героя на отметку лицом к цели; после сцены он вернётся на место.
    void Place(Vector3 at, Vector3 face)
    {
        var hero = Hero.transform;
        var (was, turned) = (hero.position, hero.rotation);
        face.y = at.y;
        M.Player.SpawnAt(at, Quaternion.LookRotation(face - at), false);
        undo.Add(() => M.Player.SpawnAt(was, turned, false));
    }

    GameObject Temporary(string name, Vector3 at)
    {
        var go = new GameObject(name);
        go.transform.position = at;
        undo.Add(() => { if (go) Destroy(go); });
        return go;
    }

    Light Glow(Transform parent, Color color, float range)
    {
        var light = parent.gameObject.AddComponent<Light>();
        light.color = color;
        light.range = range;
        light.intensity = 0;
        return light;
    }

    // Вихрь из светящихся осколков: radius и speed можно менять на ходу.
    Transform Vortex(Vector3 at, Color color, int count = 18)
    {
        var root = Temporary("Vortex", at).transform;
        for (var i = 0; i < count; i++)
        {
            var a = i * 2.4f;
            var r = 0.06f + 0.32f * i / count;
            // Штрихи по касательной: во вращении читаются как спираль, а не как россыпь точек.
            var streak = Fx.Part(root, PrimitiveType.Sphere, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0), new Vector3(0.018f, 0.05f + 0.28f * r, 0.018f), Fx.Mat(color, true));
            streak.transform.localRotation = Quaternion.Euler(0, 0, a * Mathf.Rad2Deg + 15f);
        }
        root.localScale = Vector3.zero;
        return root;
    }

    // Все стрелки локации: на время сцены ими управляет она.
    List<Transform> Hands()
    {
        var found = new List<Transform>();
        foreach (var root in SceneManager.GetSceneByName(M.LoadedLocation).GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>())
            {
                var clock = t.GetComponent<ClockHands>();
                Behaviour driver = clock ? clock : t.name.Contains("Hand") ? (Behaviour)t.GetComponent<Spinner>() : null;
                if (!driver && !t.name.StartsWith("Hand_")) continue;
                var rest = t.localRotation;
                if (driver) driver.enabled = false;
                found.Add(t);
                undo.Add(() => { if (t) t.localRotation = rest; if (driver) driver.enabled = true; });
            }
        return found;
    }

    // ---------- сцены ----------

    IEnumerator Wake()
    {
        HideHero();
        var hands = Hands();
        Action<float, float> backwards = (k, t) => { foreach (var h in hands) if (h) h.Rotate(0, 0, 150f * Time.deltaTime, Space.Self); };
        var looped = S.Cycles > 0;
        yield return CutShot(V(0.2f, 1.75f, 4.7f), V(0.15f, 1.65f, 4.4f), V(0, 1.5f, 0), V(-0.2f, 0.9f, 3f), "",
            looped ? "Снова полночь. Артур Блэквуд открывает глаза за тем же столом." : "Лондон, 1897 год. Дождь. Детектив Артур Блэквуд открывает глаза в своём кабинете.", 6f,
            (k, t) =>
            {
                // Веки открываются, смыкаются ещё раз и расходятся.
                eyes = t < 1.2f ? 1f - t / 1.2f * 0.7f : t < 1.7f ? 0.3f + (t - 1.2f) * 1.4f : Mathf.Max(0, 1f - (t - 1.7f) / 1.1f);
                backwards(k, t);
            });
        eyes = 0;
        yield return CutShot(V(0.65f, 1.55f, 3.75f), V(0.35f, 1.2f, 3.3f), V(0.15f, 0.85f, 3f), V(0.15f, 0.85f, 3f), "",
            "Карманные часы на столе идут назад. Секунда за секундой.", 5.5f, backwards, 45f);
    }

    // Элеонора стучит в дверь кабинета, отдаёт Артуру запечатанное письмо и уходит.
    IEnumerator Visit()
    {
        var stage = Stage("visit");
        var guest = stage ? stage.transform.Find("Guest") : null;
        if (guest)
        {
            var rest = guest.position;
            var turned = guest.rotation;
            guest.gameObject.SetActive(false);
            undo.Add(() => { if (guest) { guest.SetPositionAndRotation(rest, turned); guest.gameObject.SetActive(true); } });
        }
        Place(V(2.5f, 0.05f, 4.1f), V(5f, 0, 4.1f));
        // Рука с конвертом протянута к Артуру; зонт из этой руки на время убран, иначе торчит копьём.
        var umbrella = guest ? Fx.Find(guest, "Eleanor_Umbrella") : null;
        if (umbrella)
        {
            umbrella.gameObject.SetActive(false);
            undo.Add(() => { if (umbrella) umbrella.gameObject.SetActive(true); });
        }
        var arm = guest ? Fx.Find(guest, "Arm_R") : null;
        if (arm)
        {
            var down = arm.localRotation;
            arm.localRotation = down * Quaternion.Euler(-68f, 0, 0);
            undo.Add(() => { if (arm) arm.localRotation = down; });
        }
        var offered = V(3.34f, 1.17f, 4.3f);
        var raised = arm ? arm.localRotation : Quaternion.identity;
        var knocked = 0;
        yield return CutShot(V(0.9f, 1.8f, 5.9f), V(1.7f, 1.7f, 5.6f), V(5f, 1.5f, 4f), V(5f, 1.45f, 4f), "",
            "Тишину разрывает стук в дверь. Кто-то пришёл за полночь.", 4.5f,
            (k, t) =>
            {
                if (knocked > 1 || t < 0.4f + knocked * 1.8f) return;
                knocked++;
                global::Sounds.Knock();
            });
        Sounds.Play(Sfx.Door);
        if (guest) guest.gameObject.SetActive(true);
        var envelope = Temporary("Envelope", offered).transform;
        Fx.Part(envelope, PrimitiveType.Cube, Vector3.zero, new Vector3(0.012f, 0.17f, 0.27f), Fx.Mat(Hex("D9CBA6"), false));
        foreach (var side in new[] { -1, 1 })
            Fx.Part(envelope, PrimitiveType.Sphere, new Vector3(side * 0.01f, 0, 0), new Vector3(0.012f, 0.055f, 0.055f), Fx.Mat(Hex("8E2A22"), false));
        var light = Glow(envelope, Hex("FFD9A0"), 1.4f);
        light.intensity = 0.7f;
        yield return CutShot(V(2f, 1.75f, 6.1f), V(2.5f, 1.6f, 5.7f), V(3.2f, 1.3f, 4f), V(3.15f, 1.25f, 4f), "Элеонора",
            "«Артур, меня просили отдать это ровно в полночь. На конверте твой почерк».", 6f);
        yield return CutShot(V(2.5f, 1.65f, 5.9f), V(2.7f, 1.5f, 5.5f), V(3.25f, 1.2f, 4.15f), V(3.05f, 1.2f, 4.15f), "",
            "Элеонора протягивает запечатанное письмо. Артур берёт его.", 5f,
            (k, t) => envelope.position = Vector3.Lerp(offered, V(2.82f, 1.14f, 4.22f), Mathf.SmoothStep(0, 1, (t - 1.8f) / 2.2f)), 45f);
        yield return CutShot(V(3.9f, 1.75f, 5.3f), V(3.7f, 1.7f, 5f), V(2.5f, 1.5f, 4.1f), V(2.5f, 1.45f, 4.1f), "Артур",
            "«Почерк мой. Но я этого не писал».", 4.5f, null, 45f);
        yield return CutShot(V(1.4f, 1.8f, 6.2f), V(1.5f, 1.75f, 6.1f), V(3.8f, 1.2f, 4f), V(4.6f, 1.2f, 4f), "Элеонора",
            "«Прочти. Я сейчас вернусь — услышишь стук, впусти меня».", 5f,
            (k, t) =>
            {
                if (!guest) return;
                if (arm) arm.localRotation = Quaternion.Slerp(raised, raised * Quaternion.Euler(68f, 0, 0), t / 0.8f);
                var way = Mathf.SmoothStep(0, 1, (t - 1.8f) / 2.6f);
                guest.position = Vector3.Lerp(V(3.9f, 0, 4f), V(4.75f, 0, 4f), way);
                guest.rotation = Quaternion.Euler(0, Mathf.Lerp(-90f, 90f, Mathf.Clamp01((t - 1.2f) / 0.6f)), 0);
            });
        if (guest) guest.gameObject.SetActive(false);
        envelope.gameObject.SetActive(false);
        Sounds.Play(Sfx.Door);
        yield return CutShot(V(-0.35f, 1.9f, 1.9f), V(-0.6f, 1.5f, 2.45f), V(-0.55f, 0.85f, 3f), V(-0.6f, 0.85f, 3.02f), "",
            "Письмо ложится на стол рядом с часами и револьвером.", 5.5f, null, 45f);
    }

    IEnumerator Thirteen()
    {
        HideHero();
        var stage = Stage("thirteen");
        var leaf = stage ? Fx.Find(stage.transform, "ClockDoor_Leaf") : null;
        if (leaf)
        {
            var rest = leaf.localRotation;
            undo.Add(() => { if (leaf) leaf.localRotation = rest; });
        }
        undo.Add(() => M.Frozen = false);
        StartCoroutine(M.Sounds.ThirteenBells());
        yield return CutShot(V(0, 5.5f, -3f), V(0, 4.2f, 3f), V(0, 6f, 30f), V(0, 4f, 30f), "",
            "Ночной Лондон. Где-то над крышами бьют часы: одиннадцать… двенадцать…", 6f);
        M.Frozen = true;
        Sounds.Play(Sfx.CycleStop);
        yield return CutShot(V(2.6f, 2.4f, 9f), V(1.4f, 2f, 12f), V(-1f, 2.4f, 19f), V(0, 1.8f, 19.5f), "",
            "Тринадцать. Дождь замирает прямо в воздухе.", 5.5f);
        Sounds.Play(Sfx.Door);
        var swirl = Vortex(V(0, 1.4f, 19.62f), Fx.Future, 30);
        var glow = Glow(swirl, Fx.Future, 7f);
        var shut = leaf ? leaf.localRotation : Quaternion.identity;
        yield return CutShot(V(0.9f, 1.8f, 13.5f), V(0, 1.55f, 16.2f), V(0, 1.5f, 19.5f), V(0, 1.4f, 19.5f), "",
            "Под аркой открывается дверь, которой там никогда не было. Она ведёт вниз, в подземелья под городом.", 6.5f,
            (k, t) =>
            {
                var open = Mathf.SmoothStep(0, 1, t / 3.5f);
                if (leaf) leaf.localRotation = shut * Quaternion.Euler(0, -105f * open, 0);
                swirl.localScale = Vector3.one * open * 1.5f;
                swirl.Rotate(0, 0, 90f * Time.deltaTime);
                glow.intensity = open * 4f;
            });
    }

    IEnumerator Creature()
    {
        var monster = FindObjectsByType<Enemy>(FindObjectsSortMode.None).FirstOrDefault(e => e.Id == "faceless_1");
        if (!monster) yield break;
        var body = monster.transform;
        var home = body.position;
        var turned = body.rotation;
        undo.Add(() => { if (body) body.SetPositionAndRotation(home, turned); });
        Place(V(1.1f, 0.05f, 4.5f), home);
        body.rotation = Quaternion.LookRotation(V(0, 0, -1));
        Sounds.Play(Sfx.Boss);
        yield return CutShot(V(-1.6f, 1.5f, 4f), V(-1f, 1.5f, 5.5f), V(0, 1.3f, 11f), V(0, 1.2f, 10f), "",
            "Из тумана мастерской выходит что-то мохнатое. Четыре глаза смотрят не на вас, а на ваши часы.", 6f,
            (k, t) => { if (body) body.position = home + V(0, Mathf.Lerp(-1.6f, 0, t / 3.5f), Mathf.Lerp(2.5f, 0, t / 4.5f)); });
        var swirl = Vortex(home + V(0, 1.05f, -0.75f), Fx.Past, 26);
        var glow = Glow(swirl, Fx.Past, 5f);
        Sounds.Play(Sfx.Mystic);
        yield return CutShot(home + V(0.7f, 1.5f, -3.2f), home + V(0.1f, 1.2f, -2.1f), home + V(0, 1.2f, 0), home + V(0, 1.05f, 0), "",
            "В его животе разгорается вихрь. Там кружатся чужие украденные минуты.", 5.5f,
            (k, t) =>
            {
                swirl.localScale = Vector3.one * Mathf.SmoothStep(0, 1f, t / 4f);
                swirl.Rotate(0, 0, (120f + 260f * k) * Time.deltaTime);
                glow.intensity = 3.5f * k;
            }, 45f);
        Hero.Posing = true;
        undo.Add(() => Hero.Posing = false);
        Sounds.Play(Sfx.Reload);
        var hero = Hero.transform;
        yield return CutShot(hero.position + hero.rotation * V(-1.5f, 1.5f, 1.9f), hero.position + hero.rotation * V(-1f, 1.45f, 1.5f),
            hero.position + V(0, 1.25f, 0), hero.position + V(0, 1.3f, 0), "Артур",
            "«Так ты голоден до времени? Тогда сначала попробуй свинец».", 5f,
            (k, t) => swirl.Rotate(0, 0, 300f * Time.deltaTime), 45f);
    }

    IEnumerator Memory()
    {
        var dropped = FindFirstObjectByType<MemoryPickup>();
        var hero = Hero.transform;
        var from = dropped ? dropped.transform.position : hero.position + hero.forward * 3f + Vector3.up * 1.3f;
        Place(hero.position, from);
        var watch = Fx.Find(hero, "Watch");
        var ahead = hero.forward;
        var side = hero.right;
        var sphere = Temporary("Memory sphere", from).transform;
        Fx.Part(sphere, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.16f, Fx.Mat(Fx.Past, true));
        var halo = Vortex(from, Fx.Past, 22);
        halo.SetParent(sphere, false);
        halo.localPosition = Vector3.zero;
        halo.localScale = Vector3.one * 0.9f;
        var glow = Glow(sphere, Fx.Past, 5f);
        Sounds.Play(Sfx.Mystic);
        yield return CutShot(from + side * 1.9f + V(0, 0.4f, 0), from + side * 1.3f + V(0, 0.5f, 0), from, from + V(0, 0.5f, 0), "",
            "Чудовище рассыпается. Но то, из чего оно было сделано, не исчезает: это чьё-то украденное воспоминание.", 5.5f,
            (k, t) =>
            {
                sphere.position = from + V(0, 0.5f * k + Mathf.Sin(t * 3f) * 0.05f, 0);
                sphere.localScale = Vector3.one * Mathf.Min(1f, 0.3f + t / 2f);
                halo.rotation = Hero.View.transform.rotation * Quaternion.Euler(0, 0, t * 140f);
                glow.intensity = 2f + Mathf.Sin(t * 6f);
            });
        var lifted = from + V(0, 0.5f, 0);
        var target = watch ? watch.position : hero.position + V(0, 1.1f, 0);
        yield return CutShot(target + ahead * 2.2f + side * 1.2f + V(0, 0.5f, 0), target + ahead * 1.1f + side * 0.5f + V(0, 0.15f, 0), lifted, target, "",
            "Светящаяся сфера уходит в карманные часы. Теперь Артур может отмотать назад собственное прошлое (F).", 5.5f,
            (k, t) =>
            {
                var way = Mathf.Clamp01(t / 3f);
                var swing = side * Mathf.Sin(way * Mathf.PI * 3f) * 0.5f * (1f - way);
                sphere.position = Vector3.Lerp(lifted, watch ? watch.position : target, way * way) + swing;
                sphere.localScale = Vector3.one * Mathf.Lerp(1f, 0.05f, way);
                halo.rotation = Hero.View.transform.rotation * Quaternion.Euler(0, 0, t * 300f);
                glow.intensity = way < 1f ? 2.5f : Mathf.Max(0.8f, 5f - (t - 3f) * 3f);
            }, 45f);
        Sounds.Play(Sfx.Pickup);
    }

    IEnumerator Truth()
    {
        var stage = Stage("truth");
        var before = stage ? stage.transform.Find("Previous") : null;
        if (before) before.gameObject.SetActive(false);
        Place(V(0.9f, 0.05f, 15.2f), V(0, 0, 18.5f));
        Sounds.Play(Sfx.Mystic);
        yield return CutShot(V(0.2f, 1.7f, 13.2f), V(-0.5f, 1.35f, 15.2f), V(-1.2f, 0.9f, 17.2f), V(-1.4f, 0.85f, 17.2f), "",
            "Запись обрывается. Посреди архива стоит девочка. Эмили. Ваша дочь.", 6f);
        yield return CutShot(V(0f, 1.15f, 15.1f), V(-0.4f, 1.15f, 15.5f), V(-1.4f, 0.85f, 17.2f), V(-1.4f, 0.9f, 17.2f), "Эмили",
            "«Папа, ты опять опоздаешь?»", 5f, null, 40f);
        yield return CutShot(V(2f, 1.9f, 13.4f), V(1.6f, 1.75f, 14f), V(0, 1.2f, 17.8f), V(-0.2f, 1.2f, 17.8f), "",
            "Артур вспоминает всё. Она умерла, а он построил машину, чтобы услышать её ещё один раз.", 6.5f);
        if (before) before.gameObject.SetActive(true);
        Sounds.Play(Sfx.CycleShatter);
        yield return CutShot(V(0.7f, 1.7f, 15.4f), V(0.15f, 1.6f, 16.6f), V(0, 1.35f, 18.5f), V(0, 1.45f, 18.5f), "",
            "В зеркале — человек в вашем пальто. Предыдущий вы. Его часы идут вперёд.", 6f, null, 48f);
    }

    IEnumerator Meeting()
    {
        var boss = Doppelganger.Active;
        var at = boss ? boss.transform.position : V(0, 0, 18);
        HideHero();
        Sounds.Play(Sfx.Boss);
        yield return CutShot(at + V(1.8f, 1.1f, -8f), at + V(0.6f, 1.7f, -3.6f), at + V(0, 1.4f, 0), at + V(0, 1.6f, 0), "",
            "Подземный собор. У машины ждёт Первый Артур — тот, кто запустил эту ночь самым первым.", 6f);
        var wheels = SceneManager.GetSceneByName(M.LoadedLocation).GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Spinner>()).ToList();
        foreach (var w in wheels)
        {
            var speed = w.speed;
            undo.Add(() => { if (w) w.speed = speed; });
        }
        var rest = wheels.Select(w => w.speed).ToList();
        Action<float> spin = power => { for (var i = 0; i < wheels.Count; i++) if (wheels[i]) wheels[i].speed = rest[i] * power; };
        Sounds.Play(Sfx.CycleRewind);
        yield return CutShot(V(2.5f, 2f, at.z - 7f), V(0.5f, 4f, at.z - 3f), V(0, 4f, at.z + 12f), V(0, 7f, at.z + 14f), "",
            "Огромный часовой механизм начинает вращаться.", 5.5f, (k, t) => spin(1f + 24f * k), 62f);
        var pulse = 0f;
        var cam = Hero.View.transform;
        yield return CutShot(at + V(-3.5f, 2.4f, -7f), at + V(2.5f, 1.8f, -5.5f), at + V(0, 1.8f, 0), at + V(0, 1.7f, 0), "",
            "Пространство гнётся. До тринадцатого удара остаются последние мгновения.", 6.5f,
            (k, t) =>
            {
                spin(25f);
                cam.rotation *= Quaternion.Euler(0, 0, Mathf.Sin(t * 2.3f) * 9f * k);
                Hero.View.Lens.fieldOfView = 60f + Mathf.Sin(t * 5f) * 10f * k;
                if (t < pulse) return;
                pulse = t + 0.5f;
                Fx.Ring(at + V(0, 0.2f, 0), 1.5f, Fx.Future, 1.2f);
                Sounds.Play(Sfx.Toll);
            });
    }

    // ---------- кадр ----------

    void DrawCutscene()
    {
        var t = Time.unscaledTime - cutStart;
        var bar = 92f * Mathf.SmoothStep(0, 1, t / 0.5f);
        if (eyes > 0)
        {
            Fill(new Rect(0, 0, width, 362f * eyes), Color.black);
            Fill(new Rect(0, 720 - 362f * eyes, width, 362f * eyes), Color.black);
        }
        Fill(new Rect(0, 0, width, bar), Color.black);
        Fill(new Rect(0, 720 - bar - 40, width, bar + 40), new Color(0, 0, 0, eyes > 0.5f ? 1f : 0.86f));
        Fill(new Rect(0, 0, width, 720), new Color(0, 0, 0, 1f - t / 0.6f));
        var title = Cutscenes.FirstOrDefault(c => c.id == CutsceneId).title;
        Typeset(new Rect(32, 22, 600, 46), title, 28, Gold, Mathf.Clamp01(t - 0.3f), false, TextAnchor.MiddleLeft);
        if (speaker != "") Typeset(new Rect(width / 2 - 400, 592, 800, 30), speaker, 21, Gold, 1f);
        Typeset(new Rect(width / 2 - 470, speaker != "" ? 620 : 598, 940, speaker != "" ? 62 : 80), Subtitle, 26, Ivory, 1f, false, TextAnchor.MiddleCenter, true);
        Typeset(new Rect(width - 520, 690, 492, 24), "Пробел — дальше   ·   Esc — пропустить", 16, Grey, 1f, false, TextAnchor.MiddleRight);
    }
}

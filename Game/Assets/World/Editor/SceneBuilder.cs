using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Kind = Interactable.Kind;

// Строит сцены локаций из кода. ПЕРЕЗАПИСЫВАЕТ сцены: после ручных правок в редакторе не запускать.
// Остальные части: .Look (материалы и постобработка), .Props (мебель, свет, окна), .Rooms (архитектура и предметы).
public static partial class SceneBuilder
{
    const string Scenes = "Assets/World/Locations";
    const string Materials = "Assets/World/Materials";
    const string Arenas = "Assets/Tests/Gameplay/Arenas";
    const string GameplayResources = "Assets/Gameplay/Resources";

    [MenuItem("Thirteenth Hour/Пересобрать сцены (перезаписывает)")]
    public static void Build()
    {
        Directory.CreateDirectory(Scenes);
        Directory.CreateDirectory(Materials);
        Directory.CreateDirectory("Assets/World/NavMesh");
        AssetDatabase.Refresh();
        MakeMaterials();
        PostProfiles();
        GameplayAssets();

        Scene("Office", Office);
        Scene("London", London);
        Scene("Clockmaker", Clockmaker);
        Scene("Asylum", Asylum);
        Scene("Archive", Archive);
        Scene("Cathedral", Cathedral);
        MainScene();
        Arena("combat_arena", CombatArena);
        Arena("time_lab", TimeLab);
        Arena("ricochet_room", RicochetRoom);
        Arena("boss_arena", BossArena);

        var list = new List<EditorBuildSettingsScene> { Entry($"{Scenes}/Main.unity") };
        foreach (var name in SaveSystem.Locations) list.Add(Entry($"{Scenes}/{name}.unity"));
        foreach (var name in Main.Arenas) list.Add(Entry($"{Arenas}/{name}.unity"));
        EditorBuildSettings.scenes = list.ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("СЦЕНЫ СОБРАНЫ");
    }

    static EditorBuildSettingsScene Entry(string path) => new EditorBuildSettingsScene(path, true);

    // ---------- общие объекты ----------

    static GameObject Group(string name, Vector3 at = default)
    {
        var go = new GameObject(name);
        go.transform.position = at;
        return go;
    }

    static GameObject Text(string content, Vector3 at, string hex)
    {
        var go = Group("Label", at);
        var text = go.AddComponent<TextMesh>();
        var font = Resources.Load<Font>("Fonts/OldStandard-Regular");
        if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.font = font;
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        text.text = content;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.characterSize = 0.08f;
        text.fontSize = 48;
        text.color = Hex(hex);
        return go;
    }

    static T When<T>(T target, string show = "", string hide = "") where T : Object
    {
        var go = target as GameObject;
        var s = go.AddComponent<FlagSwitch>();
        s.showWhen = show;
        s.hideWhen = hide;
        return target;
    }

    static Interactable Use(GameObject go, Kind kind, string title, string prompt, string text = "", string item = "", string flag = "",
        string[] requires = null, string locked = "", string target = "", string echo = "")
    {
        var it = go.AddComponent<Interactable>();
        it.kind = kind;
        it.title = title;
        it.prompt = prompt;
        it.text = text;
        it.item = item;
        it.flag = flag;
        it.requires = requires ?? new string[0];
        it.lockedText = locked;
        it.target = target;
        it.echoId = echo;
        return it;
    }

    static string[] Need(params string[] flags) => flags;

    static void Spawn(Vector3 at) => Group("SpawnPoint", at);

    static void Enemy(string type, string id, Vector3 at, string show = "")
    {
        var go = Group("Enemy " + id, at);
        var spawn = go.AddComponent<EnemySpawn>();
        spawn.type = type;
        spawn.id = id;
        if (show != "") When(go, show);
    }

    static void Sky(string background, string ambient, float fog, float sun = 0.35f)
    {
        var base_ = Hex(ambient);
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = base_ * 1.15f;
        RenderSettings.ambientEquatorColor = base_;
        RenderSettings.ambientGroundColor = base_ * 0.62f;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = Reflection();
        RenderSettings.reflectionIntensity = 0.75f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Hex(background);
        RenderSettings.fogDensity = fog;
        if (sun < 0.3f) return; // под крышей луна ничего не освещает, а тени от неё стоят кадров
        var go = Group("Moonlight");
        go.transform.rotation = Quaternion.Euler(55, -30, 0);
        var light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = Hex("8FA6C8");
        light.intensity = sun;
        light.shadows = LightShadows.Soft;
    }

    static void NewRoom()
    {
        Shapes.ClearCache();
        MakeMaterials();
        dice = new System.Random(13); // одинаковая расстановка при каждой сборке
    }

    static void Scene(string name, System.Action fill)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        NewRoom();
        fill();
        if (name == "Clockmaker" || name == "Asylum" || name == "Cathedral") Navigation(name);
        Optimise();
        EditorSceneManager.SaveScene(scene, $"{Scenes}/{name}.unity");
    }

    static void Navigation(string name)
    {
        var surface = Group("NavMesh").AddComponent<NavMeshSurface>();
        surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
        Physics.SyncTransforms();
        surface.BuildNavMesh();
        var path = $"Assets/World/NavMesh/{name}.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(surface.navMeshData, path);
    }

    // Мелочь не отбрасывает тени, а неподвижная геометрия объединяется статическим батчингом.
    static void Optimise()
    {
        foreach (var view in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (view.GetComponent<TextMesh>()) continue;
            var size = view.bounds.size;
            if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < 0.4f) view.shadowCastingMode = ShadowCastingMode.Off;
            if (!Moves(view.transform)) GameObjectUtility.SetStaticEditorFlags(view.gameObject, StaticEditorFlags.BatchingStatic);
        }
    }

    static bool Moves(Transform t)
    {
        for (; t; t = t.parent)
            if (t.GetComponent<Spinner>() || t.GetComponent<Sway>() || t.GetComponent<ClockHands>() || t.GetComponent<Anomaly>() || t.GetComponent<Shimmer>()
                || t.GetComponent<global::Glint>() || t.GetComponent<Flicker>() || t.GetComponent<Scroll>() || t.GetComponent<Trap>() || t.GetComponent<TimeMechanism>())
                return true;
        return false;
    }

    static void MainScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = Group("Main");
        go.AddComponent<Main>();
        go.AddComponent<GameUI>();
        go.AddComponent<Sounds>();
        go.AddComponent<Atmosphere>();
        EditorSceneManager.SaveScene(scene, $"{Scenes}/Main.unity");
    }

    // Баланс редактируется в Inspector, поэтому существующий файл не перезаписываем.
    public static void GameplayAssets()
    {
        Directory.CreateDirectory(GameplayResources);
        Directory.CreateDirectory(Materials);
        AssetDatabase.Refresh();
        var config = $"{GameplayResources}/GameplayConfig.asset";
        if (AssetDatabase.LoadAssetAtPath<GameplayConfig>(config) == null)
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<GameplayConfig>(), config);
        var balance = AssetDatabase.LoadAssetAtPath<GameplayConfig>(config);
        Link(ref balance.revolverModel, "Weapons/Vanderbilt/Vanderbilt_M1879.fbx");
        Link(ref balance.ammoNormal, "Weapons/Vanderbilt/Ammo_Normal.fbx");
        Link(ref balance.ammoTemporal, "Weapons/Vanderbilt/Ammo_Temporal.prefab");
        Link(ref balance.ammoEcho, "Weapons/Vanderbilt/Ammo_Echo.prefab");
        Link(ref balance.heroModel, "Characters/Reginald/Reginald.prefab");
        Link(ref balance.bossModel, "Characters/Bosses/FirstArtur.fbx");
        Link(ref balance.clockworkModel, "Characters/Enemies/Clockwork.fbx");
        Link(ref balance.facelessModel, "Characters/Enemies/Faceless.fbx");
        Link(ref balance.forgottenModel, "Characters/Enemies/Forgotten.fbx");
        Link(ref balance.timeEaterModel, "Characters/Enemies/TimeEater.fbx");
        Link(ref balance.anchorModel, "Props/TimeAnchor.fbx");
        EditorUtility.SetDirty(balance);
        AssetDatabase.SaveAssets();
        var path = $"{GameplayResources}/FxGhost.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) == null)
        {
            Transparent("Ghost", "Universal Render Pipeline/Unlit", new Color(0.45f, 0.78f, 0.95f, 0.34f));
            AssetDatabase.CopyAsset($"{Materials}/Ghost.mat", path);
        }
    }

    // Назначенную вручную модель не перезаписываем.
    static void Link(ref GameObject slot, string path)
    {
        if (slot == null) slot = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/" + path);
        if (slot == null) Debug.LogError("Нет модели Assets/Art/" + path);
    }

    // ---------- локации ----------

    static void Office()
    {
        Sky("131A24", "5A4F52", 0.012f, 0.25f);
        Environment("Office", default, "PocketWatch", "RevolverCase");
        Box("Ceiling", new Vector3(0, 4.85f, 4), new Vector3(11, 0.3f, 9), plasterDark);
        Spawn(new Vector3(-2.2f, 0.05f, 1.2f));
        // Свет: настольная лампа, общий тёплый под потолком, холодная луна из окна.
        Glow(new Vector3(-0.6f, 1.75f, 3.3f), "FFB86A", 6, 1.6f);
        Glow(new Vector3(-1, 3.7f, 3.4f), "FFC98A", 12, 1.7f, true);
        Glow(new Vector3(3.4f, 2.8f, 7), "8FB0E0", 6, 1.5f);
        Glow(new Vector3(-3.6f, 2.8f, 6.6f), "FFA95C", 4.5f, 1.2f);
        Fog(new Vector3(0, 0.4f, 4), new Vector3(8, 0.4f, 6), 4);
        var room = Group("Room tone", new Vector3(0, 2, 6)).AddComponent<Emitter>();
        room.kind = "wind";
        room.volume = 0.22f;
        room.range = 14;

        const string letter = "«Не пытайся найти убийцу.\nПопытайся вспомнить, почему ты им стал.\nУ тебя осталось меньше времени, чем ты думаешь».\n\nАртур замечает: письмо написано его собственным почерком.";
        var desk = Thing("Письмо", new Vector3(-0.6f, 0.82f, 3.02f), new Vector3(0.4f, 0.05f, 0.5f), Sheet("letter", "E8E0CC", 0.3f, 0.42f, true), 0);
        Use(desk, Kind.Inspect, "Письмо", "Прочитать письмо", letter, "doc_letter", "desk_examined");
        When(desk, "", "looped");
        var again = Thing("Письмо после петли", new Vector3(-0.6f, 0.82f, 3.02f), new Vector3(0.4f, 0.05f, 0.5f), Sheet("letter", "E8E0CC", 0.3f, 0.42f, true), 0);
        Use(again, Kind.Inspect, "Письмо", "Прочитать письмо", letter + "\n\nНиже новая строка: «Ты обещал, что больше не будешь этого делать».", "doc_letter", "desk_examined");
        When(again, "looped");

        var watch = Thing("Часы", new Vector3(0.15f, 0.82f, 3.0f), new Vector3(0.3f, 0.08f, 0.34f), PocketWatch, 0);
        Use(watch, Kind.Inspect, "Карманные часы", "Взять карманные часы", "Крышка тёплая, будто часы только что держали. Стрелка вздрагивает.", "pocket_watch", "watch_taken");
        var gun = Thing("Револьвер", new Vector3(1.15f, 0.82f, 3.1f), new Vector3(0.48f, 0.12f, 0.3f), RevolverOnCloth, 0);
        Use(gun, Kind.Inspect, "Револьвер", "Взять револьвер", "Шесть камор. Из одной пахнет свежим порохом.", "revolver", "revolver_taken");
        var photo = Thing("Фото девочки", new Vector3(-3.6f, 0, 0.9f), new Vector3(0.3f, 0.38f, 0.16f), Portrait("portrait_b", 0.24f, 0.32f));
        Use(photo, Kind.Inspect, "Фотография", "Рассмотреть фотографию", "Девочка лет семи. Имя на обороте стёрто, но пальцы сами ищут это место.");
        var news = Thing("Газета", new Vector3(2.9f, 0, 1.2f), new Vector3(0.42f, 0.05f, 0.52f), Sheet("newspaper", "D8D0BC", 0.38f, 0.48f));
        Use(news, Kind.Inspect, "Газета", "Прочитать газету", "«ЕЩЁ ТРОЕ ИСЧЕЗЛИ В УАЙТЧЕПЕЛЕ». Внизу мелко: «Ремонт времени не входит в гарантию».");

        var burnt = Thing("Обгоревший документ", new Vector3(-3.4f, 0, 4.3f), new Vector3(0.45f, 0.06f, 0.55f), Charred);
        Use(burnt, Kind.Echo, "Эхо: целый документ", "Увидеть эхо", "Пепел поднимается и складывается в лист. На нём адрес: переулок у часовой мастерской.",
            "doc_address", "burnt_doc_restored", Need("watch_taken"), "Без часов это просто пепел. Возьмите карманные часы.", echo: "burnt");
        var sheet = Group("Призрачный лист", new Vector3(-3.4f, 1.9f, 4.3f));
        Quad(sheet.transform, Vector3.zero, 0.62f, 0.86f, Overlay("GhostSheet", "letter", new Color(0.55f, 0.85f, 1f, 0.65f), false), Rot(0, 140, 0));
        Point(sheet.transform, new Vector3(0.2f, 0, -0.25f), "6FC4EA", 3.5f, 1.1f).gameObject.AddComponent<Shimmer>();
        When(sheet, "seen_burnt");

        // Доска уже есть в модели: поверх неё только область взаимодействия.
        var board = Group("Доска", new Vector3(-3.05f, 0, 7.85f));
        Solid(Node("Cork", new Vector3(-3.05f, 2.2f, 7.84f), 0, board.transform), Vector3.zero, new Vector3(3f, 1.9f, 0.2f));
        Use(board, Kind.Board, "Доска расследования", "Открыть доску расследования");

        var table = Thing("Стол улучшений", new Vector3(-3.7f, 0, 5.9f), new Vector3(0.52f, 0.2f, 0.46f), Workings);
        Use(table, Kind.Upgrades, "Механизм часов", "Улучшить временные способности");
        Anchor(new Vector3(3.2f, 0, 6.6f));

        var second = Paper("Второе письмо", new Vector3(3.2f, 0, 2.5f));
        Use(second, Kind.Inspect, "Новое письмо", "Прочитать новое письмо", "«Некоторые вещи нельзя вернуть. Но вы продолжаете пытаться».\n\nАдрес: заброшенная лечебница за мастерской. Дверь теперь на улице, справа.", "doc_second_letter", "second_letter_read");
        When(second, "clockmaker_memory_found");

        var door = Door("Дверь на улицу", new Vector3(5, 0, 4), true);
        Use(door, Kind.Door, "Дверь на улицу", "Открыть дверь", target: "London", requires: Need("burnt_doc_restored", "revolver_taken"),
            locked: "Сначала разберитесь, что здесь произошло: письмо, часы, револьвер и обгоревший документ в углу.");
    }

    static void London()
    {
        Sky("1B2634", "4A5A70", 0.02f, 0.6f);
        Environment("London", new Vector3(0, 0, -5), "Rain");
        Fence(new Vector3(0, 3, -5.2f), new Vector3(16, 6, 0.4f));
        Fence(new Vector3(0, 3, 40.4f), new Vector3(16, 6, 0.4f));
        foreach (var s in new[] { -1, 1 }) Fence(new Vector3(s * 7.4f, 3, 17.7f), new Vector3(0.4f, 6, 46));
        Spawn(new Vector3(0, 0.2f, -2f));
        foreach (var (x, z) in new[] { (-4.5f, 5.7f), (4.5f, 11.7f), (-4.5f, 18.7f), (4.5f, 18.7f), (-4.5f, 32.7f), (4.5f, 29f) })
            Glow(new Vector3(x, 4.2f, z), "FFC46B", 12, 2.6f, z == 18.7f);
        Rain(new Vector3(0, 11, 16), new Vector3(14, 1, 42));
        Fog(new Vector3(0, 0.9f, 16), new Vector3(13, 0.8f, 40), 22);
        foreach (var z in new[] { 2f, 22f })
        {
            var rain = Group("Rain sound", new Vector3(0, 2, z)).AddComponent<Emitter>();
            rain.kind = "rain";
            rain.volume = 0.5f;
            rain.range = 18;
        }

        var back = Door("Дверь кабинета", new Vector3(6.45f, 0.15f, -2), true);
        Use(back, Kind.Door, "Кабинет", "Вернуться в кабинет", target: "Office");

        var body = Group("Тело", new Vector3(-3.0f, 0, 8));
        Solid(Node("Coat", new Vector3(-3.0f, 0.2f, 8), 0, body.transform), Vector3.zero, new Vector3(1.8f, 0.35f, 0.7f));
        var lying = Node("Fallen", new Vector3(-2.2f, 0.17f, 8), 0, body.transform);
        lying.rotation = Quaternion.Euler(0, 0, 90);
        var dead = Dressed("2E2A28", "262220", false);
        Figure.Torso(lying, dead);
        Figure.Head(lying, dead);
        foreach (var s in new[] { -1, 1 })
        {
            var hip = Node("Hip", Vector3.zero, 0, lying);
            hip.localPosition = new Vector3(s * 0.12f, 0.8f, 0);
            hip.localRotation = Rot(0, 0, s * 9);
            Figure.Leg(hip, dead);
            var shoulder = Node("Shoulder", Vector3.zero, 0, lying);
            shoulder.localPosition = new Vector3(s * 0.32f, 1.36f, 0);
            shoulder.localRotation = Rot(0, 0, s > 0 ? 14 : -62);
            Figure.Arm(shoulder, dead);
        }
        L(Node("Hat", new Vector3(-4.0f, 0.1f, 8.6f), 0, body.transform), Vector3.zero, soot, 18, P(0.22f, 0), P(0.22f, 0.015f), P(0.12f, 0.02f), P(0.115f, 0.2f), P(0, 0.21f));
        Quad(body.transform, Vector3.zero, 0.5f, 0.64f, Picture("StreetNews", "newspaper", "CFC8B4", 0.4f, 0.12f), Rot(-90, 24, 0)).transform.position = new Vector3(-2.55f, 0.42f, 8.15f);
        Glint(body.transform, new Vector3(-2.55f, 0.85f, 8.15f));
        Use(body, Kind.Inspect, "Убийство, которого ещё не было", "Осмотреть тело", "Человек мёртв уже несколько часов. Рядом газета с ЗАВТРАШНЕЙ датой:\n«Исчез детектив Артур Блэквуд».", "doc_newspaper", "body_found");

        var hale = Constable("Констебль", new Vector3(3.4f, 0, 12));
        Use(hale, Kind.Inspect, "Констебль Эдвард Хейл", "Поговорить с констеблем", "«Я дежурил на перекрёстке. Никто не заходил в мастерскую после одиннадцати».", "testimony_constable", "constable_testimony");
        When(hale, "body_found", "alibi_solved");
        var confession = Constable("Констебль (признание)", new Vector3(3.4f, 0, 12));
        Use(confession, Kind.Inspect, "Констебль Эдвард Хейл", "Поговорить с констеблем", "«Ладно. Я стоял у самой мастерской. Видел такое, что не станешь докладывать. Тот человек… у него было ваше лицо. Возьмите ключ».");
        When(confession, "alibi_solved");
        var eleanor = Person("Элеонора", new Vector3(-3.4f, 0, 16), 100, body => Human(body, "Eleanor"));
        Use(eleanor, Kind.Inspect, "Элеонора", "Поговорить со свидетельницей", "«Я видела человека в длинном пальто. Он вошёл туда без четверти двенадцать. Кажется, он был похож на вас».", "testimony_eleanor", "eleanor_testimony");
        When(eleanor, "body_found");

        var spot = Group("Эхо переулка", new Vector3(3, 0, 24));
        var mark = Node("Mark", new Vector3(3, 0.02f, 24), 0, spot.transform);
        L(mark, Vector3.up * 0.1f, blue, 32, P(0.56f, 0), P(0.56f, 0.015f), P(0.6f, 0.015f), P(0.6f, 0));
        L(mark, Vector3.zero, blue, 24, P(0.3f, 0), P(0.3f, 0.012f), P(0.325f, 0.012f), P(0.325f, 0));
        var hours = Node("Hours", mark.position, 0, mark);
        for (var i = 0; i < 12; i++) B(hours, Rot(0, i * 30, 0) * new Vector3(0, 0.012f, 0.45f), new Vector3(0.022f, 0.008f, 0.11f), blue, Rot(0, i * 30, 0), 0);
        hours.gameObject.AddComponent<Spinner>().speed = new Vector3(0, -14, 0);
        Point(mark, new Vector3(0, 0.5f, 0), "62C8F0", 3.5f, 1.2f).gameObject.AddComponent<Flicker>().speed = 2f;
        Particles("Echo motes", new Vector3(3, 0.6f, 24), new Vector3(0.9f, 1f, 0.9f), 24, 3f, 0.02f, 0.045f, new Vector3(0, 0.2f, 0), spark).transform.SetParent(spot.transform, true);
        var area = spot.AddComponent<BoxCollider>();
        area.center = new Vector3(0, 0.6f, 0);
        area.size = new Vector3(1, 1.2f, 1);
        area.isTrigger = true;
        Use(spot, Kind.Echo, "Эхо 23:45", "Увидеть эхо", "Дождь замирает. Две фигуры у двери мастерской: человек в длинном пальто и констебль.\nНа часах 23:45. Констебль не на перекрёстке.",
            "echo_alley", "alley_echo_seen", Need("constable_testimony", "eleanor_testimony"), "Часы дрожат, но не знают, что искать. Сначала выслушайте обоих свидетелей.", echo: "alley");
        Echoes("Фигуры 23:45", new Vector3(1.4f, 0, 31), "seen_alley", "23:45");

        Anchor(new Vector3(-3.3f, 0, 27));
        var workshop = Door("Дверь мастерской", new Vector3(-6.68f, 0.15f, 31), true);
        Use(workshop, Kind.Door, "Мастерская часовщика", "Открыть дверь мастерской", target: "Clockmaker", requires: Need("alibi_solved"),
            locked: "Дверь заперта. Констебль что-то скрывает: сопоставьте улики на доске расследования в кабинете.");
        var asylum = Door("Дверь лечебницы", new Vector3(6.45f, 0.15f, 5), true);
        Use(asylum, Kind.Door, "Заброшенная лечебница", "Войти в лечебницу", target: "Asylum", requires: Need("second_letter_read", "upgrades_seen"),
            locked: "Заколочено. Вы ещё не знаете, зачем сюда идти. Загляните в кабинет: стол улучшений и новое письмо.");
    }

    static void Rain(Vector3 at, Vector3 area)
    {
        var go = Group("Rain", at);
        var rain = go.AddComponent<ParticleSystem>();
        var main = rain.main;
        main.startSpeed = 0;
        main.startLifetime = 0.8f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.016f, 0.028f);
        main.maxParticles = 1800;
        main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = rain.emission;
        emission.rateOverTime = 1000;
        var shape = rain.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = area;
        var velocity = rain.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.y = -14f;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 14;
        renderer.sharedMaterial = rainMat;
    }

    static void Clockmaker()
    {
        Sky("17130F", "63503F", 0.019f, 0.2f);
        Hall(0, 52, 6, boards, brick, 4.5f);
        var workshopHall = Environment("Workshop", new Vector3(0, 0, 52), "Rain");
        Hole(workshopHall, "Walls", new Bounds(new Vector3(0, 1.75f, 51.6f), new Vector3(3.2f, 3.5f, 1.4f)));
        foreach (var (x, y, z) in new[] { (-4f, 4f, 56f), (4f, 4f, 62f), (-3f, 5f, 69f) }) Glow(new Vector3(x, y, z), "FFB45E", 13, 2.1f, z == 62);
        Glow(new Vector3(0, 6, 73), "9FC0F0", 16, 2.6f);
        Cross(0, 6, brick, 4.5f);
        Spawn(new Vector3(0, 0.05f, 2));
        foreach (var z in new[] { 5, 12, 21, 31, 38, 47 })
        {
            Lamp(new Vector3(z % 2 == 0 ? -4 : 4, 3.4f, z), "FFB45E", 11, 2f, shadows: z == 12 || z == 47);
            Gear(new Vector3(z % 2 == 0 ? 5.82f : -5.82f, 2.6f, z + 2), 2.2f, z % 2 == 0 ? 25 : -40);
            Gear(new Vector3(z % 2 == 0 ? 5.9f : -5.9f, 3.55f, z + 3.35f), 0.95f, z % 2 == 0 ? -58 : 92);
        }
        // Часы часовщика: одни идут, другие встали.
        var i = 0;
        foreach (var z in new[] { 2.5f, 7.6f, 12.4f, 30.4f, 40.2f, 44.6f, 49.8f })
        {
            var s = i % 2 == 0 ? -1 : 1;
            WallClock(new Vector3(s * 6, 2.35f + i % 3 * 0.35f, z), new Vector3(-s, 0, 0), 0.2f + i % 3 * 0.06f, i % 4 == 3, i % 5 == 1);
            i++;
        }
        Workbench(new Vector3(5.55f, 0, 6.2f), -90);
        Chair(new Vector3(4.7f, 0, 6.5f), 118);
        Workbench(new Vector3(-5.55f, 0, 10.4f), 90);
        Bookshelf(new Vector3(5.68f, 0, 11.4f), -90, 1.8f, 2.4f);
        Workbench(new Vector3(-5.55f, 0, 47.8f), 90);
        Chair(new Vector3(-4.6f, 0, 48.6f), 40, true);
        Workbench(new Vector3(5.55f, 0, 45.4f), -90);
        Crate(new Vector3(-5.5f, 0, 1.2f), 0.7f, 6);
        Crate(new Vector3(5.45f, 0, 29.2f), 0.8f, -9);
        Barrel(new Vector3(-5.55f, 0, 40.8f));
        Loose(new Vector3(-3.9f, 0, 47.4f), 1.4f, 14);
        Loose(new Vector3(4, 0, 8), 1.3f, 9);
        foreach (var z in new[] { 9f, 36f, 58f }) Fog(new Vector3(0, 0.35f, z), new Vector3(10, 0.3f, 8), 5);
        foreach (var z in new[] { 21f, 44f, 66f })
        {
            var works = Group("Works", new Vector3(0, 3, z)).AddComponent<Emitter>();
            works.kind = "gears";
            works.volume = 0.3f;
            works.range = 13;
        }
        var exit = Door("Выход", new Vector3(0, 0, 0.2f));
        Use(exit, Kind.Door, "Улица", "Выйти на улицу", target: "London");

        // Комната 1: первый бой.
        Anchor(new Vector3(-4.5f, 0, 3));
        Enemy("faceless", "faceless_1", new Vector3(0, 0, 10));
        Cross(14, 6, brick, 4.5f);
        Gate(14, "faceless_defeated", "Решётка 1");

        // Комната 2: механизм.
        Anchor(new Vector3(4.5f, 0, 15.8f));
        var machine = Group("Механизм");
        var entry = Group("Entry", new Vector3(0, 0.05f, 15.2f));
        entry.transform.SetParent(machine.transform);
        var script = machine.AddComponent<TimeMechanism>();
        var pistons = new List<Transform>();
        for (var p = 0; p < 5; p++)
        {
            var at = new Vector3(0, 1.5f, 19 + p * 1.3f);
            var piston = Decor("Piston", at, new Vector3(2.4f, 3f, 0.4f), iron, machine.transform);
            foreach (var y in new[] { -1.3f, 0f, 1.3f }) Decor("Band", at + new Vector3(0, y, 0), new Vector3(2.5f, 0.18f, 0.52f), brass, piston.transform);
            foreach (var x in new[] { -1.14f, 1.14f }) Decor("Edge", at + new Vector3(x, 0, 0), new Vector3(0.14f, 3.04f, 0.5f), brass, piston.transform);
            foreach (var x in new[] { -0.8f, 0f, 0.8f })
            foreach (var y in new[] { -0.65f, 0.65f }) Decor("Rivet", at + new Vector3(x, y, 0), new Vector3(0.11f, 0.11f, 0.56f), brass, piston.transform);
            pistons.Add(piston.transform);
            Decor("Rail", new Vector3(0, 3.12f, 19 + p * 1.3f), new Vector3(12, 0.14f, 0.14f), iron);
            Decor("Track", new Vector3(0, 0.008f, 19 + p * 1.3f), new Vector3(12, 0.016f, 0.2f), iron);
        }
        script.pistons = pistons.ToArray();
        script.entry = entry.transform;
        script.zoneStart = 18.3f;
        script.zoneEnd = 25.1f;
        script.reach = 4.6f;
        Decor("Danger line", new Vector3(0, 0.012f, 18.3f), new Vector3(12, 0.024f, 0.2f), wine);
        Cross(28, 6, brick, 4.5f);

        // Комната 3: броня.
        Anchor(new Vector3(-4.5f, 0, 30));
        Plate(new Vector3(3, 1.2f, 35), new Vector3(2.5f, 2.4f, 0.4f));
        Plate(new Vector3(-5.9f, 1.6f, 36), new Vector3(0.2f, 2.4f, 6f));
        Plate(new Vector3(5.9f, 1.6f, 36), new Vector3(0.2f, 2.4f, 6f));
        Enemy("clockwork", "clockwork_1", new Vector3(0, 0, 37));
        Cross(42, 6, brick, 4.5f);
        Gate(42, "armored_defeated", "Решётка 2");

        // Комната 4: часовой замок.
        var hint = Paper("Записка", new Vector3(-4, 0, 45));
        Use(hint, Kind.Inspect, "Записка часовщика", "Прочитать записку", "«Дверь помнит минуту, когда она родилась: без четверти двенадцать».", "doc_clock_hint", "clock_hint_read");
        var locker = Thing("Замок", new Vector3(3, 0, 50), new Vector3(0.5f, 0.52f, 0.2f), ClockCase, 1.1f);
        Use(locker, Kind.ClockLock, "Часовой замок", "Выставить стрелки", flag: "clock_puzzle_solved");
        Cross(52, 6, brick, 4.5f);
        Gate(52, "clock_puzzle_solved", "Решётка 3");

        // Финальная комната.
        var memory = Thing("Воспоминание часовщика", new Vector3(-3, 0, 57), Vector3.one * 0.38f, Shard("5CAFCF"));
        Use(memory, Kind.Memory, "Воспоминание часовщика", "Коснуться воспоминания", item: "memory_clockmaker", flag: "clockmaker_memory_found");
        When(memory, "", "clockmaker_memory_found");
        Echoes("Заказчик", new Vector3(-3.5f, 0, 60), "clockmaker_memory_found", "Заказ: вернуть прошлое");
        var order = Paper("Заказ", new Vector3(3, 0, 57));
        Use(order, Kind.Inspect, "Заказ на механизм", "Забрать заказ", "Заказ на механизм возвращения прошлого. Подпись заказчика: А. Б.", "doc_commission", "commission_read");
        Anomaly(new Vector3(-3.4f, 2.9f, 61.5f), 1.1f, "5CAFCF", true);
        var home = Door("Выход в кабинет", new Vector3(0, 0, 75.7f));
        Use(home, Kind.Door, "Часы тянут назад", "Вернуться в кабинет", target: "Office", requires: Need("clockmaker_memory_found", "commission_read"),
            locked: "Часы не отпускают: в этой комнате остались воспоминание и заказ часовщика.");
    }

    static void Asylum()
    {
        Sky("101A1C", "506468", 0.018f, 0.25f);
        var ward = Environment("Asylum", default, "Puddles", "Papers");
        // Провал под мостом: из пола вырезана полоса, а всё стоявшее над ней убрано.
        foreach (Transform part in ward)
        {
            var views = part.GetComponentsInChildren<Renderer>();
            if (views.Length == 0) continue;
            var b = views[0].bounds;
            foreach (var view in views) b.Encapsulate(view.bounds);
            if (b.size.z < 4 && b.center.z > 11.2f && b.center.z < 18.8f && b.min.y < 1f) part.gameObject.SetActive(false);
        }
        Hole(ward, "Floor", new Bounds(new Vector3(0, -0.5f, 15), new Vector3(17, 2, 6)));
        foreach (var s in new[] { -1, 1 }) Box("Pit wall", new Vector3(s * 7.7f, -2.2f, 15), new Vector3(0.4f, 4, 6), plasterDark);
        foreach (var z in new[] { 11.8f, 18.2f }) Box("Pit edge", new Vector3(0, -2.2f, z), new Vector3(15.4f, 4, 0.4f), plasterDark);
        Spawn(new Vector3(0, 0.05f, 2));
        foreach (var z in new[] { 4, 10, 21, 27, 36 }) Glow(new Vector3(z % 2 == 0 ? -3 : 3, 3.4f, z), "9FD8C8", 11, 1.9f, z == 10 || z == 36);
        Glow(new Vector3(0, 9, 22), "B8D0F0", 18, 1.6f);
        Drip(new Vector3(-2.2f, 3.9f, 7.5f));
        Drip(new Vector3(2f, 3.9f, 24.5f));
        Fog(new Vector3(0, -1.6f, 15), new Vector3(13, 1.5f, 5), 10);
        foreach (var z in new[] { 8f, 27f, 36f }) Fog(new Vector3(0, 0.3f, z), new Vector3(12, 0.3f, 7), 4);
        var draft = Group("Draft", new Vector3(0, 0, 15)).AddComponent<Emitter>();
        draft.kind = "wind";
        draft.volume = 0.5f;
        draft.range = 20;

        var exit = Door("Выход", new Vector3(0, 0, 0.2f));
        Use(exit, Kind.Door, "Улица", "Выйти на улицу", target: "London");
        Anchor(new Vector3(-3.9f, 0, 5.6f), "asylum_anchor");

        // Разрушенный мост через провал.
        var bridge = Box("Мост", new Vector3(0, -0.25f, 15), new Vector3(3.2f, 0.5f, 6.1f), boards);
        BridgeDetails(bridge.transform, 15);
        var debris = Group("Обломки");
        for (var i = 0; i < 5; i++)
        {
            var plank = Decor("Plank", new Vector3(-1.5f + i * 0.7f, -3 - i % 3, 13 + i), new Vector3(1.4f, 0.12f, 0.32f), boards, debris.transform);
            plank.transform.rotation = Quaternion.Euler(i * 23, i * 41, i * 17);
        }
        foreach (var z in new[] { 12.1f, 17.9f })
        for (var i = -3; i <= 3; i++)
            Decor("Stub", new Vector3(i * 0.42f, -0.32f - Mathf.Abs(i % 2) * 0.08f, z + (z < 15 ? Roll(0, 0.35f) : -Roll(0, 0.35f))), new Vector3(0.26f, 0.14f, 0.55f), boards, debris.transform);
        Anomaly(new Vector3(0, 1.4f, 15), 1.5f, "8966B5", true);
        var lever = Thing("Опора моста", new Vector3(2.8f, 0, 11), new Vector3(0.5f, 0.3f, 0.34f), Support);
        var restorable = lever.AddComponent<TemporalObject>();
        restorable.restored = bridge;
        restorable.broken = debris;
        Use(lever, Kind.Restore, "Восстановление прошлого", "Восстановить прошлое", "Доски взлетают из темноты и встают на свои места. Мост снова цел.",
            flag: "bridge_restored", locked: "Часы не знают этого мгновения. Активируйте временной якорь в этой комнате.");

        // Комната 2.
        Enemy("forgotten", "forgotten_1", new Vector3(0, 0, 25.5f));
        var lullaby = Thing("Колыбельная", new Vector3(-3.8f, 0, 27.2f), Vector3.one * 0.38f, Shard("8966B5"));
        Use(lullaby, Kind.Inspect, "Редкое воспоминание", "Взять воспоминание", "Кто-то поёт ребёнку. Это воспоминание плотнее прочих: им можно вытащить человека из временной петли.", "memory_lullaby", "lullaby_found");
        When(lullaby, "", "lullaby_found");
        var record = Thing("История болезни", new Vector3(3.8f, 0, 28), new Vector3(0.38f, 0.07f, 0.48f), Dossier(linen, false));
        Use(record, Kind.Inspect, "История болезни", "Прочитать", "«Пациент повторяет последние 40 секунд. Приёмные часы: вчера».");
        Cross(30, 7, plaster);
        Anchor(new Vector3(4.5f, 0, 31.6f));
        Enemy("time_eater", "time_eater_1", new Vector3(2.5f, 0, 37), "witness_resolved");

        // Комната свидетеля.
        var witness = Witness("Свидетель", new Vector3(-3.5f, 0, 35), 110, true);
        Use(witness, Kind.Witness, "Человек в петле", "Поговорить со свидетелем", "«Не открывайте… не открывайте… не открывайте…» Он повторяет последние секунды своей жизни.",
            requires: Need("lullaby_found"), locked: "Он не видит вас. Нужно воспоминание плотнее обычного: поищите в соседней палате.");
        When(witness, "", "witness_saved,witness_lost");
        When(Anomaly(new Vector3(-3.5f, 1.3f, 35), 0.8f, "5CAFCF"), "", "witness_saved,witness_lost");
        var free = Witness("Свободный свидетель", new Vector3(-3.5f, 0, 35), 100, false);
        Use(free, Kind.Inspect, "Свидетель", "Поговорить", "«Он хотел вернуть дочь. Сначала исчезали минуты. Потом целые дни. Потом люди. Он не остановился».");
        When(free, "witness_saved");
        var archive = Door("Дверь архива", new Vector3(0, 0, 39.6f));
        Use(archive, Kind.Door, "Архив разрушенных линий", "Войти в архив", target: "Archive", requires: Need("witness_resolved"),
            locked: "За дверью ваш собственный голос: «Сначала реши, что будет с ним».");
    }

    static void BridgeDetails(Transform bridge, float z)
    {
        foreach (var s in new[] { -1, 1 })
        {
            Decor("Beam", new Vector3(s * 1.45f, -0.56f, z), new Vector3(0.24f, 0.2f, 6.1f), darkwood, bridge);
            Decor("Handrail", new Vector3(s * 1.55f, 0.86f, z), new Vector3(0.09f, 0.09f, 6.1f), darkwood, bridge);
            for (var d = -2.9f; d <= 2.91f; d += 1.45f) Decor("Post", new Vector3(s * 1.55f, 0.43f, z + d), new Vector3(0.12f, 0.86f, 0.12f), darkwood, bridge);
        }
        for (var d = -2.8f; d <= 2.81f; d += 0.4f) Decor("Board", new Vector3(0, 0.006f, z + d), new Vector3(3.1f, 0.012f, 0.34f), wood, bridge);
    }

    static void Archive()
    {
        Sky("16101F", "5E5476", 0.022f, 0.2f);
        Environment("Archive");
        Spawn(new Vector3(0, 0.05f, 2));
        foreach (var z in new[] { 4, 10, 16 }) Glow(new Vector3(0, 3.0f, z), "B9A0E8", 12, 2f, z == 10);
        Glow(new Vector3(0, 2f, 21), "7FD0F0", 7, 1.8f);
        Fog(new Vector3(0, 0.3f, 10), new Vector3(10, 0.3f, 17), 9);
        var clock = Group("Ticking", new Vector3(0, 3, 12)).AddComponent<Emitter>();
        clock.volume = 0.3f;
        clock.range = 14;
        var exit = Door("Назад", new Vector3(0, 0, 0.2f));
        Use(exit, Kind.Door, "Лечебница", "Вернуться в лечебницу", target: "Asylum");
        Anchor(new Vector3(3.8f, 0, 3));

        var medical = Thing("Медицинская карта", new Vector3(-3.5f, 0, 6), new Vector3(0.38f, 0.07f, 0.48f), Dossier(linen, false));
        Use(medical, Kind.Inspect, "Медицинская карта", "Прочитать карту", "Пациент: Артур Блэквуд. Дат смерти несколько, и все разные.", "doc_medical", "medical_read");
        var photo = Thing("Фотография Эмили", new Vector3(3.5f, 0, 8), new Vector3(0.36f, 0.46f, 0.16f), Portrait("portrait_b", 0.3f, 0.4f));
        Use(photo, Kind.Inspect, "Фотография", "Взять фотографию", "Та самая девочка. «Эмили Блэквуд». Дата смерти зачёркнута и написана снова.", "photo_emily", "emily_photo_found");
        var emily = Thing("Смех Эмили", new Vector3(-3.5f, 0, 11), Vector3.one * 0.36f, Shard("5CAFCF"));
        Use(emily, Kind.Memory, "Смех Эмили", "Коснуться воспоминания", item: "memory_emily", flag: "emily_memory_found");
        When(emily, "", "emily_memory_found");
        var journal = Thing("Журнал опытов", new Vector3(3.5f, 0, 15), new Vector3(0.38f, 0.07f, 0.48f), Dossier(books1, true));
        Use(journal, Kind.Inspect, "Журнал опытов", "Прочитать журнал", "«Я проходил этот путь уже много раз. Часы передают следующему то, что я успел узнать. Каждая попытка вернуть её стирает чужую линию».", "doc_experiments", "experiments_read");
        var letters = Paper("Письма", new Vector3(-3.5f, 0, 15));
        Use(letters, Kind.Inspect, "Письма самому себе", "Прочитать письма", "Десятки писем одним почерком. «Монстры — это то, что осталось от них. Ты усиливаешься их воспоминаниями».");
        var board = Thing("Доска архива", new Vector3(-2.5f, 0, 18), new Vector3(0.6f, 0.6f, 0.08f), Pinned);
        Use(board, Kind.Board, "Доска расследования", "Открыть доску расследования");

        var cathedral = Door("Спуск", new Vector3(0, 0, 19.8f));
        Use(cathedral, Kind.Door, "Подземный собор", "Спуститься в собор", target: "Cathedral", requires: Need("machine_proven"),
            locked: "Замок ждёт признания. Докажите на доске связь Артура с механизмом: заказ, карта, фотография.");
    }

    static void Cathedral()
    {
        Sky("171120", "86759A", 0.011f, 0.65f);
        Environment("Cathedral");
        Spawn(new Vector3(0, 0.05f, 3));
        foreach (var z in new[] { 7.6f, 19.6f, 31.6f })
            foreach (var x in new[] { -4.4f, 4.4f })
                Glow(new Vector3(x, 2.6f, z), z > 19 && z < 20 ? "B49AE0" : "FFC27A", 12, 2.2f);
        Glow(new Vector3(0, 7, 15), "9C86C8", 18, 1.8f, true);
        Glow(new Vector3(0, 11, 44), "FFE6B8", 22, 3f);
        Plate(new Vector3(-10.8f, 1.6f, 14), new Vector3(0.2f, 2.8f, 8f));
        Plate(new Vector3(10.8f, 1.6f, 14), new Vector3(0.2f, 2.8f, 8f));
        Anomaly(new Vector3(0, 6.5f, 15), 3.2f, "8966B5", true);
        Fog(new Vector3(0, 0.5f, 14), new Vector3(18, 0.5f, 20), 12);
        Motes(new Vector3(0, 3.5f, 18), new Vector3(16, 5, 30), 150);
        var works = Group("Heart", new Vector3(0, 5, 30)).AddComponent<Emitter>();
        works.volume = 0.7f;
        works.range = 30;
        var wind = Group("Vault wind", new Vector3(0, 6, 12)).AddComponent<Emitter>();
        wind.kind = "wind";
        wind.volume = 0.35f;
        wind.range = 30;
        foreach (var x in new[] { -9, 9 })
            foreach (var z in new[] { 5, 31 })
                Anchor(new Vector3(x, 0, z));
        var exit = Door("Назад", new Vector3(0, 0, 0.2f));
        Use(exit, Kind.Door, "Архив", "Вернуться в архив", target: "Archive");
        Enemy("doppelganger", "doppelganger", new Vector3(0, 0, 16));
        var machine = Thing("Часовой механизм", new Vector3(0, 0, 28), new Vector3(0.66f, 0.95f, 0.66f), Mechanism, 1.2f);
        Use(machine, Kind.Final, "Часовой механизм", "Сделать выбор");
        When(machine, "boss_defeated");
    }

    // ---------- тестовые арены ----------

    static void Arena(string name, System.Action fill)
    {
        Directory.CreateDirectory(Arenas);
        AssetDatabase.Refresh();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        NewRoom();
        Sky("141B26", "6A7080", 0.012f, 0.7f);
        Group("ArenaBoot").AddComponent<ArenaBoot>().arena = name;
        Spawn(new Vector3(0, 0.05f, 4.5f)); // подальше от стены, иначе камера упирается в спину
        fill();
        var exit = Door("Выход", new Vector3(0, 0, 0.2f));
        Use(exit, Kind.Door, "Выход с арены", "Выйти в меню", target: "Office");
        Navigation(name);
        Optimise();
        EditorSceneManager.SaveScene(scene, $"{Arenas}/{name}.unity");
    }

    static void Room(float length, float half)
    {
        Hall(0, length, half, cobble, brick, 6f, false);
        Cross(0, half, brick, 6f);
        EndWall(length + 0.2f, half, brick, 6f);
        for (var z = 4f; z < length; z += 10)
        {
            Lamp(new Vector3(-half + 1, 4f, z), "FFC46B", 13, 2.4f);
            Lamp(new Vector3(half - 1, 4f, z + 5), "5CAFCF", 13, 2f);
        }
        for (var z = 8f; z < length; z += 8)
            foreach (var s in new[] { -1, 1 }) Pilaster(new Vector3(s * half, 0, z + s), new Vector3(-s, 0, 0), 6f, stone);
        // Декор арен без коллизий, чтобы бой и проверки не менялись.
        Crate(new Vector3(-half + 0.5f, 0, length - 0.8f), 0.9f, 9, false);
        Barrel(new Vector3(half - 0.55f, 0, length - 0.7f), false);
    }

    static void CombatArena()
    {
        Room(32, 11);
        Anchor(new Vector3(-8, 0, 3));
        foreach (var x in new[] { -5f, 5f })
        {
            var cover = Box("Cover", new Vector3(x, 1f, 12), new Vector3(2f, 2f, 0.6f), brick);
            Decor("Cap", new Vector3(x, 2.06f, 12), new Vector3(2.16f, 0.14f, 0.76f), stone, cover.transform);
        }
        Plate(new Vector3(-10.9f, 1.6f, 18), new Vector3(0.2f, 2.8f, 12f));
        Enemy("faceless", "arena_faceless", new Vector3(-4, 0, 18));
        Enemy("clockwork", "arena_clockwork", new Vector3(5, 0, 22));
        Enemy("forgotten", "arena_forgotten", new Vector3(0, 0, 27));
        Enemy("time_eater", "arena_time_eater", new Vector3(-7, 0, 29));
    }

    static void TimeLab()
    {
        Hall(0, 22, 6, boards, brick, 5f, false);
        Hall(28, 46, 6, boards, brick, 5f, false);
        Box("Wall L", new Vector3(-6.2f, 0, 25), new Vector3(0.4f, 10, 6), brick);
        Box("Wall R", new Vector3(6.2f, 0, 25), new Vector3(0.4f, 10, 6), brick);
        Cross(0, 6, brick, 5f);
        EndWall(46.2f, 6, brick, 5f);
        foreach (var z in new[] { 6f, 16f, 32f, 42f }) Lamp(new Vector3(0, 4.2f, z), "9FD8C8", 14, 2.4f);
        Anchor(new Vector3(-4.5f, 0, 3));
        Anchor(new Vector3(4.5f, 0, 31));

        // Качающиеся лезвия: пройти, остановив или замедлив время.
        for (var i = 0; i < 3; i++)
        {
            var blade = Group("Blade", new Vector3(0, 1f, 9 + i * 3.5f));
            L(blade.transform, Vector3.zero, iron, 24, P(0, -0.05f), P(0.52f, -0.02f), P(0.58f, 0), P(0.52f, 0.02f), P(0, 0.05f)).transform.localRotation = Rot(90, 0, 0);
            var teeth = Node("Teeth", blade.transform.position, 0, blade.transform);
            for (var k = 0; k < 10; k++) B(teeth, Rot(0, 0, k * 36) * new Vector3(0, 0.55f, 0), new Vector3(0.13f, 0.13f, 0.025f), iron, Rot(0, 0, k * 36 + 45), 0);
            L(blade.transform, Vector3.zero, wine, 12, P(0, -0.08f), P(0.13f, -0.08f), P(0.13f, 0.08f), P(0, 0.08f)).transform.localRotation = Rot(90, 0, 0);
            teeth.gameObject.AddComponent<Spinner>().speed = new Vector3(0, 0, 220);
            var trap = blade.AddComponent<Trap>();
            trap.travel = new Vector3(4.6f, 0, 0);
            trap.speed = 1.8f + i * 0.5f;
            Decor("Slot", new Vector3(0, 0.01f, 9 + i * 3.5f), new Vector3(10.4f, 0.02f, 0.12f), iron);
        }

        var bridge = Box("Мост", new Vector3(0, -0.25f, 25), new Vector3(3.2f, 0.5f, 6.1f), boards);
        BridgeDetails(bridge.transform, 25);
        var debris = Group("Обломки");
        for (var i = 0; i < 5; i++)
            Decor("Plank", new Vector3(-1.5f + i * 0.7f, -3 - i % 3, 23 + i), new Vector3(1.4f, 0.12f, 0.32f), boards, debris.transform);
        Restorable("arena_bridge", new Vector3(2.8f, 0, 20.5f), "Разрушенный мост", bridge, debris);

        Cross(37, 6, brick, 5f);
        var closed = Box("Запертая дверь", new Vector3(0, 1.75f, 37), new Vector3(3f, 3.5f, 0.3f), darkwood);
        foreach (var y in new[] { 0.6f, 1.75f, 2.9f }) Decor("Brace", new Vector3(0, y, 37), new Vector3(2.95f, 0.16f, 0.38f), iron, closed.transform);
        Restorable("arena_door", new Vector3(-2.8f, 0, 35), "Заклинившая дверь", null, closed);
        Enemy("faceless", "arena_lab_faceless", new Vector3(0, 0, 43));
    }

    static void Restorable(string id, Vector3 floor, string title, GameObject restored, GameObject broken)
    {
        var lever = Thing(title, floor, new Vector3(0.5f, 0.3f, 0.34f), Support);
        var target = lever.AddComponent<TemporalObject>();
        target.objectId = id;
        target.restored = restored;
        target.broken = broken;
        Use(lever, Kind.Restore, title, "Восстановить прошлое", "Мгновение возвращается на место.", flag: id + "_restored",
            locked: "Способность восстановления ещё не открыта.");
    }

    static void RicochetRoom()
    {
        Room(22, 8);
        Anchor(new Vector3(6, 0, 3));
        // Глухая стенка: цель за ней достаётся только отскоком от боковой или дальней плиты.
        Box("Screen", new Vector3(-3.5f, 1.5f, 11), new Vector3(9f, 3f, 0.5f), brick);
        Decor("Cap", new Vector3(-3.5f, 3.07f, 11), new Vector3(9.1f, 0.14f, 0.64f), stone);
        Plate(new Vector3(7.9f, 1.6f, 11), new Vector3(0.2f, 3f, 12f));
        Plate(new Vector3(-7.9f, 1.6f, 16), new Vector3(0.2f, 3f, 8f));
        Plate(new Vector3(0, 1.6f, 21.9f), new Vector3(12f, 3f, 0.2f));
        Enemy("faceless", "arena_target", new Vector3(-4, 0, 15));
        Text("СТРЕЛЯЙ В ЗОЛОТЫЕ ПЛИТЫ", new Vector3(0, 4.2f, 21.7f), "E3C27E");
    }

    static void BossArena()
    {
        Room(32, 13);
        foreach (var x in new[] { -10, 10 })
            foreach (var z in new[] { 4, 27 })
                Anchor(new Vector3(x, 0, z));
        Plate(new Vector3(-12.9f, 1.6f, 18), new Vector3(0.2f, 2.8f, 10f));
        Plate(new Vector3(12.9f, 1.6f, 18), new Vector3(0.2f, 2.8f, 10f));
        Enemy("doppelganger", "arena_doppelganger", new Vector3(0, 0, 20));
    }
}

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
        Link(ref balance.arturModel, "Characters/Artur/Artur.fbx");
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
        Hall(-5, 7, 5, parquet, wallGreen);
        EndWall(-5, 5, wallGreen);
        Cross(7, 5, wallGreen);
        Panelling(new Vector3(-5, 0, 1), Vector3.right, 12f);
        Panelling(new Vector3(5, 0, 1), Vector3.left, 12f);
        Panelling(new Vector3(0, 0, -4.8f), Vector3.forward, 10f);
        foreach (var x in new[] { -3.37f, 3.37f }) Panelling(new Vector3(x, 0, 6.8f), Vector3.back, 3.25f);
        foreach (var z in new[] { -4.75f, 2.95f, 6.74f })
        {
            Pilaster(new Vector3(-5, 0, z), Vector3.right, 4f, darkwood);
            Pilaster(new Vector3(5, 0, z), Vector3.left, 4f, darkwood);
        }
        Spawn(new Vector3(0, 0.05f, -2.5f));

        // Свет: лампа под потолком, настольная лампа, холодные окна и свечи.
        Lamp(new Vector3(0, 3.2f, 1), "FFC98A", 12, 2.1f, shadows: true);
        Lamp(new Vector3(-4.35f, 2.35f, -3.2f), "FFB066", 6, 1.2f);
        Window(new Vector3(5, 2.25f, -1.1f), Vector3.left, 1.7f, 1.8f);
        Window(new Vector3(-5, 2.25f, -1.0f), Vector3.right, 1.5f, 1.8f);

        Rug(new Vector3(0, 0, 0.9f), 3.5f, 5.2f);
        Desk(new Vector3(4.35f, 0, -1.35f), -90);
        Chair(new Vector3(3.5f, 0, -1.55f), 74);
        Bookshelf(new Vector3(-4.68f, 0, 1.35f), 90, 1.7f, 2.6f);
        Bookshelf(new Vector3(3.5f, 0, 6.48f), 180, 1.7f, 2.7f);
        Bookshelf(new Vector3(-3.2f, 0, -4.48f), 0, 1.6f, 2.5f);
        Cabinet(new Vector3(0.1f, 0, -4.52f), 0);
        Painting(new Vector3(0.1f, 2.25f, -4.8f), Vector3.forward, 1.35f, 0.9f, "landscape");
        Painting(new Vector3(2.1f, 2.3f, -4.8f), Vector3.forward, 0.55f, 0.72f, "portrait_b", 4);
        Painting(new Vector3(5, 2.1f, 0.75f), Vector3.left, 0.55f, 0.72f, "portrait_a");
        Painting(new Vector3(5, 2.65f, 1.7f), Vector3.left, 0.34f, 0.42f, "photo", -5);
        Painting(new Vector3(5, 1.95f, 2.15f), Vector3.left, 0.42f, 0.32f, "landscape");
        Painting(new Vector3(5, 2.5f, 2.55f), Vector3.left, 0.3f, 0.38f, "portrait_b");
        WallClock(new Vector3(-2.85f, 2.75f, 6.8f), Vector3.back, 0.27f, sound: true);
        WallClock(new Vector3(-5, 2.85f, 3.9f), Vector3.right, 0.22f, stopped: true);
        CoatStand(new Vector3(2.0f, 0, 6.35f));
        Suitcase(new Vector3(-2.0f, 0, 6.42f), 7);
        Suitcase(new Vector3(-1.98f, 0.33f, 6.42f), -14);
        Crate(new Vector3(4.62f, 0, 6.42f), 0.6f, 8);
        Crate(new Vector3(4.64f, 0.6f, 6.45f), 0.4f, -19, false);
        BookStack(new Vector3(-4.6f, 0, -2.25f), 7);
        BookStack(new Vector3(-4.35f, 0, -2.5f), 3);
        BookStack(new Vector3(4.55f, 0, 0.45f), 5);
        // Истории: опрокинутый стул, рассыпанные бумаги, забытая чашка.
        Chair(new Vector3(1.35f, 0, 4.7f), 28, true);
        Loose(new Vector3(1.9f, 0, 4.2f), 0.75f, 11);
        Loose(new Vector3(3.4f, 0, 0.1f), 0.7f, 9);
        Loose(new Vector3(-3.7f, 0, 5.2f), 0.8f, 8);
        Cup(new Vector3(-0.28f, 1.0f, -4.4f));
        Candle(new Vector3(-4.52f, 0.9f, 3.9f), 0.2f);
        Decal(new Vector3(-5, 3.1f, -2.4f), Vector3.right, 1.9f, 1.4f, "damp");
        Decal(new Vector3(2.9f, 3.2f, -4.8f), Vector3.forward, 1.5f, 1.2f, "damp");
        Decal(new Vector3(-4.1f, 2.6f, 6.8f), Vector3.back, 1.1f, 1.6f, "crack");
        Decal(new Vector3(5, 3.2f, 3.2f), Vector3.left, 0.9f, 1.1f, "crack");
        Fog(new Vector3(0, 0.4f, 1), new Vector3(8, 0.4f, 9), 5);
        var room = Group("Room tone", new Vector3(0, 2, 6)).AddComponent<Emitter>();
        room.kind = "wind";
        room.volume = 0.22f;
        room.range = 14;

        const string letter = "«Не пытайся найти убийцу.\nПопытайся вспомнить, почему ты им стал.\nУ тебя осталось меньше времени, чем ты думаешь».\n\nАртур замечает: письмо написано его собственным почерком.";
        var desk = Paper("Письмо", new Vector3(-2.2f, 0, 0.5f));
        Use(desk, Kind.Inspect, "Письмо", "Прочитать письмо", letter, "doc_letter", "desk_examined");
        When(desk, "", "looped");
        var again = Paper("Письмо после петли", new Vector3(-2.2f, 0, 0.5f));
        Use(again, Kind.Inspect, "Письмо", "Прочитать письмо", letter + "\n\nНиже новая строка: «Ты обещал, что больше не будешь этого делать».", "doc_letter", "desk_examined");
        When(again, "looped");

        var watch = Thing("Часы", new Vector3(2.4f, 0, 0), new Vector3(0.3f, 0.08f, 0.34f), PocketWatch);
        Use(watch, Kind.Inspect, "Карманные часы", "Взять карманные часы", "Крышка тёплая, будто часы только что держали. Стрелка вздрагивает.", "pocket_watch", "watch_taken");
        var gun = Thing("Револьвер", new Vector3(2.4f, 0, 2.6f), new Vector3(0.48f, 0.12f, 0.3f), RevolverOnCloth);
        Use(gun, Kind.Inspect, "Револьвер", "Взять револьвер", "Шесть камор. Из одной пахнет свежим порохом.", "revolver", "revolver_taken");
        var photo = Thing("Фото девочки", new Vector3(-2.4f, 0, -1.6f), new Vector3(0.3f, 0.38f, 0.16f), Portrait("portrait_b", 0.24f, 0.32f));
        Use(photo, Kind.Inspect, "Фотография", "Рассмотреть фотографию", "Девочка лет семи. Имя на обороте стёрто, но пальцы сами ищут это место.");
        var news = Thing("Газета", new Vector3(2.4f, 0, -2.9f), new Vector3(0.42f, 0.05f, 0.52f), Sheet("newspaper", "D8D0BC", 0.38f, 0.48f));
        Use(news, Kind.Inspect, "Газета", "Прочитать газету", "«ЕЩЁ ТРОЕ ИСЧЕЗЛИ В УАЙТЧЕПЕЛЕ». Внизу мелко: «Ремонт времени не входит в гарантию».");

        var burnt = Thing("Обгоревший документ", new Vector3(-3.8f, 0, 5.4f), new Vector3(0.45f, 0.06f, 0.55f), Charred);
        Use(burnt, Kind.Echo, "Эхо: целый документ", "Увидеть эхо", "Пепел поднимается и складывается в лист. На нём адрес: переулок у часовой мастерской.",
            "doc_address", "burnt_doc_restored", Need("watch_taken"), "Без часов это просто пепел. Возьмите карманные часы.", echo: "burnt");
        var sheet = Group("Призрачный лист", new Vector3(-3.8f, 1.9f, 5.4f));
        Quad(sheet.transform, Vector3.zero, 0.62f, 0.86f, Overlay("GhostSheet", "letter", new Color(0.55f, 0.85f, 1f, 0.65f), false), Rot(0, 140, 0));
        Point(sheet.transform, new Vector3(0.2f, 0, -0.25f), "6FC4EA", 3.5f, 1.1f).gameObject.AddComponent<Shimmer>();
        When(sheet, "seen_burnt");

        var board = Group("Доска", new Vector3(4.75f, 0, 4.4f));
        var cork = Node("Cork", new Vector3(4.86f, 1.95f, 4.4f), -90, board.transform);
        Solid(cork, Vector3.zero, new Vector3(2.2f, 1.6f, 0.15f));
        B(cork, Vector3.zero, new Vector3(2.2f, 1.6f, 0.08f), Surface("Cork", "fabric", "9A7250", 0.4f, 0.05f));
        Frame(cork, 2.2f, 1.6f, 0.09f, 0.1f, darkwood);
        Clippings(cork, 2.05f, 1.45f, 0.048f, 8);
        Spot(cork, new Vector3(0, 1.15f, 0.7f), (cork.forward * -0.6f + Vector3.down).normalized, "FFC98A", 3.5f, 2.2f, 80, false);
        B(cork, new Vector3(0, 1.02f, 0.12f), new Vector3(0.7f, 0.07f, 0.1f), brass);
        Use(board, Kind.Board, "Доска расследования", "Открыть доску расследования");

        var table = Thing("Стол улучшений", new Vector3(-4.2f, 0, 3.4f), new Vector3(0.52f, 0.2f, 0.46f), Workings);
        Use(table, Kind.Upgrades, "Механизм часов", "Улучшить временные способности");
        Anchor(new Vector3(3.8f, 0, -3.8f));

        var second = Paper("Второе письмо", new Vector3(-2.6f, 0, -3.6f));
        Use(second, Kind.Inspect, "Новое письмо", "Прочитать новое письмо", "«Некоторые вещи нельзя вернуть. Но вы продолжаете пытаться».\n\nАдрес: заброшенная лечебница за мастерской. Дверь теперь на улице, справа.", "doc_second_letter", "second_letter_read");
        When(second, "clockmaker_memory_found");

        var door = Door("Дверь на улицу", new Vector3(0, 0, 7));
        Use(door, Kind.Door, "Дверь на улицу", "Открыть дверь", target: "London", requires: Need("burnt_doc_restored", "revolver_taken"),
            locked: "Сначала разберитесь, что здесь произошло: письмо, часы, револьвер и обгоревший документ в углу.");
    }

    static void London()
    {
        Sky("1B2634", "4A5A70", 0.026f, 0.6f);
        Hall(-5, 37, 7, cobble, brick, 7f, false);
        EndWall(-5, 7, brick, 7f);
        Cross(36, 7, brick, 7f);
        Spawn(new Vector3(0, 0.05f, -2f));
        Facades();
        for (var z = 0; z < 36; z += 6)
            Lamp(new Vector3(z % 12 == 0 ? -5.5f : 5.5f, 3.4f, z + 3), "FFC46B", 11, 2.6f, true, z == 6 || z == 24);
        Skyline();
        Rain(new Vector3(0, 11, 16), new Vector3(14, 1, 42));
        Fog(new Vector3(0, 0.9f, 16), new Vector3(13, 0.8f, 40), 28);
        foreach (var z in new[] { 2f, 22f })
        {
            var rain = Group("Rain sound", new Vector3(0, 2, z)).AddComponent<Emitter>();
            rain.kind = "rain";
            rain.volume = 0.5f;
            rain.range = 18;
        }
        foreach (var (x, z, w, d) in new[] { (-2f, 3f, 2.4f, 1.5f), (3.2f, 9f, 1.8f, 2.6f), (-1.2f, 19f, 3.2f, 1.9f), (4.6f, 22f, 1.5f, 1.5f), (-3.8f, 27f, 2.2f, 2.8f), (1.4f, 33f, 2.6f, 1.6f) })
            Puddle(new Vector3(x, 0, z), w, d);
        // Следы жизни на мостовой: ящики, бочки, брошенный чемодан, мокрые газеты.
        Crate(new Vector3(6.4f, 0, 17), 0.8f, 8);
        Crate(new Vector3(6.45f, 0, 17.9f), 0.6f, -12);
        Crate(new Vector3(6.42f, 0.8f, 17.1f), 0.55f, 27, false);
        Barrel(new Vector3(-6.5f, 0, 2));
        Barrel(new Vector3(6.5f, 0, 28));
        Barrel(new Vector3(6.48f, 0, 28.75f));
        Barrel(new Vector3(-6.52f, 0, 10.4f));
        Crate(new Vector3(-6.45f, 0, 22.3f), 0.7f, 18);
        Suitcase(new Vector3(-2.9f, 0, 8.9f), 38);
        Loose(new Vector3(-2.8f, 0, 8.4f), 0.9f, 9);
        Loose(new Vector3(4.8f, 0, 31f), 1.2f, 7);
        WallClock(new Vector3(0, 5.2f, 35.8f), Vector3.back, 0.65f, stopped: true);
        Text("ЗАКРЫТО ДО ОКОНЧАНИЯ ВЕЧНОСТИ", new Vector3(-6.7f, 3.35f, 25), "D9B66A").transform.rotation = Quaternion.Euler(0, -90, 0);
        Decor("Signboard", new Vector3(-6.8f, 3.35f, 25), new Vector3(0.08f, 0.55f, 5.2f), darkwood);

        var back = Door("Дверь кабинета", new Vector3(0, 0, -4.75f));
        Use(back, Kind.Door, "Кабинет", "Вернуться в кабинет", target: "Office");

        var body = Group("Тело", new Vector3(-4.2f, 0, 8));
        Solid(Node("Coat", new Vector3(-4.2f, 0.2f, 8), 0, body.transform), Vector3.zero, new Vector3(1.8f, 0.35f, 0.7f));
        var lying = Node("Fallen", new Vector3(-3.4f, 0.17f, 8), 0, body.transform);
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
        L(Node("Hat", new Vector3(-5.9f, 0.01f, 8.5f), 0, body.transform), Vector3.zero, soot, 18, P(0.22f, 0), P(0.22f, 0.015f), P(0.12f, 0.02f), P(0.115f, 0.2f), P(0, 0.21f));
        Quad(body.transform, Vector3.zero, 0.5f, 0.64f, Picture("StreetNews", "newspaper", "CFC8B4", 0.4f, 0.12f), Rot(-90, 24, 0)).transform.position = new Vector3(-3.75f, 0.42f, 8.15f);
        Puddle(new Vector3(-4.8f, 0.004f, 8.2f), 2.4f, 1.6f);
        Glint(body.transform, new Vector3(-3.75f, 0.85f, 8.15f));
        Use(body, Kind.Inspect, "Убийство, которого ещё не было", "Осмотреть тело", "Человек мёртв уже несколько часов. Рядом газета с ЗАВТРАШНЕЙ датой:\n«Исчез детектив Артур Блэквуд».", "doc_newspaper", "body_found");

        var hale = Constable("Констебль", new Vector3(4.2f, 0, 12));
        Use(hale, Kind.Inspect, "Констебль Эдвард Хейл", "Поговорить с констеблем", "«Я дежурил на перекрёстке. Никто не заходил в мастерскую после одиннадцати».", "testimony_constable", "constable_testimony");
        When(hale, "body_found", "alibi_solved");
        var confession = Constable("Констебль (признание)", new Vector3(4.2f, 0, 12));
        Use(confession, Kind.Inspect, "Констебль Эдвард Хейл", "Поговорить с констеблем", "«Ладно. Я стоял у самой мастерской. Видел такое, что не станешь докладывать. Тот человек… у него было ваше лицо. Возьмите ключ».");
        When(confession, "alibi_solved");
        var eleanor = Person("Элеонора", new Vector3(-4.2f, 0, 16), Dressed("8A3440", "4A2A30", false), 100, dress: true);
        var her = eleanor.transform.Find("Body");
        L(her, Vector3.zero, velvet, 18, P(0, 1.8f), P(0.2f, 1.8f), P(0.21f, 1.815f), P(0.12f, 1.83f), P(0.11f, 1.9f), P(0, 1.915f));
        Use(eleanor, Kind.Inspect, "Элеонора", "Поговорить со свидетельницей", "«Я видела человека в длинном пальто. Он вошёл туда без четверти двенадцать. Кажется, он был похож на вас».", "testimony_eleanor", "eleanor_testimony");
        When(eleanor, "body_found");

        var spot = Group("Эхо переулка", new Vector3(3, 0, 24));
        var mark = Node("Mark", new Vector3(3, 0.02f, 24), 0, spot.transform);
        L(mark, Vector3.zero, blue, 32, P(0.56f, 0), P(0.56f, 0.015f), P(0.6f, 0.015f), P(0.6f, 0));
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

        Anchor(new Vector3(-5, 0, 29));
        var workshop = Door("Дверь мастерской", new Vector3(0, 0, 36));
        Use(workshop, Kind.Door, "Мастерская часовщика", "Открыть дверь мастерской", target: "Clockmaker", requires: Need("alibi_solved"),
            locked: "Дверь заперта. Констебль что-то скрывает: сопоставьте улики на доске расследования в кабинете.");
        var asylum = Door("Дверь лечебницы", new Vector3(6.8f, 0, 5), true);
        Use(asylum, Kind.Door, "Заброшенная лечебница", "Войти в лечебницу", target: "Asylum", requires: Need("second_letter_read", "upgrades_seen"),
            locked: "Заколочено. Вы ещё не знаете, зачем сюда идти. Загляните в кабинет: стол улучшений и новое письмо.");
    }

    // Дома по обе стороны улицы: окна, пилястры, водостоки, крыши с трубами.
    static void Facades()
    {
        var roof = Surface("Slate", "rock", "3A4250", 1.4f, 0.8f);
        foreach (var side in new[] { -1, 1 })
        {
            var inward = new Vector3(-side, 0, 0);
            Decor("Pavement", new Vector3(side * 5.95f, 0.012f, 16), new Vector3(2.1f, 0.024f, 42), flagstone);
            Decor("Kerb", new Vector3(side * 4.86f, 0.03f, 16), new Vector3(0.1f, 0.06f, 42), stone);
            Decor("String course", new Vector3(side * 6.93f, 3.75f, 16), new Vector3(0.14f, 0.16f, 42), stone);
            for (var i = 0; i < 7; i++)
            {
                var z = -2f + i * 6;
                if (!(side > 0 && i == 1)) // здесь дверь лечебницы
                    Casement(new Vector3(side * 7, 2.25f, z + 0.9f), inward, 1.1f, 1.45f, (i + side + 8) % 4 == 0);
                Casement(new Vector3(side * 7, 5.05f, z - 0.6f), inward, 0.9f, 1.3f, (i * 3 + side + 8) % 5 == 0);
                Casement(new Vector3(side * 7, 5.05f, z + 1.9f), inward, 0.9f, 1.3f, (i * 5 + side + 9) % 7 == 0);
                var edge = z + 3.2f;
                Pilaster(new Vector3(side * 7, 0, edge), inward, 7f, i % 2 == 0 ? stone : brick);
                Rod(Node("Drainpipe", Vector3.zero), new Vector3(side * 6.88f, 3.5f, edge - 0.36f), 0.055f, 7f, iron);
                // Верхний этаж и скат крыши разной высоты ломают ровную кромку.
                var extra = 0.8f + (i * 7 + side + 7) % 4 * 0.55f;
                Decor("Attic", new Vector3(side * 7.45f, 7 + extra / 2, z), new Vector3(0.5f, extra, 5.9f), i % 3 == 0 ? plasterDark : brick);
                Decor("Eaves", new Vector3(side * 7.15f, 7 + extra + 0.06f, z), new Vector3(0.85f, 0.14f, 6f), darkwood);
                var slope = Decor("Roof", new Vector3(side * 8.1f, 7 + extra + 0.6f, z), new Vector3(1.8f, 0.14f, 6f), roof);
                slope.transform.rotation = Quaternion.Euler(0, 0, side * 36);
                var chimney = new Vector3(side * 8.0f, 7 + extra + 1.25f, z + ((i % 2) * 2 - 1) * 1.8f);
                Decor("Chimney", chimney, new Vector3(0.55f, 1.5f, 0.7f), brick);
                Decor("Chimney cap", chimney + Vector3.up * 0.82f, new Vector3(0.68f, 0.14f, 0.84f), stone);
                if (i % 3 == 1) Particles("Smoke", chimney + Vector3.up * 1.6f, new Vector3(0.3f, 0.3f, 0.3f), 14, 7f, 0.7f, 1.5f, new Vector3(0.18f, 0.35f, 0.05f), mist);
            }
            Decal(new Vector3(side * 7, 1.6f, 13.6f), inward, 2.2f, 2.4f, "damp");
            Decal(new Vector3(side * 7, 3.2f, 31.4f), inward, 1.4f, 2.2f, "crack");
        }
    }

    // Дальний город: силуэты крыш в тумане, башня с часами за мастерской.
    static void Skyline()
    {
        var far = Overlay("Skyline", "skyline", new Color(0.55f, 0.66f, 0.82f, 0.95f), false);
        foreach (var (x, z, yaw) in new[] { (0f, 52f, 180f), (0f, -17f, 0f), (-22f, 16f, 90f), (22f, 16f, -90f) })
        {
            var n = Node("Skyline", new Vector3(x, 10.5f, z), yaw);
            Quad(n, Vector3.zero, 58, 15, far);
        }
        var tower = Node("Clock tower", new Vector3(5.5f, 0, 46), 180);
        B(tower, new Vector3(0, 7, 0), new Vector3(3.4f, 14, 3.4f), brick, null, 0);
        B(tower, new Vector3(0, 14.15f, 0), new Vector3(3.9f, 0.3f, 3.9f), stone);
        L(tower, new Vector3(0, 14.3f, 0), Surface("Slate", "rock", "3A4250", 1.4f, 0.8f), 4, P(2.5f, 0), P(0, 3.2f)).transform.localRotation = Rot(0, 45, 0);
        L(tower, new Vector3(0, 11.8f, 1.74f), Mat("TowerDial", "E8CE92", 0.3f, 0f, 1.3f), 32, P(1.25f, 0), P(1.25f, 0.04f), P(0, 0.05f)).transform.localRotation = Rot(90, 0, 0);
        Quad(tower, new Vector3(0, 11.8f, 1.8f), 2.4f, 2.4f, Overlay("TowerFace", "clockface", new Color(1f, 0.92f, 0.72f, 0.9f), false));
        for (var i = 0; i < 2; i++)
        {
            var hand = Node("Hand", Vector3.zero, 0, tower);
            hand.localPosition = new Vector3(0, 11.8f, 1.85f + i * 0.02f);
            hand.localRotation = Rot(0, 0, i == 0 ? 90 : 12);
            B(hand, new Vector3(0, 0.4f - i * 0.12f, 0), new Vector3(0.09f + i * 0.04f, 0.95f - i * 0.32f, 0.02f), soot, null, 0);
        }
        Gear(new Vector3(-9.5f, 12.5f, 40), 3.4f, 8, true);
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
        Hall(0, 64, 6, boards, brick, 4.5f);
        Cross(0, 6, brick, 4.5f);
        Spawn(new Vector3(0, 0.05f, 2));
        foreach (var z in new[] { 5, 12, 21, 31, 38, 47, 55, 61 })
        {
            Lamp(new Vector3(z % 2 == 0 ? -4 : 4, 3.4f, z), "FFB45E", 11, 2f, shadows: z == 12 || z == 47);
            Gear(new Vector3(z % 2 == 0 ? 5.82f : -5.82f, 2.6f, z + 2), 2.2f, z % 2 == 0 ? 25 : -40);
            Gear(new Vector3(z % 2 == 0 ? 5.9f : -5.9f, 3.55f, z + 3.35f), 0.95f, z % 2 == 0 ? -58 : 92);
        }
        // Часы часовщика: одни идут, другие встали.
        var i = 0;
        foreach (var z in new[] { 2.5f, 7.6f, 12.4f, 30.4f, 40.2f, 44.6f, 49.8f, 54.2f, 59.4f, 62.2f })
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
        Bookshelf(new Vector3(5.68f, 0, 60.4f), -90, 1.8f, 2.6f);
        Bookshelf(new Vector3(-5.68f, 0, 54.2f), 90, 1.8f, 2.4f);
        Crate(new Vector3(-5.5f, 0, 1.2f), 0.7f, 6);
        Crate(new Vector3(5.45f, 0, 29.2f), 0.8f, -9);
        Barrel(new Vector3(-5.55f, 0, 40.8f));
        Barrel(new Vector3(5.55f, 0, 51.1f));
        Crate(new Vector3(-5.5f, 0, 62.9f), 0.75f, 21);
        Loose(new Vector3(-3.9f, 0, 47.4f), 1.4f, 14);
        Loose(new Vector3(4, 0, 8), 1.3f, 9);
        Rug(new Vector3(0, 0, 57.5f), 3.2f, 5);
        foreach (var z in new[] { 9f, 36f, 58f }) Fog(new Vector3(0, 0.35f, z), new Vector3(10, 0.3f, 8), 5);
        foreach (var z in new[] { 21f, 44f, 60f })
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
        var home = Door("Выход в кабинет", new Vector3(0, 0, 63.8f));
        Use(home, Kind.Door, "Часы тянут назад", "Вернуться в кабинет", target: "Office", requires: Need("clockmaker_memory_found", "commission_read"),
            locked: "Часы не отпускают: в этой комнате остались воспоминание и заказ часовщика.");
        EndWall(64.2f, 6, brick, 4.5f);
    }

    static void Asylum()
    {
        Sky("101A1C", "506468", 0.023f, 0.25f);
        Hall(0, 12, 6, tileFloor, plaster);
        Hall(18, 44, 6, tileFloor, plaster);
        Box("Wall L", new Vector3(-6.2f, 0, 15), new Vector3(0.4f, 8, 6), plaster);
        Box("Wall R", new Vector3(6.2f, 0, 15), new Vector3(0.4f, 8, 6), plaster);
        Cross(0, 6, plaster);
        Spawn(new Vector3(0, 0.05f, 2));
        // Кафель по низу стен.
        foreach (var s in new[] { -1, 1 })
        foreach (var (from, to) in new[] { (0.2f, 12f), (18f, 43.8f) })
        {
            Decor("Tiles", new Vector3(s * 5.975f, 0.78f, (from + to) / 2), new Vector3(0.05f, 1.56f, to - from), tiles);
            Decor("Tile rim", new Vector3(s * 5.95f, 1.59f, (from + to) / 2), new Vector3(0.1f, 0.06f, to - from), darkwood);
        }
        foreach (var z in new[] { 4, 10, 21, 27, 36, 42 }) Lamp(new Vector3(z % 2 == 0 ? -3 : 3, 3.1f, z), "9FD8C8", 10, 1.8f, shadows: z == 10 || z == 36);
        foreach (var z in new[] { 3, 8, 22, 26 })
        {
            Bed(new Vector3(4.8f, 0, z), 180);
            Mirror(new Vector3(-6, 1.95f, z + 1.7f), Vector3.right, 0.9f, 1.7f, z == 8 || z == 26);
        }
        Screen(new Vector3(4.9f, 0, 5.5f), -90);
        Screen(new Vector3(4.75f, 0, 24.2f), -104);
        foreach (var z in new[] { 6.9f, 24.8f, 40f }) Window(new Vector3(-6, 2.3f, z), Vector3.right, 1.3f, 1.9f, false);
        Window(new Vector3(6, 2.3f, 39.5f), Vector3.left, 1.3f, 1.9f);
        AjarDoor(new Vector3(6, 0, 33.6f), Vector3.left, 34);
        WallClock(new Vector3(6, 2.75f, 10.2f), Vector3.left, 0.3f, stopped: true);
        WallClock(new Vector3(-6, 2.8f, 21.5f), Vector3.right, 0.24f, stopped: true);
        Chair(new Vector3(3.5f, 0, 23.2f), 70, true);
        Chair(new Vector3(-4.9f, 0, 36.5f), 100);
        Cabinet(new Vector3(-5.65f, 0, 33.8f), 90);
        Barrel(new Vector3(5.5f, 0, 11.3f));
        Crate(new Vector3(-5.45f, 0, 20f), 0.75f, 14);
        Suitcase(new Vector3(5.45f, 0, 29.8f), -80);
        Loose(new Vector3(3.2f, 0, 29.6f), 1.2f, 15);
        Loose(new Vector3(-3, 0, 8.5f), 1.5f, 10);
        for (var i = 0; i < 6; i++) Bottle(new Vector3(5.7f - i % 3 * 0.15f, 0, 9.3f + i * 0.22f));
        foreach (var (z, s, y) in new[] { (2.2f, -1, 3f), (11f, 1, 2.4f), (23.4f, 1, 2.9f), (30.4f, -1, 2.8f), (41.5f, 1, 2.5f) })
        {
            Decal(new Vector3(s * 6, y, z), new Vector3(-s, 0, 0), 2f, 1.6f, "damp");
            Decal(new Vector3(s * 5.94f, 0.7f, z + 1.4f), new Vector3(-s, 0, 0), 1.4f, 1.2f, "stain");
        }
        Decal(new Vector3(-6, 2.7f, 11), Vector3.right, 1f, 1.7f, "crack");
        Decal(new Vector3(6, 2.9f, 19.4f), Vector3.left, 1.3f, 1.9f, "crack");
        Drip(new Vector3(-2.2f, 3.9f, 7.5f));
        Drip(new Vector3(2f, 3.9f, 24.5f));
        Drip(new Vector3(-1.5f, 3.9f, 37.5f));
        Fog(new Vector3(0, -1.6f, 15), new Vector3(11, 1.5f, 5), 10);
        foreach (var z in new[] { 8f, 27f, 40f }) Fog(new Vector3(0, 0.3f, z), new Vector3(10, 0.3f, 7), 4);
        var draft = Group("Draft", new Vector3(0, 0, 15)).AddComponent<Emitter>();
        draft.kind = "wind";
        draft.volume = 0.5f;
        draft.range = 20;

        var exit = Door("Выход", new Vector3(0, 0, 0.2f));
        Use(exit, Kind.Door, "Улица", "Выйти на улицу", target: "London");
        Anchor(new Vector3(-4.5f, 0, 5), "asylum_anchor");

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
        Enemy("forgotten", "forgotten_1", new Vector3(0, 0, 27));
        var lullaby = Thing("Колыбельная", new Vector3(-3.8f, 0, 29), Vector3.one * 0.38f, Shard("8966B5"));
        Use(lullaby, Kind.Inspect, "Редкое воспоминание", "Взять воспоминание", "Кто-то поёт ребёнку. Это воспоминание плотнее прочих: им можно вытащить человека из временной петли.", "memory_lullaby", "lullaby_found");
        When(lullaby, "", "lullaby_found");
        var record = Thing("История болезни", new Vector3(3.8f, 0, 30), new Vector3(0.38f, 0.07f, 0.48f), Dossier(linen, false));
        Use(record, Kind.Inspect, "История болезни", "Прочитать", "«Пациент повторяет последние 40 секунд. Приёмные часы: вчера».");
        Cross(32, 6, plaster);
        Anchor(new Vector3(4.5f, 0, 34));
        Enemy("time_eater", "time_eater_1", new Vector3(2.5f, 0, 41), "witness_resolved");

        // Комната свидетеля.
        var witness = Person("Свидетель", new Vector3(-3.5f, 0, 38), Dressed("8A8E8C", "50565A", false), 110);
        Use(witness, Kind.Witness, "Человек в петле", "Поговорить со свидетелем", "«Не открывайте… не открывайте… не открывайте…» Он повторяет последние секунды своей жизни.",
            requires: Need("lullaby_found"), locked: "Он не видит вас. Нужно воспоминание плотнее обычного: поищите в соседней палате.");
        When(witness, "", "witness_saved,witness_lost");
        When(Anomaly(new Vector3(-3.5f, 1.3f, 38), 0.8f, "5CAFCF"), "", "witness_saved,witness_lost");
        var free = Person("Свободный свидетель", new Vector3(-3.5f, 0, 38), Dressed("7A3844", "3A2A2E", false), 100);
        Use(free, Kind.Inspect, "Свидетель", "Поговорить", "«Он хотел вернуть дочь. Сначала исчезали минуты. Потом целые дни. Потом люди. Он не остановился».");
        When(free, "witness_saved");
        var archive = Door("Дверь архива", new Vector3(0, 0, 43.8f));
        Use(archive, Kind.Door, "Архив разрушенных линий", "Войти в архив", target: "Archive", requires: Need("witness_resolved"),
            locked: "За дверью ваш собственный голос: «Сначала реши, что будет с ним».");
        EndWall(44.2f, 6, plaster);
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
        Sky("16101F", "5E5476", 0.028f, 0.2f);
        Hall(0, 20, 6, boards, wallViolet);
        Cross(0, 6, wallViolet);
        Spawn(new Vector3(0, 0.05f, 2));
        foreach (var z in new[] { 4, 10, 16 }) Lamp(new Vector3(0, 3.2f, z), "B9A0E8", 12, 1.9f, shadows: z == 10);
        foreach (var z in new[] { 5.6f, 10.4f, 15.2f, 17.6f }) Bookshelf(new Vector3(5.68f, 0, z), -90, 2.2f, 3.2f);
        Bookshelf(new Vector3(5.68f, 0, 1.2f), -90, 1.6f, 3.2f);
        Bookshelf(new Vector3(-5.68f, 0, 8.6f), 90, 1.8f, 3.2f);
        Bookshelf(new Vector3(-5.68f, 0, 13), 90, 1.8f, 3.2f);
        var n = 0;
        foreach (var z in new[] { 1.6f, 2.7f, 3.9f, 4.9f, 15.9f, 17f, 18.9f })
        {
            var name = new[] { "portrait_a", "portrait_b", "photo" }[n % 3];
            Painting(new Vector3(-6, 1.7f + n % 2 * 0.85f, z), Vector3.right, 0.5f, 0.64f, name, (n % 3 - 1) * 4);
            n++;
        }
        var certificates = Text("СВИДЕТЕЛЬСТВО О СМЕРТИ: А. БЛЭКВУД\nСВИДЕТЕЛЬСТВО О СМЕРТИ: А. БЛЭКВУД\nСВИДЕТЕЛЬСТВО О СМЕРТИ: А. БЛЭКВУД", new Vector3(-5.97f, 3.25f, 10.8f), "8C8070").transform;
        certificates.rotation = Quaternion.Euler(0, -90, 0);
        certificates.localScale = Vector3.one * 0.75f;
        Window(new Vector3(-6, 2.2f, 6.9f), Vector3.right, 1.2f, 1.7f, true, true, false, false);
        foreach (var (x, z, c) in new[] { (-5.4f, 1.1f, 9), (4.9f, 7.9f, 6), (-5.2f, 10.8f, 11), (4.8f, 19.1f, 8), (-4.9f, 19.2f, 5) }) BookStack(new Vector3(x, 0, z), c);
        Crate(new Vector3(-5.4f, 0, 17.4f), 0.8f, 12);
        Crate(new Vector3(-5.45f, 0.8f, 17.4f), 0.55f, -8, false);
        Rug(new Vector3(0, 0, 9.5f), 3.4f, 9);
        Loose(new Vector3(3.4f, 0, 11), 1.5f, 22);
        Loose(new Vector3(-3.6f, 0, 13.4f), 1.4f, 18);
        Chair(new Vector3(2.4f, 0, 15.2f), 200, true);
        Candle(new Vector3(-5.42f, 0.55f, 1.1f), 0.18f, true);
        Candle(new Vector3(4.9f, 0.4f, 7.9f), 0.16f, true);
        Anomaly(new Vector3(-2.2f, 2.7f, 12), 1.2f, "8966B5", true);
        Anomaly(new Vector3(2.6f, 2.8f, 4.8f), 0.9f, "5CAFCF", true);
        Fog(new Vector3(0, 0.3f, 10), new Vector3(10, 0.3f, 17), 11);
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
        var journal = Thing("Журнал опытов", new Vector3(3.5f, 0, 13), new Vector3(0.38f, 0.07f, 0.48f), Dossier(books1, true));
        Use(journal, Kind.Inspect, "Журнал опытов", "Прочитать журнал", "«Я проходил этот путь уже много раз. Часы передают следующему то, что я успел узнать. Каждая попытка вернуть её стирает чужую линию».", "doc_experiments", "experiments_read");
        var letters = Paper("Письма", new Vector3(-3.5f, 0, 15));
        Use(letters, Kind.Inspect, "Письма самому себе", "Прочитать письма", "Десятки писем одним почерком. «Монстры — это то, что осталось от них. Ты усиливаешься их воспоминаниями».");
        var board = Thing("Доска архива", new Vector3(-2.5f, 0, 18), new Vector3(0.6f, 0.6f, 0.08f), Pinned);
        Use(board, Kind.Board, "Доска расследования", "Открыть доску расследования");

        var cathedral = Door("Спуск", new Vector3(0, 0, 19.8f));
        Use(cathedral, Kind.Door, "Подземный собор", "Спуститься в собор", target: "Cathedral", requires: Need("machine_proven"),
            locked: "Замок ждёт признания. Докажите на доске связь Артура с механизмом: заказ, карта, фотография.");
        EndWall(20.2f, 6, wallViolet);
    }

    static void Cathedral()
    {
        Sky("171120", "86759A", 0.014f, 0.65f);
        Hall(0, 32, 13, flagstone, stone, 9f, false);
        Cross(0, 13, stone, 9f);
        EndWall(32.2f, 13, stone, 9f);
        Spawn(new Vector3(0, 0.05f, 3));
        foreach (var z in new[] { 7, 15, 23 })
            foreach (var x in new[] { -8, 8 })
            {
                Column(new Vector3(x, 0, z), 8.2f, stone);
                Lamp(new Vector3(x * 0.75f, 4f, z), z == 15 ? "8966B5" : "FFC27A", 14, 2.4f, shadows: z == 23);
                Banner(new Vector3(x - Mathf.Sign(x) * 0.78f, 6.6f, z), new Vector3(-Mathf.Sign(x), 0, 0), 0.9f, 2.6f);
                for (var i = 0; i < 4; i++) Candle(new Vector3(x - Mathf.Sign(x) * (0.95f - i % 2 * 0.2f), 0, z - 0.75f + i * 0.45f), 0.16f + i % 3 * 0.1f, i == 1);
            }
        foreach (var s in new[] { -1, 1 })
        {
            foreach (var z in new[] { 3f, 11f, 19f, 27f }) Pilaster(new Vector3(s * 13, 0, z), new Vector3(-s, 0, 0), 9f, stone);
            foreach (var z in new[] { 7f, 15f, 23f, 29.5f }) Window(new Vector3(s * 13, 5.9f, z), new Vector3(-s, 0, 0), 1.3f, 2.8f, false, z == 15, false, false);
            Decal(new Vector3(s * 13, 2.2f, 7.4f), new Vector3(-s, 0, 0), 2.6f, 3f, "crack");
            Decal(new Vector3(s * 13, 3.4f, 26f), new Vector3(-s, 0, 0), 3f, 2.4f, "damp");
        }
        // Великий циферблат над механизмом.
        var dial = Node("Great clock", new Vector3(0, 5, 31.9f), 180);
        L(dial, Vector3.zero, brass, 48, P(3.75f, 0), P(3.9f, 0.14f), P(3.55f, 0.22f), P(3.5f, 0.06f)).transform.localRotation = Rot(90, 0, 0);
        L(dial, Vector3.zero, Mat("GreatDial", "8A7C62", 0.3f, 0f, 0.35f), 48, P(3.52f, 0), P(3.52f, 0.05f), P(0, 0.06f)).transform.localRotation = Rot(90, 0, 0);
        Quad(dial, new Vector3(0, 0, 0.075f), 7f, 7f, Overlay("GreatFace", "clockface", new Color(0.95f, 0.9f, 0.82f, 1f), true));
        for (var i = 0; i < 3; i++)
        {
            var pivot = Group("Hand", new Vector3(0, 5, 31.7f - i * 0.07f));
            var length = 2.9f - i * 0.65f;
            B(pivot.transform, new Vector3(0, length / 2 - 0.35f, 0), new Vector3(0.12f + i * 0.04f, length, 0.045f), i == 2 ? wine : soot);
            B(pivot.transform, new Vector3(0, length - 0.35f, 0), new Vector3(0.26f, 0.26f, 0.05f), i == 2 ? wine : soot, Rot(0, 0, 45));
            pivot.AddComponent<Spinner>().speed = new Vector3(0, 0, (i - 1) * 55 + 12);
        }
        Point(dial, new Vector3(0, -1, 2.2f), "C9B4FF", 9, 1.6f);
        Plate(new Vector3(-12.9f, 1.6f, 22), new Vector3(0.2f, 2.8f, 8f));
        Plate(new Vector3(12.9f, 1.6f, 22), new Vector3(0.2f, 2.8f, 8f));
        Gear(new Vector3(-12.75f, 4, 18), 6, 15);
        Gear(new Vector3(12.75f, 5, 12), 5, -22);
        Gear(new Vector3(-12.7f, 7.2f, 10.6f), 2.6f, -34);
        Gear(new Vector3(12.7f, 2.9f, 6.2f), 2.2f, 47);
        Anomaly(new Vector3(0, 6.5f, 15), 3.2f, "8966B5", true);
        Anomaly(new Vector3(-6, 4.6f, 27), 1.6f, "5CAFCF");
        Anomaly(new Vector3(6, 4.2f, 5), 1.4f, "8966B5");
        foreach (var x in new[] { -3.4f, 3.4f })
        for (var i = 0; i < 6; i++) Candle(new Vector3(x + i % 3 * 0.22f, 0, 28.6f + i * 0.33f), 0.18f + i % 4 * 0.11f, i == 2);
        Rug(new Vector3(0, 0, 11), 3.2f, 14);
        foreach (var z in new[] { 8f, 24f }) Fog(new Vector3(0, 0.5f, z), new Vector3(23, 0.5f, 14), 12);
        Motes(new Vector3(0, 3.5f, 16), new Vector3(18, 5, 26), 150);
        var works = Group("Heart", new Vector3(0, 5, 30)).AddComponent<Emitter>();
        works.volume = 0.7f;
        works.range = 30;
        var wind = Group("Vault wind", new Vector3(0, 6, 12)).AddComponent<Emitter>();
        wind.kind = "wind";
        wind.volume = 0.35f;
        wind.range = 30;
        foreach (var x in new[] { -10, 10 })
            foreach (var z in new[] { 4, 27 })
                Anchor(new Vector3(x, 0, z));
        var exit = Door("Назад", new Vector3(0, 0, 0.2f));
        Use(exit, Kind.Door, "Архив", "Вернуться в архив", target: "Archive");
        Enemy("doppelganger", "doppelganger", new Vector3(0, 0, 20));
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

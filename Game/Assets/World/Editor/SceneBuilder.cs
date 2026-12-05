using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        // Общей подсветки мало: видно то, куда достают лампы, свечи и луна.
        var base_ = Hex(ambient) * 0.8f;
        base_.a = 1;
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = base_ * 1.15f;
        RenderSettings.ambientEquatorColor = base_;
        RenderSettings.ambientGroundColor = base_ * 0.62f;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = Reflection();
        RenderSettings.reflectionIntensity = 0.5f;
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
        light.intensity = sun * 1.3f;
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
        Passages(name);
        Debug.Log($"Наложения граней, {name}: сдвинуто деталей {Defight.Scene()}");
        Sources();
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
                || t.name.StartsWith("Cutscene") || t.GetComponent<Patrol>() || t.GetComponent<global::Glint>() || t.GetComponent<Flicker>() || t.GetComponent<Scroll>() || t.GetComponent<Trap>() || t.GetComponent<TimeMechanism>() || t.GetComponent<DoorSwing>() || t.GetComponent<GateLift>() || t.GetComponent<FlagRaise>() || t.GetComponent<Lively>()
                || t.name == "Object" || t.GetComponent<AmmoBox>() || t.GetComponent<ChainPull>() || t.GetComponent<global::Moths>() || t.GetComponent<Blown>()
                || t.GetComponent<LoopMechanism>() || t.GetComponent<Pendulum>() || t.name == "Bell" || t.GetComponent<AnchorShutter>()) // деталь, склеенная в общий батч, на экране не шевелится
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
        balance.heroModel = HeroPrefab();
        Link(ref balance.bossModel, "Characters/Bosses/FirstArtur.fbx");
        Link(ref balance.clockworkModel, "Characters/Enemies/Clockwork.fbx");
        Link(ref balance.facelessModel, "Characters/Enemies/Faceless.fbx");
        Link(ref balance.forgottenModel, "Characters/Enemies/Forgotten.fbx");
        Link(ref balance.timeEaterModel, "Characters/Enemies/TimeEater.fbx");
        Link(ref balance.anchorModel, "Props/TimeAnchor.fbx");
        Link(ref balance.caneModel, "Characters/Reginald/Reginald_Cane.fbx");
        balance.clockworkWalk = Clip("Characters/Enemies/Clockwork@Walk.fbx");
        balance.clockworkAttack = Clip("Characters/Enemies/Clockwork@Attack.fbx");
        balance.facelessIdle = Clip("Characters/Enemies/Faceless.fbx", "Sway");
        balance.facelessWalk = Clip("Characters/Enemies/Faceless.fbx", "Walk");
        balance.facelessAttack = Clip("Characters/Enemies/Faceless.fbx", "Attack");
        balance.eleanorWalk = HeroineWalk();
        balance.eaterIdle = Clip("Characters/Enemies/Animations/TimeEater_Idle.anim");
        balance.eaterWalk = Clip("Characters/Enemies/Animations/TimeEater_Walk.anim");
        balance.eaterAttack = Clip("Characters/Enemies/Animations/TimeEater_Attack.anim");
        EditorUtility.SetDirty(balance);
        AssetDatabase.SaveAssets();
        var path = $"{GameplayResources}/FxGhost.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) == null)
        {
            Transparent("Ghost", "Universal Render Pipeline/Unlit", new Color(0.45f, 0.78f, 0.95f, 0.34f));
            AssetDatabase.CopyAsset($"{Materials}/Ghost.mat", path);
        }
    }

    // take — имя клипа, когда в одном FBX их несколько.
    static AnimationClip Clip(string path, string take = "")
    {
        var source = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/" + path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__") && (take == "" || c.name == take));
        if (!source)
        {
            Debug.LogError("Нет анимации Assets/Art/" + path + " " + take);
            return null;
        }
        // Враги сами выбирают кадр (SampleAnimation), а в сборке это работает только с legacy-клипом:
        // делаем копию, файл художника не трогаем.
        Directory.CreateDirectory("Assets/Gameplay/Animations");
        var name = Path.GetFileNameWithoutExtension(path) + (take == "" ? "" : "_" + take);
        var to = $"Assets/Gameplay/Animations/{name}.anim";
        var copy = AssetDatabase.LoadAssetAtPath<AnimationClip>(to);
        if (!copy)
        {
            AssetDatabase.CreateAsset(new AnimationClip(), to);
            copy = AssetDatabase.LoadAssetAtPath<AnimationClip>(to);
        }
        EditorUtility.CopySerialized(source, copy);
        copy.name = name;
        copy.legacy = true;
        EditorUtility.SetDirty(copy);
        return copy;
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
        var office = Environment("Office", default, "PocketWatch", "RevolverCase", "Rain");
        // Кресло с той стороны стола, где ящики. Отодвинуто вбок, чтобы не заслонять вещи на столе.
        var chair = office.GetComponentsInChildren<Transform>().First(t => Plainly(t).StartsWith("ChesterfieldChair"));
        chair.position = new Vector3(1.65f, chair.position.y, 2.1f);
        chair.RotateAround(chair.position, Vector3.up, -28f);
        // Гроза за окном: живой дождь вместо неподвижных струй модели и редкие молнии.
        Rain(new Vector3(3.7f, 6f, 9.9f), new Vector3(5f, 0.5f, 2.6f), 380);
        Storm(new Vector3(3.7f, 3.2f, 9.4f));
        Motes(new Vector3(0, 2f, 4.5f), new Vector3(7, 2.5f, 6), 40);
        Box("Ceiling", new Vector3(0, 4.85f, 4), new Vector3(11, 0.3f, 9), plasterDark);
        Spawn(new Vector3(-2.2f, 0.05f, 1.2f));
        // Свет: настольная лампа, общий тёплый под потолком, холодная луна из окна.
        Glow(new Vector3(-0.6f, 1.75f, 3.3f), "FFB86A", 6, 1.6f);
        Glow(new Vector3(-1, 3.7f, 3.4f), "FFC98A", 12, 1.7f, true);
        Glow(new Vector3(3.4f, 2.8f, 7), "8FB0E0", 6, 1.5f);
        Glow(new Vector3(-3.6f, 2.8f, 6.6f), "FFA95C", 4.5f, 1.2f);
        Fog(new Vector3(0, 0.4f, 4), new Vector3(8, 0.4f, 6), 4);
        Beam(new Vector3(3.9f, 3.5f, 9.2f), new Vector3(1.2f, 0, 5f), 1.7f, 3f, "7E9CD0", 0.45f);
        var room = Group("Room tone", new Vector3(0, 2, 6)).AddComponent<Emitter>();
        room.kind = "wind";
        room.volume = 0.22f;
        room.range = 14;

        // ---------- Пролог: второй стук ----------
        // Всё на столе открывается одним действием: окно со всеми вещами.
        var workdesk = Zone("Стол", new Vector3(0.2f, 0.82f, 3.25f), new Vector3(2.9f, 0.55f, 1.05f), "");
        Use(workdesk, Kind.Desk, "Стол", "Посмотреть, что на столе");
        Glint(workdesk.transform, new Vector3(0.2f, 1.55f, 3.25f), "E3C27E");
        Outline(workdesk, new Vector3(0.2f, 0.838f, 3.25f), 2.9f, 1.05f);

        const string letter = "«Впусти Элеонору, когда она постучит.\nКогда услышишь её снова, спроси через дверь, который час».\n\nПочерк ваш. Чернила ещё не высохли.";
        // Запечатанный конверт: тот самый, что Элеонора отдаёт в руки; Артур кладёт его на свой край стола.
        var desk = Thing("Письмо", new Vector3(-0.45f, 0.83f, 3.64f), new Vector3(0.29f, 0.05f, 0.19f), Envelope, 0);
        Use(desk, Kind.Inspect, "Письмо", "Прочитать письмо", letter, "doc_letter", "letter_read");
        OnDesk(workdesk, desk);

        var watch = Thing("Часы", new Vector3(0.15f, 0.82f, 3.0f), new Vector3(0.3f, 0.08f, 0.34f), PocketWatch, 0);
        Use(watch, Kind.Inspect, "Карманные часы", "Взять карманные часы", "Часы идут назад. Если сжать их в кулаке, мир замирает (Q).", "pocket_watch", "watch_taken");
        When(watch, "", "watch_taken");
        OnDesk(workdesk, watch);
        var gun = Thing("Револьвер", new Vector3(1.15f, 0.82f, 3.1f), new Vector3(0.48f, 0.12f, 0.3f), RevolverOnCloth, 0);
        Use(gun, Kind.Inspect, "Револьвер", "Взять револьвер", "Шесть камор. Из одной пахнет свежим порохом.", "revolver", "revolver_taken");
        When(gun, "", "revolver_taken");
        OnDesk(workdesk, gun);
        var photo = Thing("Фото девочки", new Vector3(-1.15f, 0.82f, 3.45f), new Vector3(0.3f, 0.38f, 0.16f), Portrait("portrait_b", 0.24f, 0.32f), 0);
        photo.transform.Find("Object").rotation = Quaternion.Euler(0, 180, 0);
        Use(photo, Kind.Inspect, "Фотография", "Рассмотреть фотографию", "Девочка лет семи. Имя на обороте стёрто, но пальцы сами ищут это место.");
        OnDesk(workdesk, photo);
        var diary = Thing("Записная книжка", new Vector3(0.68f, 0.82f, 3.6f), new Vector3(0.26f, 0.06f, 0.34f), Dossier(leather, false), 0);
        Use(diary, Kind.Inspect, "Записная книжка", "Открыть записную книжку", target: "journal");
        OnDesk(workdesk, diary);
        var file = Thing("Папка с делом", new Vector3(1.4f, 0.82f, 3.55f), new Vector3(0.34f, 0.06f, 0.42f), Dossier(linen, false), 0);
        Use(file, Kind.Inspect, "Папка с делом", "Открыть папку", "Дело о пропавшем ребёнке. Закрыто вашей рукой.\n\nИмя залито чернилами, листы с выводами вырваны.");
        OnDesk(workdesk, file);

        var drawing = Thing("Рисунок Эмили", new Vector3(0.15f, 0.82f, 3.65f), new Vector3(0.36f, 0.05f, 0.46f), Sheet("letter", "F2E6C8", 0.32f, 0.42f), 0);
        Use(drawing, Kind.Inspect, "Рисунок Эмили", "Взять рисунок", ItemDb.Items["emily_drawing"].description, "emily_drawing", "emily_drawing_found");
        When(drawing, "inherit_drawing", "emily_drawing_found");
        OnDesk(workdesk, drawing);

        // Записка, которую прошлый Артур оставил себе перед тринадцатым ударом.
        foreach (var m in Inheritance.Messages)
        {
            var note = Thing("Записка " + m.id, new Vector3(-0.15f, 0.83f, 2.88f), new Vector3(0.3f, 0.05f, 0.36f), Sheet("letter", "E8E0CC", 0.24f, 0.3f, true), 0);
            Use(note, Kind.Inspect, "Записка из прошлой ночи", "Прочитать записку", m.text + "\n\nВаш почерк. Вы оставили её себе перед тринадцатым ударом.", "note_inherited", "inherited_message_read");
            When(note, "inherit_" + m.id.Substring(4));
            OnDesk(workdesk, note);
        }
        VisitStage();

        // Газета из завтра: появляется, когда Элеонора её приносит. На снимке потом проступает констебль.
        var news = Thing("Газета", new Vector3(2.9f, 0, 1.2f), new Vector3(0.42f, 0.05f, 0.52f), Sheet("newspaper", "D8D0BC", 0.38f, 0.48f));
        Use(news, Kind.Inspect, "Завтрашняя газета", "Осмотреть газету", ItemDb.Items["doc_future_newspaper"].description + "\n\nНа снимке у переулка — только вы.", "doc_future_newspaper", "future_newspaper_examined");
        // Столик стоит с самого начала: газету на него кладёт Элеонора.
        var stand = Group("Газетный столик", news.transform.position);
        foreach (var part in new[] { "Stand", "Table" }) news.transform.Find(part).SetParent(stand.transform, true);
        When(news, "eleanor_met");
        var constable = Decor("Констебль на снимке", new Vector3(2.98f, 0.99f, 1.3f), new Vector3(0.03f, 0.012f, 0.08f), Mat("PhotoInk", "1C2438", 0.2f));
        When(constable, "photo_changed");

        var eleanor = Eleanor("Элеонора", new Vector3(-1.2f, 0, 5.4f), 150);
        Use(eleanor, Kind.Talk, "Элеонора Уорд", "Поговорить с Элеонорой", target: "eleanor_office");
        When(eleanor, "eleanor_met", "london_reached");

        var board = Group("Доска пропавших", new Vector3(-4.75f, 0, 4.1f));
        var cork = Node("Cork", new Vector3(-4.86f, 1.95f, 4.1f), 90, board.transform);
        Solid(cork, Vector3.zero, new Vector3(2.2f, 1.6f, 0.15f));
        B(cork, Vector3.zero, new Vector3(2.2f, 1.6f, 0.08f), Surface("Cork", "fabric", "9A7250", 0.4f, 0.05f));
        Frame(cork, 2.2f, 1.6f, 0.09f, 0.1f, darkwood);
        Clippings(cork, 2.05f, 1.45f, 0.048f, 8);
        Spot(cork, new Vector3(0, 1.15f, 0.7f), (cork.forward * -0.6f + Vector3.down).normalized, "FFC98A", 3.5f, 2.2f, 80, false);
        B(cork, new Vector3(0, 1.02f, 0.12f), new Vector3(0.7f, 0.07f, 0.1f), brass);
        // Заголовок на своей дощечке над лампой доски.
        B(cork, new Vector3(0, 1.31f, 0.05f), new Vector3(1.2f, 0.25f, 0.04f), darkwood, null, 0.02f);
        B(cork, new Vector3(0, 1.31f, 0.075f), new Vector3(1.1f, 0.18f, 0.02f), soot);
        var heading = Text("ПРОПАВШИЕ", cork.TransformPoint(new Vector3(0, 1.31f, 0.095f)), "D9B66A").transform;
        heading.rotation = Quaternion.Euler(0, -90, 0);
        heading.localScale = Vector3.one * 0.4f;
        heading.SetParent(cork, true);
        Use(board, Kind.Echo, "Эхо: карточка пропавшей", "Рассмотреть зачёркнутую карточку",
            "Чернила поднимаются над бумагой. Призрачная рука — ваша рука — выводит: «Элеонора Уорд, Блекфраерс-лейн».\n\nТа же ошибка в названии улицы, что и в некрологе. Вы уже расследовали её исчезновение.",
            "card_eleanor", "missing_card_found", Need("letter_read", "watch_taken"), "Обычная доска с карточками пропавших. Одно имя зачёркнуто.", echo: "card");

        // Доска улик уже есть в модели: поверх неё только область взаимодействия.
        var clues = Group("Доска", new Vector3(-3.05f, 0, 7.85f));
        Solid(Node("Cork", new Vector3(-3.05f, 2.2f, 7.84f), 0, clues.transform), Vector3.zero, new Vector3(3f, 1.9f, 0.2f));
        Use(clues, Kind.Board, "Доска расследования", "Открыть доску расследования");

        var table = Thing("Стол улучшений", new Vector3(-3.7f, 0, 5.9f), new Vector3(0.52f, 0.2f, 0.46f), Workings);
        Use(table, Kind.Upgrades, "Механизм часов", "Улучшить временные способности");
        Anchor(new Vector3(3.2f, 0, 6.6f));

        // Стук в дверь: точки перед дверью, по очереди.
        var knock1 = Zone("Первый стук", new Vector3(4.1f, 0, 4), new Vector3(0.6f, 2.2f, 2.6f), "FFC98A");
        Use(knock1, Kind.Talk, "Дверь", "Открыть дверь", target: "door_knock1");
        When(knock1, "letter_read", "eleanor_met");
        var knock2 = Zone("Второй стук", new Vector3(4.1f, 0, 4), new Vector3(0.6f, 2.2f, 2.6f), "FFC98A");
        Use(knock2, Kind.Talk, "Дверь", "Подойти к двери", target: "door_knock2");
        When(knock2, "photo_changed", "second_knock_answered");
        // Запотевшее стекло в узком окне рядом с дверью: на нём и остаётся отпечаток.
        var fog = Group("Запотевшее стекло", new Vector3(4.95f, 0, 1.75f)).transform;
        Quad(fog, new Vector3(0.01f, 1.55f, 0), 0.62f, 1.24f, Transparent("FogGlass", "Universal Render Pipeline/Lit", new Color(0.42f, 0.55f, 0.66f, 0.62f)), Rot(0, -90, 0), "Glass");
        foreach (var side in new[] { -1, 1 })
        {
            Decor("Glass frame", new Vector3(4.95f, 1.55f + side * 0.66f, 1.75f), new Vector3(0.09f, 0.08f, 0.78f), darkwood, fog);
            Decor("Glass frame", new Vector3(4.95f, 1.55f, 1.75f + side * 0.35f), new Vector3(0.09f, 1.24f, 0.08f), darkwood, fog);
        }
        var palm = Zone("Отпечаток ладони", new Vector3(4.45f, 0, 1.75f), new Vector3(0.5f, 2.2f, 0.9f), "6FC4EA");
        Quad(palm.transform, new Vector3(0.48f, 1.55f, 0), 0.34f, 0.46f, Overlay("Palm", "palm", new Color(0.82f, 0.94f, 1f, 0.95f), false), Rot(0, -90, 0));
        Point(palm.transform, new Vector3(-0.1f, 1.5f, 0), "6FC4EA", 1.6f, 0.45f).gameObject.AddComponent<Flicker>().amount = 0.1f;
        Use(palm, Kind.Echo, "Эхо: отпечаток ладони", "Коснуться отпечатка (эхо)",
            "Стекло холодеет. В коридоре проступает Элеонора — промокшая, запыхавшаяся, из прошлой ночи. Она успела добежать до двери перед самым сбросом и прижала ладонь к стеклу: «Здесь уже тринадцать…»\n\nОна гаснет. Эхо помнит то, что мир забыл.",
            flag: "corridor_echo_seen", echo: "palm", requires: Need("watch_taken"), locked: "Отпечаток холоден. Карманные часы на столе идут назад: возьмите их.");
        When(palm, "second_knock_answered", "corridor_echo_seen");
        // Стоит у самого стекла, справа от того, кто касается: слева её закрывала бы спина Артура.
        Ghost("Элеонора прошлой ночи", new Vector3(4.55f, 0, 1.05f), 35, true, "seen_palm");

        var door = Door("Дверь на улицу", new Vector3(5, 0, 4), "exit", true);
        Use(door, Kind.Door, "Дверь на улицу", "Выйти на улицу", target: "London", requires: Need("corridor_echo_seen", "watch_taken", "revolver_taken"),
            locked: "Ещё рано. Письмо, стук в дверь, часы и револьвер: сначала разберитесь, что происходит в кабинете.");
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
        foreach (var shine in Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.transform.parent && l.transform.parent.name.StartsWith("Light_Warm") && l.transform.position.y > 2.5f)
            .OrderBy(l => l.transform.position.z).Take(8).ToArray()) Swarm(shine.transform.position); // мотыльки у фонарей
        Litter(new Vector3(3.2f, 0, -1.4f), new Vector3(-2f, 0.17f, 4f), new Vector3(1.6f, 0.17f, 9f), new Vector3(-1f, 0.17f, 15f), new Vector3(2.4f, 0.17f, 21f), new Vector3(0, 0.17f, 31f));
        Fog(new Vector3(0, 0.9f, 16), new Vector3(13, 0.8f, 40), 22);
        foreach (var z in new[] { 2f, 22f })
        {
            var rain = Group("Rain sound", new Vector3(0, 2, z)).AddComponent<Emitter>();
            rain.kind = "rain";
            rain.volume = 0.5f;
            rain.range = 18;
        }

        var back = Door("Дверь кабинета", new Vector3(6.45f, 0.15f, -2), "office", true);
        Use(back, Kind.Door, "Кабинет", "Вернуться в кабинет", target: "Office");

        // ---------- Глава I: убийство, которого ещё не было ----------
        // Разбитый фонарь и констебль Хейл.
        BrokenLamp(new Vector3(-5.5f, 0.15f, 9));
        var hale = Constable("Констебль Хейл", new Vector3(-2.4f, 0, 10.5f));
        Use(hale, Kind.Talk, "Констебль Эдвард Хейл", "Поговорить с констеблем", target: "hale");
        Walks(hale, new Vector3(-2.4f, 0, 16.5f), 0.85f);
        Manner(hale, "heavy");
        var witness = Witness("Свидетель из петли", new Vector3(2.3f, 0, 12.5f), 0, false);
        Use(witness, Kind.Talk, "Свидетель из петли", "Выслушать свидетеля", target: "street_witness");
        Walks(witness, new Vector3(2.3f, 0, 4.5f), 0.6f);
        var lamp = EchoMark("Эхо у фонаря", new Vector3(-3.3f, 0, 8.6f));
        Use(lamp, Kind.Echo, "Эхо у разбитого фонаря", "Увидеть эхо (прошлая ночь)",
            "Дождь замирает. Прошлая ночь: выстрел — и фонарь брызжет стеклом. Хейл бежит к площади. Бьёт колокол. Потом — ещё один хлопок, и Хейл оборачивается к северным воротам, где стоит человек в вашем пальто.\n\nДорожка записана в журнал (J, «Хронология»).",
            "echo_lamp", "lamp_echo_seen", Need("hale_testimony_collected", "eleanor_testimony_collected"), "Часы дрожат, но не знают, что искать. Сначала выслушайте обоих: Хейла и Элеонору.", echo: "lamp");
        Echoes("Фигуры у фонаря", new Vector3(-3.2f, 0, 12.8f), "seen_lamp", "прошлая ночь");

        var eleanor = Eleanor("Элеонора", new Vector3(3.6f, 0, 15), -100);
        Use(eleanor, Kind.Talk, "Элеонора Уорд", "Поговорить с Элеонорой", target: "eleanor_london");

        // Соборная арка: второе эхо и сведение дорожек.
        Arch(new Vector3(0, 0, 19.5f), 3.2f, 4.4f);
        PassageStage(new Vector3(0, 0, 19.5f));
        var arch = EchoMark("Эхо у арки", new Vector3(2f, 0, 18.4f));
        Use(arch, Kind.Echo, "Эхо у соборной арки", "Увидеть эхо (эта ночь)",
            "Эта ночь. Вы и Элеонора под аркой. Бьёт колокол. Элеонора тянется к нише в камне и дёргает правый рычаг. Под собором глухо хлопает заслонка.\n\nДорожка записана в журнал (J, «Хронология»).",
            "echo_arch", "arch_echo_seen", Need("hale_testimony_collected", "eleanor_testimony_collected"), "Часы дрожат, но не знают, что искать. Сначала выслушайте обоих: Хейла и Элеонору.", echo: "arch");
        Ghost("Элеонора этой ночи", new Vector3(3.2f, 0, 19.6f), -90, true, "seen_arch");
        var sync = Zone("Сведение эхо", new Vector3(-1.6f, 0, 18.4f), new Vector3(1.2f, 1.6f, 1.2f), "E3C27E");
        Use(sync, Kind.Puzzle, "Сопоставить эхо", "Совместить эхо по удару колокола", target: "sync:street",
            locked: "Нужны обе дорожки прошлого: эхо у разбитого фонаря и эхо у арки.");

        // Северные ворота: маршрут Хейла. Решётка закрыта долго, открыта на миг.
        Anchor(new Vector3(-3.3f, 0, 23));
        var gate = Portcullis("north_gate", 27, 7, 3.6f);
        GateArch(27);
        var passage = Crossing(gate.gameObject, gate, new Vector3(0, 0.05f, 24.5f), 26.3f, 27.7f, 1, true, "gate_passed",
            "Решётка закрыта. Сбоку висит аварийная цепь: потяните за неё (E).");
        gate.waits = true; // сама не ходит: поднимает её цепь
        Threshold(passage, 26.25f, 26.8f, 1.55f, 0.16f);
        var chain = Zone("Аварийная цепь", new Vector3(2.3f, 0, 26.2f), new Vector3(0.8f, 2.4f, 0.6f), "D9B66A");
        Chain(chain.transform, new Vector3(0, 3.2f, 0.25f), 2.6f).gameObject.AddComponent<ChainPull>().mechanism = "north_gate";
        Use(chain, Kind.Mechanism, "Аварийная цепь", "Поднять решётку", "Цепь идёт тяжело. Решётка с грохотом поднимается и встаёт на зубец: путь открыт.", flag: "gate_opened",
            requires: Need("alibi_reconstructed"), locked: "Поднимать решётку пока незачем: сначала выясните, чьим показаниям верить. Соберите оба эха, совместите их и сделайте вывод об алиби: журнал (J), вкладка «Хронология».",
            target: "raise:north_gate");
        var hint = chain.AddComponent<ChainHint>();
        hint.gate = gate;
        hint.needFlag = "alibi_reconstructed";
        When(Ghost("Двойник за решёткой", new Vector3(0.5f, 0, 31), 180), "alibi_reconstructed", "gate_opened");
        var keys = Thing("Связка ключей", new Vector3(-2.2f, 0, 31), new Vector3(0.3f, 0.06f, 0.2f), Shard("D9B66A"));
        Use(keys, Kind.Inspect, "Связка ключей", "Подобрать ключи",
            "Двойник исчез в тумане, но обронил связку. Бирка 1: адрес часовой мастерской. Бирка 2: «Лечебница, камера 13».", "keys_bundle", "workshop_key_found");
        When(keys, "gate_opened", "workshop_key_found");

        // Посыльный часовщика: ложный подозреваемый.
        var messenger = Person("Человек в бордовом пальто", new Vector3(3.2f, 0, 33.5f), -140, body => Figured(body, Dressed("6E1F2A", "2A2024", true)));
        Use(messenger, Kind.Talk, "Человек в бордовом пальто", "Окликнуть", target: "messenger");
        When(messenger, "workshop_key_found", "messenger_met");
        Manner(messenger, "nervous");

        var workshop = Door("Дверь мастерской", new Vector3(-6.68f, 0.15f, 31), "workshop", true);
        Use(workshop, Kind.Door, "Мастерская часовщика", "Открыть дверь мастерской", target: "Clockmaker", requires: Need("workshop_key_found"),
            locked: "Заперто. Ключа у вас нет. Хейл видел вас у северных ворот — пройдите его маршрутом.");
        var asylum = Door("Дверь лечебницы", new Vector3(6.45f, 0.15f, 5), "asylum", true);
        Use(asylum, Kind.Door, "Заброшенная лечебница", "Войти в лечебницу", target: "Asylum", requires: Need("doppel_plate_echo_seen"),
            locked: "В связке есть ключ от камеры 13 этой лечебницы. Но сначала — мастерская.");
    }

    // Контур по краю столешницы: тонкая яркая линия и мягкое сияние вокруг неё.
    static void Outline(GameObject owner, Vector3 centre, float width, float depth)
    {
        var glow = owner.AddComponent<FocusGlow>();
        glow.target = owner.GetComponent<Interactable>();
        glow.lines = new LineRenderer[2];
        for (var i = 0; i < 2; i++)
        {
            var line = Group(i == 0 ? "Outline" : "Outline glow", centre).AddComponent<LineRenderer>();
            line.transform.SetParent(owner.transform, true);
            line.useWorldSpace = true;
            line.loop = true;
            line.positionCount = 4;
            line.numCornerVertices = 3;
            line.sharedMaterial = Transparent(i == 0 ? "FocusLine" : "FocusHalo", "Universal Render Pipeline/Unlit", new Color(1f, 0.76f, 0.3f, i == 0 ? 0.95f : 0.22f));
            line.shadowCastingMode = ShadowCastingMode.Off;
            var x = new Vector3(width / 2, 0, 0);
            var z = new Vector3(0, 0, depth / 2);
            line.SetPositions(new[] { centre - x - z, centre + x - z, centre + x + z, centre - x + z });
            line.enabled = false;
            glow.lines[i] = line;
        }
    }

    // Раскрытый ящичек с патронами: подбирается, если пройти рядом.
    static void Ammo(string id, Vector3 floor)
    {
        var root = Group("Патроны " + id, floor);
        root.AddComponent<AmmoBox>().rewardId = "ammo:" + id;
        B(root.transform, new Vector3(0, 0.09f, 0), new Vector3(0.42f, 0.18f, 0.28f), darkwood, null, 0.02f);
        B(root.transform, new Vector3(0, 0.185f, 0), new Vector3(0.36f, 0.01f, 0.22f), iron);
        for (var x = 0; x < 3; x++)
            for (var z = 0; z < 2; z++)
                L(root.transform, new Vector3(-0.1f + x * 0.1f, 0.19f, -0.05f + z * 0.1f), brass, 10, P(0.028f, 0), P(0.028f, 0.09f), P(0.018f, 0.12f), P(0, 0.135f));
        Glint(root.transform, new Vector3(0, 0.55f, 0), "FFD79A");
    }

    static void Storm(Vector3 at)
    {
        var flash = Group("Lightning", at).AddComponent<Light>();
        flash.type = LightType.Point;
        flash.color = new Color(0.75f, 0.84f, 1f);
        flash.range = 11f;
        flash.intensity = 0f;
        flash.gameObject.AddComponent<Lightning>();
    }

    static void Rain(Vector3 at, Vector3 area, float rate = 1000)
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
        emission.rateOverTime = rate;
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
        renderer.maxParticleSize = 0.0035f; // капля у самой камеры не превращается в голубую палку
        renderer.sharedMaterial = rainMat;
    }

    static void Clockmaker()
    {
        Sky("17130F", "63503F", 0.019f, 0.2f);
        Hall(0, 52, 6, boards, brick, 4.5f);
        var workshopHall = Environment("Workshop", new Vector3(0, 0, 52.8f), "Rain"); // передняя стена модели толщиной 0,8 за стеной зала
        Hole(workshopHall, "Walls", new Bounds(new Vector3(0, 1.75f, 52.4f), new Vector3(3.2f, 3.5f, 1.4f)));
        Rain(new Vector3(0, 13f, 82f), new Vector3(15f, 0.5f, 8f), 600); // за большим окном
        foreach (var (x, y, z) in new[] { (-4f, 4f, 56f), (4f, 4f, 62f), (-3f, 5f, 69f) }) Glow(new Vector3(x, y, z), "FFB45E", 13, 2.1f, z == 62);
        Glow(new Vector3(0, 6, 73), "9FC0F0", 16, 2.6f);
        foreach (var x in new[] { -3f, 3f }) Beam(new Vector3(x, 8.5f, 79f), new Vector3(x * 0.4f, 0, 63f), 2.5f, 5f, "7E9CD0", 0.38f);
        Cross(0, 6, brick, 4.5f);
        Spawn(new Vector3(0, 0.05f, 2));
        foreach (var (x, z) in new[] { (-5.6f, 20f), (5.6f, 36f), (-5.6f, 49f) }) // пар из труб
            Particles("Pipe steam", new Vector3(x, 0.35f, z), new Vector3(0.1f, 0.1f, 0.15f), 14, 2.2f, 0.18f, 0.55f, new Vector3(-Mathf.Sign(x) * 0.3f, 0.34f, 0), steam);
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
        Barrel(new Vector3(5.55f, 0, 51.1f));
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
        var exit = Door("Выход", new Vector3(0, 0, 0.2f), "exit");
        Use(exit, Kind.Door, "Улица", "Выйти на улицу", target: "London");

        // Комната 1: вход охраняет четырёхглазый Пожиратель. id прежний: по нему сюжет открывает перемотку.
        Anchor(new Vector3(-4.5f, 0, 3));
        Ammo("clockmaker_1", new Vector3(4.2f, 0, 4.5f));
        Ammo("clockmaker_2", new Vector3(4.4f, 0, 30.5f));
        Ammo("clockmaker_3", new Vector3(4.2f, 0, 54.5f));
        Enemy("time_eater", "faceless_1", new Vector3(0, 0, 10));
        Cross(14, 6, brick, 4.5f);
        Gate(14, "faceless_defeated", "Решётка 1");

        // Комната 2: лезвия (замедление) и шестерня с просветом (остановка).
        Anchor(new Vector3(4.5f, 0, 15.6f));
        for (var b = 0; b < 3; b++)
        {
            var blade = Group("Лезвие", new Vector3(0, 1f, 16.8f + b * 1.5f));
            var steel = Surface("GearIron", "metal", "A29C94", 0.9f, 0.52f, 1f, 0.42f);
            L(blade.transform, Vector3.zero, steel, 24, P(0, -0.05f), P(0.52f, -0.02f), P(0.58f, 0), P(0.52f, 0.02f), P(0, 0.05f)).transform.localRotation = Rot(90, 0, 0);
            L(blade.transform, Vector3.zero, brass, 14, P(0, -0.1f), P(0.13f, -0.08f), P(0.13f, 0.08f), P(0, 0.1f)).transform.localRotation = Rot(90, 0, 0);
            BladeMounts(blade.transform, 16.8f + b * 1.5f);
            var teeth = Node("Teeth", blade.transform.position, 0, blade.transform);
            for (var k = 0; k < 10; k++) B(teeth, Rot(0, 0, k * 36) * new Vector3(0, 0.55f, 0), new Vector3(0.13f, 0.13f, 0.025f), iron, Rot(0, 0, k * 36 + 45), 0);
            teeth.gameObject.AddComponent<Spinner>().speed = new Vector3(0, 0, 220);
            var trap = blade.AddComponent<Trap>();
            trap.travel = new Vector3(4.6f, 0, 0);
            trap.speed = 2.6f + b * 0.6f;
        }
        var bladesLine = Group("Лезвия пройдены", new Vector3(0, 0, 20.8f)).AddComponent<FlagLine>();
        bladesLine.z = 20.8f;
        bladesLine.flag = "blades_passed";
        Decor("Danger line", new Vector3(0, 0.012f, 16f), new Vector3(12, 0.024f, 0.2f), wine);
        Cross(24, 6, brick, 4.5f);
        // Ступица выше головы: сквозь просвет проходят, а не продираются.
        var wheelIron = Surface("GearIron", "metal", "A29C94", 0.9f, 0.52f, 1f, 0.42f);
        var wheel = Wheel("gear_wheel", new Vector3(0, 2.9f, 23.5f), 3.3f, 1.3f, wheelIron);
        wheel.gameObject.AddComponent<FlagRaise>().flag = "gear_passed";
        var gate = Crossing(wheel.gameObject, wheel, new Vector3(0, 0.05f, 21.6f), 23f, 24.6f, 2, false, "gear_passed",
            "Спицы шестерни отбрасывают вас. Замедлите её (C), дождитесь просвета внизу и остановите время (Q).");
        WheelMounts(wheel, 23.8f, 4.5f, wheelIron);
        Threshold(gate, 23.03f, 23.7f);
        Group("Камера под ступицей", new Vector3(0, 0, 23.5f)).AddComponent<CameraDuck>();
        foreach (var s in new[] { -1, 1 }) Sconce(new Vector3(s * 4.75f, 2.55f, 23.77f), Vector3.back, 7.5f, 1.35f);
        Glow(new Vector3(0, 4.05f, 21.7f), "FFC892", 6.5f, 1.15f); // мягкий отсвет на лицевой стороне колеса
        Glow(new Vector3(0, 2.4f, 27.2f), "5FA8D8", 7f, 1.5f);     // холодный свет за проёмом: туда идти
        GapPlaque(new Vector3(4.75f, 1.45f, 23.77f), Vector3.back);
        Cross(28, 6, brick, 4.5f);

        // Комната 3: Часовой слышит шаги и охраняет привод.
        Anchor(new Vector3(-4.5f, 0, 30));
        Plate(new Vector3(3, 1.2f, 35), new Vector3(2.5f, 2.4f, 0.4f));
        Plate(new Vector3(-5.9f, 1.6f, 36), new Vector3(0.2f, 2.4f, 6f));
        Plate(new Vector3(5.9f, 1.6f, 36), new Vector3(0.2f, 2.4f, 6f));
        Enemy("clockwork", "clockwork_1", new Vector3(0, 0, 37));
        Cross(42, 6, brick, 4.5f);
        Gate(42, "armored_defeated", "Решётка 2");

        // Комната 4: противовес. Платформа проходит среднее положение слишком быстро.
        Anchor(new Vector3(4.5f, 0, 43.5f));
        var manual = Paper("Записка о приводе", new Vector3(3.8f, 0, 46));
        Use(manual, Kind.Inspect, "Записка о приводе", "Прочитать записку", ItemDb.Items["doc_drive_manual"].description, "doc_drive_manual", "drive_manual_read");
        var ramp = Box("Пандус", new Vector3(-3.6f, 0.55f, 45.6f), new Vector3(2.4f, 0.2f, 3.2f), boards);
        ramp.transform.rotation = Quaternion.Euler(-21, 0, 0);
        var lift = Group("Противовес", new Vector3(-3.6f, 1.05f, 48.6f));
        var deck = Node("Deck", lift.transform.position, 0, lift.transform);
        Solid(deck, Vector3.zero, new Vector3(2.4f, 0.3f, 2.4f));
        B(deck, Vector3.zero, new Vector3(2.4f, 0.3f, 2.4f), iron);
        B(deck, new Vector3(0, 0.16f, 0), new Vector3(2.3f, 0.02f, 2.3f), boards);
        Chain(deck, new Vector3(-1.1f, 3f, -1.1f), 2.8f);
        Chain(deck, new Vector3(1.1f, 3f, 1.1f), 2.8f);
        var liftLoop = Loop(lift, "lift", deck, new[] { new Vector3(0, -1.2f, 0), Vector3.zero, new Vector3(0, 1.2f, 0) },
            new[] { 2.4f, 0f, 2.4f }, new[] { 0.6f, 0.6f, 0.6f }, 1);
        liftLoop.tolerance = 0.25f;
        liftLoop.rewindSpeed = 0.3f;
        var ledge = Box("Уступ", new Vector3(-3.6f, 0.6f, 51.1f), new Vector3(2.4f, 1.2f, 2.4f), stone);
        Decor("Ledge rail", new Vector3(-2.45f, 1.6f, 51.1f), new Vector3(0.08f, 0.8f, 2.4f), brass, ledge.transform);
        var drive = Thing("Привод противовеса", new Vector3(-0.6f, 0, 46.2f), new Vector3(0.6f, 0.5f, 0.4f), ClockCase, 1.0f);
        Use(drive, Kind.Mechanism, "Привод противовеса", "Запустить привод: поднять платформу", target: "park:lift",
            locked: "Часы пока не умеют перематывать отдельный механизм. Прочтите записку у привода.");
        DriveWorks(new Vector3(-3.6f, 0, 48.6f), new Vector3(-0.6f, 0, 46.2f), 4.5f);
        var latch = Zone("Средний фиксатор", new Vector3(-1.6f, 0, 48.6f), new Vector3(0.8f, 1.6f, 0.8f), "D9B66A");
        Use(latch, Kind.Mechanism, "Средний фиксатор", "Закрепить платформу", "Защёлка входит в паз. Платформа встала вровень с уступом: путь к журналу открыт.",
            flag: "workshop_platform_fixed", target: "lock:lift",
            locked: "Платформа проскакивает фиксатор. Сначала запустите привод (E): он поднимет платформу вровень с уступом и удержит.");
        var journal = Paper("Журнал часовщика", new Vector3(-3.6f, 1.2f, 51.3f));
        Use(journal, Kind.Inspect, "Журнал часовщика", "Взять журнал", ItemDb.Items["doc_clockmaker_journal"].description, "doc_clockmaker_journal", "clockmaker_journal_found",
            Need("workshop_platform_fixed"), "Журнал лежит на уступе. Без платформы до него не добраться.");
        Cross(52, 6, brick, 4.5f);
        Gate(52, "clockmaker_journal_found", "Решётка 3");

        // Комната 5: приказ с вашей подписью, протокол привода и эхо двойника.
        var order = Paper("Заказ", new Vector3(3, 0, 57));
        Use(order, Kind.Inspect, "Заказ с вашей подписью", "Прочитать заказ", ItemDb.Items["doc_order_arthur"].description, "doc_order_arthur", "order_found");
        var protocol = Thing("Аварийный протокол", new Vector3(-3, 0, 57.4f), new Vector3(0.5f, 0.52f, 0.2f), ClockCase, 1.1f);
        Use(protocol, Kind.Inspect, "Аварийный протокол привода", "Сверить протокол",
            "Привод отбивает четыре удара, и на каждом в окошке встаёт пластина: КЛЮЧ. ЛУНА. (пусто). КОЛОКОЛ.\n\nНа крышке: «Аварийный протокол читать в обратном порядке». Третьей пластины нет — её вырвали.",
            "doc_protocol_partial", "archive_cipher_partial", Need("clockmaker_journal_found"), "Сначала журнал часовщика: без него знаки на приводе ничего не значат.");
        var plate = EchoMark("Эхо пластины", new Vector3(-3, 0, 59.8f));
        Use(plate, Kind.Echo, "Эхо: третья пластина", "Увидеть эхо",
            "Человек в вашем пальто вырывает третью пластину из привода. Его часы идут вперёд. Часовщик за его спиной торопливо переписывает знак на листок: «Ученику. Лечебница, камера 13».",
            flag: "doppel_plate_echo_seen", requires: Need("archive_cipher_partial"), locked: "Сначала сверьте протокол привода.", echo: "plate");
        Echoes("Двойник у привода", new Vector3(-3.6f, 0, 61), "seen_plate", "третья пластина");
        var helper = Eleanor("Элеонора", new Vector3(2.6f, 0, 60.5f), -120);
        Use(helper, Kind.Talk, "Элеонора Уорд", "Поговорить с Элеонорой", target: "eleanor_workshop");
        When(helper, "doppel_plate_echo_seen");
        Anomaly(new Vector3(-3.4f, 2.9f, 61.5f), 1.1f, "5CAFCF", true);
        var home = Door("Выход на улицу", new Vector3(0, 0, 75.7f), "exit");
        Use(home, Kind.Door, "К лечебнице", "Выйти на улицу", target: "London", requires: Need("doppel_plate_echo_seen"),
            locked: "Здесь ещё есть что узнать: протокол привода и то, что с ним случилось.").arrive = "Asylum"; // этот ход выводит к лечебнице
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
        Clear(ward, -7, -4, 8.4f, 10.8f);  // дверь северного крыла
        Clear(ward, -7, -1.6f, 30.5f, 40); // камера 13
        Spawn(new Vector3(0, 0.05f, 2));
        foreach (var z in new[] { 4, 10, 21, 27, 36 }) Glow(new Vector3(z % 2 == 0 ? -3 : 3, 3.4f, z), "9FD8C8", 11, 1.9f, z == 10 || z == 36);
        Glow(new Vector3(0, 9, 22), "B8D0F0", 18, 1.6f);
        foreach (var z in new[] { 8f, 23f, 37f }) Beam(new Vector3(1.6f, 9f, z), new Vector3(-1.2f, 0, z + 1.5f), 1.4f, 3.6f, "9CC4D8", 0.26f);
        Drip(new Vector3(-2.2f, 3.9f, 7.5f));
        Drip(new Vector3(2f, 3.9f, 24.5f));
        Fog(new Vector3(0, -1.6f, 15), new Vector3(13, 1.5f, 5), 10);
        foreach (var z in new[] { 8f, 27f, 36f }) Fog(new Vector3(0, 0.3f, z), new Vector3(12, 0.3f, 7), 4);
        var draft = Group("Draft", new Vector3(0, 0, 15)).AddComponent<Emitter>();
        draft.kind = "wind";
        draft.volume = 0.5f;
        draft.range = 20;

        var exit = Door("Выход", new Vector3(0, 0, 0.2f), "exit");
        Use(exit, Kind.Door, "Улица", "Выйти на улицу", target: "London");
        Anchor(new Vector3(-4.5f, 0, 5));

        // ---------- Глава III: ложный звонок ----------
        var log = Paper("Дежурный журнал", new Vector3(2.2f, 0, 4.4f));
        Use(log, Kind.Inspect, "Дежурный журнал", "Прочитать журнал", "«Северное крыло запирают на втором звонке, южное — на третьем».\n\nПодпись дежурного размыта, будто её писали много раз поверх.",
            "doc_duty_log", "duty_log_read");
        var pivot = Node("Маятник", new Vector3(0, 3.9f, 8.6f));
        var swing = Node("Swing", pivot.position, 0, pivot);
        Rod(swing, new Vector3(0, -1.1f, 0), 0.02f, 2.2f, brass);
        L(swing, new Vector3(0, -2.3f, 0), brass, 20, P(0, -0.2f), P(0.22f, -0.05f), P(0.22f, 0.05f), P(0, 0.2f)).transform.localRotation = Rot(90, 0, 0);
        BellFrame(swing.gameObject.AddComponent<Pendulum>(), pivot.position);
        WingFacades();
        var bells = Zone("Звонки", new Vector3(0, 0, 7.6f), new Vector3(1.4f, 1.6f, 0.8f), "E3C27E");
        Use(bells, Kind.Puzzle, "Маятник и звонки", "Прислушаться к звонкам",
            "Звонков было три. Но на втором и третьем маятник качнулся одинаково: один из звуков — эхо. Наблюдение записано в журнал (J).", target: "bells");
        var north = Door("Северное крыло", new Vector3(-6.75f, 0, 9.5f), "wing", true);
        Use(north, Kind.Puzzle, "Северное крыло", "Войти в северное крыло", target: "wing:north");
        Cross(11.6f, 7, plaster);
        Gate(11.6f, "asylum_bell_puzzle_solved", "Южное крыло");
        var south = Zone("Решётка южного крыла", new Vector3(0, 0, 10.9f), new Vector3(2.6f, 2f, 0.4f), "E3C27E");
        Use(south, Kind.Puzzle, "Южное крыло", "Толкнуть решётку южного крыла",
            "Настоящих звонков было два: северное крыло заперто, южное ещё открыто. Решётка поддаётся.", target: "wing:south");
        When(south, "", "asylum_bell_puzzle_solved");

        // Разрушенный мост через провал: локальная перемотка.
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
        Use(lever, Kind.Restore, "Локальная перемотка", "Перемотать мост", "Доски взлетают из темноты и встают на свои места. Мост снова цел. Остальной мир этого не заметил.",
            flag: "bridge_restored", locked: "Часы не умеют перематывать отдельную вещь. Этому учит привод в мастерской часовщика.");

        // Палата: Забытый охраняет редкое воспоминание.
        Enemy("forgotten", "forgotten_1", new Vector3(0, 0, 27));
        Ammo("asylum_1", new Vector3(3.2f, 0, 5.5f));
        Ammo("asylum_2", new Vector3(-3.4f, 0, 21f));
        Ammo("asylum_3", new Vector3(3f, 0, 29f));
        var lullaby = Thing("Колыбельная", new Vector3(-3.8f, 0, 29), Vector3.one * 0.38f, Shard("8966B5"));
        Use(lullaby, Kind.Inspect, "Редкое воспоминание", "Взять воспоминание", "Кто-то поёт ребёнку. Это воспоминание плотнее прочих: им можно вытащить человека из временной петли — или усилить часы.", "memory_lullaby", "rare_memory_found");
        When(lullaby, "", "rare_memory_found");
        var record = Thing("История болезни", new Vector3(3.8f, 0, 30), new Vector3(0.38f, 0.07f, 0.48f), Dossier(linen, false));
        Use(record, Kind.Inspect, "История болезни", "Прочитать", "«Камера 13. Ученик часовщика. Повторяет одну минуту. Приёмные часы: вчера».");
        Cross(31, 7, plaster);
        Anchor(new Vector3(4.8f, 0, 32.4f));

        // ---------- Камера 13: ученик в минутной петле ----------
        foreach (var z in new[] { 32.4f, 39.6f }) Grille("Cell bars", new Vector3(-4.3f, 1.5f, z), new Vector3(5.4f, 3f, 0.08f));
        // Фронт камеры сплошной: внутрь только через дверь, а дверь ходит вместе с петлёй.
        Grille("Cell front", new Vector3(-1.6f, 1.5f, 33.2f), new Vector3(0.08f, 3f, 1.6f));
        Grille("Cell front", new Vector3(-1.6f, 1.5f, 37.6f), new Vector3(0.08f, 3f, 4f));
        var call = Zone("Окликнуть ученика", new Vector3(-0.9f, 0, 38.4f), new Vector3(0.8f, 1.8f, 0.8f), "9FD8C8");
        Use(call, Kind.Talk, "Ученик часовщика", "Окликнуть ученика через решётку", target: "apprentice");
        var cellRoot = Group("Дверь камеры", new Vector3(-1.4f, 0, 34.8f));
        var slab = Node("Slab", cellRoot.transform.position, 0, cellRoot.transform);
        Solid(slab, new Vector3(0, 1.3f, 0), new Vector3(0.15f, 2.6f, 1.6f));
        CellDoor(slab);
        var cell = Loop(cellRoot, "cell_door", slab, new[] { Vector3.zero, new Vector3(0, 0, 1.7f) }, new[] { 2.6f, 0.9f }, new[] { 0.35f, 0.35f }, 1);
        cell.tolerance = 0.15f;
        var hold = Zone("Подпереть дверь", new Vector3(-0.6f, 0, 36.8f), new Vector3(0.8f, 1.8f, 0.8f), "D9B66A");
        Use(hold, Kind.Mechanism, "Дверь камеры", "Подпереть дверь стулом", "Вы ловите дверь и подпираете её стулом. Петля больше не захлопнет её.", flag: "cell_door_held",
            requires: Need("apprentice_met"), locked: "Дверь ходит вместе с петлёй. Сначала окликните ученика.", target: "raise:cell_door");
        PropChair(new Vector3(-1.25f, 0, 35.55f));

        var apprentice = BedWitness("Ученик часовщика", new Vector3(-5f, 0, 37.9f), 90);
        Use(apprentice, Kind.Talk, "Ученик часовщика", "Поговорить с учеником", target: "apprentice");
        When(Anomaly(new Vector3(-5f, 1.7f, 37.9f), 0.8f, "5CAFCF"), "", "apprentice_saved");
        CellDetails();
        WardDetails();
        var mattress = EchoMark("Эхо у матраса", new Vector3(-3.4f, 0, 38.4f));
        Use(mattress, Kind.Echo, "Эхо у матраса", "Увидеть эхо",
            "Ученик прячет листок под матрас — рука закрывает рисунок. Шаги. Звон упавшего подноса. Листок летит в печь.",
            flag: "cell_echo_mattress_seen", requires: Need("apprentice_met"), locked: "Сначала поговорите с учеником.", echo: "cell_mattress");
        Cabinet(new Vector3(-5.6f, 0, 33.6f), 90);
        var glass = EchoMark("Эхо в стекле", new Vector3(-4.4f, 0, 33.4f));
        Use(glass, Kind.Echo, "Эхо в стекле шкафа", "Увидеть эхо",
            "В стекле шкафа отражается та же минута с другой стороны. Звон подноса — и на миг в отражении виден рисунок на листке.",
            flag: "cell_echo_glass_seen", requires: Need("apprentice_met"), locked: "Сначала поговорите с учеником.", echo: "cell_glass");
        var tray = Zone("Упавший поднос", new Vector3(-2.6f, 0, 37.2f), new Vector3(0.9f, 0.8f, 0.9f), "9FD8C8");
        FallenTray(tray.transform, new Vector3(-2.6f, 0, 37.2f));
        Use(tray, Kind.Puzzle, "Упавший поднос", "Совместить эхо по звону подноса", target: "sync:tray",
            locked: "Нужны два эхо этой минуты: у матраса и в стекле шкафа.");
        var stove = Group("Печь", new Vector3(-5.2f, 0, 35.2f));
        Box("Stove body", new Vector3(-5.2f, 0.6f, 35.2f), new Vector3(0.9f, 1.2f, 0.9f), soot, stove.transform);
        var ash = Decor("Пепел", new Vector3(-5.2f, 1.22f, 35.2f), new Vector3(0.5f, 0.04f, 0.5f), Mat("Ash", "3A3633", 0.1f), stove.transform);
        var sheet = Decor("Листок с ключом", new Vector3(-5.2f, 1.25f, 35.2f), new Vector3(0.3f, 0.02f, 0.4f), Mat("Sheet", "E8E0CC", 0.2f), stove.transform);
        StoveWorks(stove.transform, new Vector3(-5.2f, 0, 35.2f));
        ArchiveKey(sheet.transform, new Vector3(-5.17f, 1.275f, 35.25f));
        var oven = stove.AddComponent<TemporalObject>();
        oven.objectId = "asylum_stove";
        oven.restored = sheet;
        oven.broken = ash;
        Use(stove, Kind.Restore, "Печь", "Перемотать печь", "Пепел собирается в листок, листок — в свёрток. Внутри ключ с биркой «Архив». Ученик прятал его вместе с копией протокола.",
            flag: "stove_restored", requires: Need("apprentice_echo_synchronized"), locked: "В печи только пепел. Сначала узнайте, что и когда туда бросили.");

        // Подменённый приказ: документ и его эхо.
        var orderDoc = Paper("Приказ о заключении", new Vector3(2.6f, 0, 34));
        Use(orderDoc, Kind.Inspect, "Приказ о заключении", "Прочитать приказ", "«Запереть камеру после моего ухода… ученика до моего возвращения». Подпись: А. Блэквуд. Подпись настоящая — ваша.",
            flag: "order_doc_seen");
        var orderEcho = EchoMark("Эхо приказа", new Vector3(3.8f, 0, 35.6f));
        Use(orderEcho, Kind.Echo, "Эхо приказа", "Увидеть эхо документа",
            "Тот же лист час назад: «Запереть камеру после моего ухода». Больше ничего. В стекле лампы отражается рука в вашем пальто — она дописывает строку свежими чернилами.",
            flag: "order_echo_seen", requires: Need("order_doc_seen"), locked: "Сначала прочитайте сам приказ.", echo: "order");
        var compare = Zone("Сравнить приказ", new Vector3(2.6f, 0, 36.4f), new Vector3(0.9f, 1.4f, 0.9f), "E3C27E");
        Use(compare, Kind.Puzzle, "Подменённый приказ", "Сопоставить состояния приказа", target: "question:order",
            requires: Need("order_echo_seen"), locked: "Нужно увидеть, каким был приказ раньше: эхо у документа.");

        Enemy("faceless", "time_eater_1", new Vector3(2.5f, 0, 33), "apprentice_echo_synchronized");
        var eleanor = Eleanor("Элеонора", new Vector3(2.6f, 0, 38.6f), -150);
        Use(eleanor, Kind.Talk, "Элеонора Уорд", "Поговорить с Элеонорой", target: "eleanor_asylum");
        When(eleanor, "archive_key_found");
        var archive = Door("Дверь архива", new Vector3(0, 0, 39.8f), "archive");
        Use(archive, Kind.Door, "Архив разрушенных линий", "Войти в архив", target: "Archive", requires: Need("archive_key_found"),
            locked: "Заперто. Ключ от архива у ученика часовщика… или там, куда он его бросил.");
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
        Litter(new Vector3(1.3f, 0, 0.9f), new Vector3(-2f, 0.02f, 6f), new Vector3(2.4f, 0.02f, 11f), new Vector3(-1.5f, 0.02f, 17f)); // листы приподнимает сквозняком
        PastStage(new Vector3(0, 0, 18.5f));
        Spawn(new Vector3(0, 0.05f, 2));
        foreach (var z in new[] { 4, 10, 16 }) Glow(new Vector3(0, 3.0f, z), "B9A0E8", 12, 2f, z == 10);
        Glow(new Vector3(0, 2f, 21), "7FD0F0", 7, 1.8f);
        Fog(new Vector3(0, 0.3f, 10), new Vector3(10, 0.3f, 17), 9);
        var clock = Group("Ticking", new Vector3(0, 3, 12)).AddComponent<Emitter>();
        clock.volume = 0.3f;
        clock.range = 14;
        var exit = Door("Назад", new Vector3(0, 0, 0.2f), "asylum");
        Use(exit, Kind.Door, "Лечебница", "Вернуться в лечебницу", target: "Asylum");
        Anchor(new Vector3(3.8f, 0, 3));

        // ---------- Глава IV: три газеты с одной датой ----------
        var papers = new[] { ("doc_news_dead", "news_dead_read", new Vector3(-3.5f, 0, 5.5f)), ("doc_news_fire", "news_fire_read", new Vector3(3.5f, 0, 7)), ("doc_news_dawn", "news_dawn_read", new Vector3(-3.5f, 0, 8.5f)) };
        foreach (var (item, flag, at) in papers)
        {
            var paper = Thing(ItemDb.Items[item].name, at, new Vector3(0.42f, 0.05f, 0.52f), News(flag));
            Pendant(at);
            Use(paper, Kind.Inspect, ItemDb.Items[item].name, "Прочитать газету", ItemDb.Items[item].description, item, flag);
        }
        var compare = Zone("Сравнить газеты", new Vector3(3.5f, 0, 9.6f), new Vector3(1f, 1.6f, 1f), "E3C27E");
        Use(compare, Kind.Puzzle, "Протоколы запуска", "Сравнить газеты с протоколами", target: "question:newspapers",
            requires: Need("news_dead_read", "news_fire_read", "news_dawn_read"), locked: "Сначала прочитайте все три газеты.");

        Pendant(new Vector3(3.5f, 0, 9.6f));

        // Сейф первого запуска: обратный код протокола.
        var safe = Thing("Сейф первого запуска", new Vector3(3.4f, 0, 15), new Vector3(0.5f, 0.52f, 0.2f), SafeCase, 1.1f);
        Pendant(new Vector3(3.4f, 0, 15));
        Use(safe, Kind.Puzzle, "Сейф первого запуска", "Ввести аварийный код", target: "cipher");
        var emily = Thing("Воспоминание Эмили", new Vector3(-3.5f, 0, 13), Vector3.one * 0.36f, Shard("F2E6C8"));
        Use(emily, Kind.Memory, "Последнее воспоминание Эмили", "Коснуться воспоминания", item: "memory_emily", flag: "emily_memory_found",
            requires: Need("first_launch_heard"), locked: "Воспоминание дрожит за стеклом. Сейф первого запуска держит его взаперти.");
        When(emily, "", "emily_memory_found");
        Drawing(null, new Vector3(-3.23f, 0.915f, 12.76f), Rot(-90, 150, 0));
        var medical = Thing("Медицинская карта", new Vector3(-3.5f, 0, 16), new Vector3(0.38f, 0.07f, 0.48f), Dossier(linen, false));
        Use(medical, Kind.Inspect, "Медицинская карта", "Прочитать карту", "Пациент: Артур Блэквуд. Дат смерти несколько, и все разные. Последняя запись: «Дочь — Эмили, 7 лет. Скарлатина»." );
        var letters = Paper("Письма", new Vector3(3.2f, 0, 17.4f));
        Use(letters, Kind.Inspect, "Письма самому себе", "Прочитать письма", "Десятки писем одним почерком, все начинаются одинаково: «Впусти Элеонору…». Перед каждым сбросом вы оставляли себе одно и то же. Пока однажды не дописали что-то новое.");

        var cathedral = Door("Спуск", new Vector3(0, 0, 19.8f), "cathedral");
        Use(cathedral, Kind.Door, "Подземный собор", "Спуститься в собор", target: "Cathedral", requires: Need("first_launch_heard", "emily_memory_resolved"),
            locked: "Сначала запись первого запуска (сейф) и решение о последнем воспоминании Эмили.");
    }

    static void Cathedral()
    {
        Sky("171120", "86759A", 0.011f, 0.65f);
        var nave = Environment("Cathedral");
        foreach (var (x, z) in new[] { (-3.8f, 10f), (3.8f, 14f), (-3.8f, 22f), (3.8f, 28f) }) // искры свечей
            Particles("Candle sparks", new Vector3(x, 1.7f, z), new Vector3(0.9f, 0.6f, 0.9f), 9, 3.2f, 0.012f, 0.028f, new Vector3(0, 0.22f, 0), spark);
        Clear(nave, 5.8f, 11, 3, 16);   // площадка второго якоря и пандус
        Clear(nave, 5.5f, 11, 20, 25);  // место Элеоноры
        Spawn(new Vector3(0, 0.05f, 3));
        foreach (var z in new[] { 7.6f, 19.6f, 31.6f })
            foreach (var x in new[] { -4.4f, 4.4f })
                Glow(new Vector3(x, 2.6f, z), z > 19 && z < 20 ? "B49AE0" : "FFC27A", 12, 2.2f);
        Glow(new Vector3(0, 7, 15), "9C86C8", 18, 1.8f, true);
        Glow(new Vector3(0, 11, 44), "FFE6B8", 22, 3f);
        foreach (var z in new[] { 9f, 17f, 27f })
            foreach (var s in new[] { -1f, 1f }) Beam(new Vector3(s * 10.4f, 7.5f, z), new Vector3(s * 3.6f, 0, z - 2.5f), 1.4f, 3.4f, "8E9CE0", 0.32f);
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
        foreach (var (x, z) in new[] { (-9, 5), (-9, 31), (9, 31) }) Anchor(new Vector3(x, 0, z));
        var exit = Door("Назад", new Vector3(0, 0, 0.2f), "archive");
        Use(exit, Kind.Door, "Архив", "Вернуться в архив", target: "Archive");

        // ---------- Финал: пробный запуск ----------
        var gear = Wheel("trial_gear", new Vector3(-6.5f, 3.2f, 26.5f), 2.4f, 1.4f, soot);
        Decor("Метка протокола", new Vector3(-6.5f, 0.5f, 26.2f), new Vector3(0.5f, 0.5f, 0.05f), Mat("ProtocolMark", "E3C27E", 0.3f, 0f, 1.2f));
        Text("ПЕСОЧНЫЕ ЧАСЫ", new Vector3(-6.5f, 0.15f, 26.1f), "E3C27E").transform.localScale = Vector3.one * 0.6f;
        Symbol(Node("Знак", new Vector3(-6.5f, 0.5f, 26.16f), 180), Vector3.zero, "hourglass", 0.4f, soot, coal);
        TrialShutter(new Vector3(-3.2f, 0, 29.08f));
        var marks = Zone("Метки шестерён", new Vector3(-5f, 0, 24), new Vector3(1f, 1.6f, 1f), "E3C27E");
        Use(marks, Kind.Puzzle, "Пробный запуск", "Сверить метки шестерни с протоколом",
            "Просвет шестерни встал над знаком «Песочные часы». Левая заслонка с лязгом приоткрывается: за ней что-то тяжёлое, с клеймом часовщика.",
            target: "trial", locked: "Просвет шестерни проскакивает мимо знака протокола. Остановите время (Q), когда просвет окажется внизу, над знаком, и сверьте.");
        var latch = Thing("Правая защёлка", new Vector3(6.5f, 0, 26), new Vector3(0.5f, 0.52f, 0.2f), LeverCase(true), 1.1f);
        Use(latch, Kind.Inspect, "Правая защёлка", "Осмотреть правую защёлку",
            "На защёлке правого рычага — тот же завиток, что в свежих чернилах подменённого приказа. Его поставил Первый Артур. Правый рычаг не тормозит машину: он запускает сброс.",
            flag: "right_lever_identified");
        var brake = Thing("Настоящий тормоз", new Vector3(-3.2f, 0, 29.6f), new Vector3(0.4f, 0.9f, 0.3f), LeverCase(false), 0.5f);
        Use(brake, Kind.Inspect, "Настоящий тормоз", "Осмотреть рычаг за левой заслонкой",
            "За левой заслонкой — тяжёлый рычаг с клеймом часовщика. Настоящий тормоз.\n\nИз тени машины выходит человек в вашем пальто.",
            flag: "true_brake_found", requires: Need("trial_gear_stopped"), locked: "Левая заслонка закрыта. Сначала пробный запуск: сверьте метки шестерни.");
        var eleanor = Eleanor("Элеонора", new Vector3(7.2f, 0, 22.5f), -110);
        Use(eleanor, Kind.Talk, "Элеонора Уорд", "Поговорить с Элеонорой", target: "eleanor_cathedral");

        // Первый Артур и три якоря. Второй стоит на площадке, к которой ведёт пандус: его он рушит.
        Enemy("doppelganger", "doppelganger", new Vector3(0, 0, 18), "true_brake_found");
        Ammo("cathedral_1", new Vector3(-3.6f, 0, 5.5f));
        Ammo("cathedral_2", new Vector3(3.6f, 0, 5.5f));
        Ammo("cathedral_3", new Vector3(-2.3f, 0, 12.5f));
        Ammo("cathedral_4", new Vector3(2.3f, 0, 12.5f));
        Group("BossAnchor1", new Vector3(-7, 0, 14));
        Box("BossPlatform", new Vector3(8.8f, 0.8f, 11), new Vector3(4, 1.6f, 4), stone);
        Group("BossAnchor2", new Vector3(9.4f, 1.6f, 12));
        Group("BossAnchor3", new Vector3(3.2f, 0, 26.5f));
        ThirdShutter(new Vector3(3.2f, 0, 25.4f), eleanor);
        Cover(new Vector3(-4.9f, 0, 18.5f), 14);
        Cover(new Vector3(4.9f, 0, 17.8f), -12);
        var ramp = Box("Пандус площадки", new Vector3(8.8f, 0.78f, 7.4f), new Vector3(2.4f, 0.2f, 3.6f), stone);
        ramp.transform.rotation = Quaternion.Euler(-25, 0, 0);
        var rubble = Group("Обломки пандуса");
        for (var i = 0; i < 6; i++)
            Decor("Rubble", new Vector3(8f + i % 3 * 0.8f, 0.15f, 6.2f + i / 3 * 1.2f), new Vector3(0.7f, 0.3f, 0.5f), stone, rubble.transform).transform.rotation = Quaternion.Euler(i * 17, i * 40, i * 9);
        var restore = Thing("Обломки площадки", new Vector3(6f, 0, 4.4f), new Vector3(0.5f, 0.3f, 0.34f), Support);
        var platform = restore.AddComponent<TemporalObject>();
        platform.objectId = "boss_platform";
        platform.startRestored = true;
        platform.restored = ramp;
        platform.broken = rubble;
        Use(restore, Kind.Restore, "Пандус площадки", "Перемотать пандус (локально)", "Камни взлетают и складываются в пандус. Площадка второго якоря снова доступна.",
            flag: "boss_platform_restored", locked: "Нужна локальная перемотка.");
        var off = Zone("Отключить якорь", new Vector3(8.8f, 1.6f, 11f), new Vector3(1.4f, 1.6f, 1.4f), "B9A0E8");
        Use(off, Kind.Puzzle, "Якорь II", "Отключить якорь", target: "anchor2");

        EndingStage(new Vector3(0, 0, 26.4f));

        var machine = Thing("Часовой механизм", new Vector3(0, 0, 28), new Vector3(0.66f, 0.95f, 0.66f), Mechanism, 1.2f);
        Use(machine, Kind.Final, "Настоящий тормоз", "Потянуть тормоз / сделать выбор");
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
        var exit = Door("Выход", new Vector3(0, 0, 0.2f), "exit");
        Use(exit, Kind.Door, "Выход с арены", "Выйти в меню", target: "Office");
        Navigation(name);
        Passages(name);
        Sources();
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

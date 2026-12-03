using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Kind = Interactable.Kind;

// Строит сцены локаций из кода. ПЕРЕЗАПИСЫВАЕТ сцены: после ручных правок в редакторе не запускать.
public static class SceneBuilder
{
    const string Scenes = "Assets/World/Locations";
    const string Materials = "Assets/World/Materials";
    const string Arenas = "Assets/Tests/Gameplay/Arenas";
    const string GameplayResources = "Assets/Gameplay/Resources";

    static Material coal, brick, cobble, wood, gold, paper, blue, wine, violet, grey, iron, glow, ghost, window, rainMat;

    [MenuItem("Thirteenth Hour/Пересобрать сцены (перезаписывает)")]
    public static void Build()
    {
        Directory.CreateDirectory(Scenes);
        Directory.CreateDirectory(Materials);
        Directory.CreateDirectory("Assets/World/NavMesh");
        AssetDatabase.Refresh();
        MakeMaterials();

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
        GameplayAssets();

        var list = new List<EditorBuildSettingsScene> { Entry($"{Scenes}/Main.unity") };
        foreach (var name in SaveSystem.Locations) list.Add(Entry($"{Scenes}/{name}.unity"));
        foreach (var name in Main.Arenas) list.Add(Entry($"{Arenas}/{name}.unity"));
        EditorBuildSettings.scenes = list.ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("СЦЕНЫ СОБРАНЫ");
    }

    static EditorBuildSettingsScene Entry(string path) => new EditorBuildSettingsScene(path, true);

    // ---------- материалы и примитивы ----------

    static void MakeMaterials()
    {
        coal = Mat("Coal", "111318");
        brick = Mat("Brick", "4A2E2A");
        cobble = Mat("Cobble", "2A3139", smooth: 0.75f);
        wood = Mat("Wood", "5A3E2B", smooth: 0.3f);
        gold = Mat("Gold", "B89758", smooth: 0.6f, metal: 0.8f);
        paper = Mat("Paper", "D7C5A1", emission: 0.25f);
        blue = Mat("Blue", "5CAFCF", emission: 2f);
        wine = Mat("Wine", "752E35");
        violet = Mat("Violet", "8966B5", emission: 1.2f);
        grey = Mat("Grey", "68747D");
        iron = Mat("Iron", "2C2F33", smooth: 0.5f, metal: 0.9f);
        glow = Mat("Glow", "FFD27A", emission: 3f);
        window = Mat("Window", "223A55", emission: 0.8f);
        ghost = Transparent("Ghost", "Universal Render Pipeline/Unlit", new Color(0.36f, 0.69f, 0.81f, 0.4f));
        rainMat = Transparent("Rain", "Universal Render Pipeline/Particles/Unlit", new Color(0.7f, 0.8f, 0.95f, 0.35f));
    }

    static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        return c;
    }

    static Material Asset(string name, string shader)
    {
        var path = $"{Materials}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(material, path);
        }
        return material;
    }

    static Material Mat(string name, string hex, float smooth = 0.15f, float metal = 0f, float emission = 0f)
    {
        var m = Asset(name, "Universal Render Pipeline/Lit");
        m.SetColor("_BaseColor", Hex(hex));
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        if (emission > 0)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", Hex(hex) * emission);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Transparent(string name, string shader, Color color)
    {
        var m = Asset(name, shader);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Surface", 1);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Group(string name, Vector3 at = default)
    {
        var go = new GameObject(name);
        go.transform.position = at;
        return go;
    }

    static GameObject Prim(PrimitiveType type, string name, Vector3 at, Vector3 size, Material mat, Transform parent = null, bool solid = true)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.position = at;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
        if (parent) go.transform.SetParent(parent, true);
        return go;
    }

    static GameObject Box(string name, Vector3 at, Vector3 size, Material mat, Transform parent = null, bool solid = true) =>
        Prim(PrimitiveType.Cube, name, at, size, mat, parent, solid);

    static void Lamp(Vector3 at, string hex, float range, float intensity, bool post = false)
    {
        var go = Group("Lamp", at);
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = Hex(hex);
        light.range = range;
        light.intensity = intensity;
        Prim(PrimitiveType.Sphere, "Flame", at, Vector3.one * 0.22f, glow, go.transform, false);
        if (post) Box("Post", new Vector3(at.x, at.y / 2, at.z), new Vector3(0.14f, at.y - 0.2f, 0.14f), iron, go.transform);
    }

    static GameObject Person(string name, Vector3 at, Material coat, Material skin = null)
    {
        var root = Group(name, at);
        var solid = skin == null;
        Prim(PrimitiveType.Capsule, "Coat", at + Vector3.up * 0.8f, new Vector3(0.6f, 0.8f, 0.45f), coat, root.transform, solid);
        Prim(PrimitiveType.Sphere, "Head", at + Vector3.up * 1.75f, Vector3.one * 0.34f, skin ? skin : paper, root.transform, false);
        Prim(PrimitiveType.Cylinder, "Brim", at + Vector3.up * 1.92f, new Vector3(0.56f, 0.02f, 0.56f), solid ? coal : coat, root.transform, false);
        Prim(PrimitiveType.Cylinder, "Crown", at + Vector3.up * 2.04f, new Vector3(0.32f, 0.12f, 0.32f), solid ? coal : coat, root.transform, false);
        root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        return root;
    }

    static GameObject Echoes(string name, Vector3 at, string showWhen, string stamp)
    {
        var root = Group(name, at);
        Person("Ghost A", at, ghost, ghost).transform.SetParent(root.transform, true);
        Person("Ghost B", at + new Vector3(1.3f, 0, 0.6f), ghost, ghost).transform.SetParent(root.transform, true);
        Text(stamp, at + new Vector3(0.6f, 2.6f, 0), "5CAFCF").transform.SetParent(root.transform, true);
        When(root, showWhen);
        return root;
    }

    static GameObject Text(string content, Vector3 at, string hex)
    {
        var go = Group("Label", at);
        var text = go.AddComponent<TextMesh>();
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.font = font;
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        text.text = content;
        text.anchor = TextAnchor.MiddleCenter;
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

    // Предмет на тумбе.
    static GameObject Thing(string name, Vector3 floor, Material mat, Vector3 size, float height = 0.9f)
    {
        var root = Group(name, floor);
        Box("Stand", floor + Vector3.up * height / 2, new Vector3(0.7f, height, 0.7f), wood, root.transform);
        Box("Object", floor + Vector3.up * (height + size.y / 2 + 0.01f), size, mat, root.transform);
        return root;
    }

    static GameObject Paper(string name, Vector3 floor) => Thing(name, floor, paper, new Vector3(0.4f, 0.04f, 0.5f));

    static void Anchor(Vector3 floor, string flag = "")
    {
        var root = Group("Anchor", floor);
        Prim(PrimitiveType.Cylinder, "Base", floor + Vector3.up * 0.15f, new Vector3(0.9f, 0.15f, 0.9f), iron, root.transform);
        var ring = Box("Crystal", floor + Vector3.up * 1.2f, Vector3.one * 0.4f, blue, root.transform);
        ring.AddComponent<Spinner>().speed = new Vector3(20, 60, 10);
        Lamp(floor + Vector3.up * 1.9f, "5CAFCF", 6, 1.5f);
        Use(root, Kind.Anchor, "Временной якорь", "Активировать временной якорь", flag: flag);
    }

    static GameObject Door(string name, Vector3 floor, bool sideways = false)
    {
        var size = sideways ? new Vector3(0.3f, 3.5f, 3f) : new Vector3(3f, 3.5f, 0.3f);
        var root = Group(name, floor);
        Box("Panel", floor + Vector3.up * 1.75f, size, wood, root.transform);
        Prim(PrimitiveType.Sphere, "Knob", floor + Vector3.up * 1.3f + (sideways ? new Vector3(-0.2f, 0, 0.7f) : new Vector3(0.7f, 0, floor.z > 1 ? -0.2f : 0.2f)),
            Vector3.one * 0.14f, gold, root.transform, false);
        Lamp(floor + Vector3.up * 3.2f + (sideways ? new Vector3(-0.6f, 0, 0) : new Vector3(0, 0, floor.z > 1 ? -0.6f : 0.6f)), "B89758", 6, 1.6f);
        return root;
    }

    // Преграда в проходе, исчезающая по сюжетному флагу.
    static void Gate(float z, string openWhen, string name)
    {
        var root = Group(name, new Vector3(0, 0, z));
        for (var x = -1.25f; x <= 1.26f; x += 0.5f)
            Box("Bar", new Vector3(x, 1.75f, z), new Vector3(0.14f, 3.5f, 0.14f), iron, root.transform);
        var blocker = root.AddComponent<BoxCollider>();
        blocker.center = Vector3.up * 1.75f;
        blocker.size = new Vector3(3f, 3.5f, 0.3f);
        root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        When(root, "", openWhen);
    }

    // Поперечная стена с проходом 3 м посередине.
    static void Cross(float z, float half, Material mat, float height = 4f)
    {
        var side = half - 1.5f;
        Box("Wall", new Vector3(-1.5f - side / 2, height / 2, z), new Vector3(side, height, 0.4f), mat);
        Box("Wall", new Vector3(1.5f + side / 2, height / 2, z), new Vector3(side, height, 0.4f), mat);
        if (height > 3.6f) Box("Lintel", new Vector3(0, (height + 3.5f) / 2, z), new Vector3(3f, height - 3.5f, 0.4f), mat);
    }

    static void Hall(float from, float to, float half, Material floor, Material wall, float height = 4f, bool roof = true)
    {
        var length = to - from;
        var middle = (from + to) / 2;
        Box("Floor", new Vector3(0, -0.25f, middle), new Vector3(half * 2, 0.5f, length), floor);
        Box("Wall L", new Vector3(-half - 0.2f, height / 2, middle), new Vector3(0.4f, height, length), wall);
        Box("Wall R", new Vector3(half + 0.2f, height / 2, middle), new Vector3(0.4f, height, length), wall);
        if (roof) Box("Ceiling", new Vector3(0, height + 0.15f, middle), new Vector3(half * 2 + 0.8f, 0.3f, length), wall);
    }

    static void EndWall(float z, float half, Material mat, float height = 4f) =>
        Box("End", new Vector3(0, height / 2, z), new Vector3(half * 2 + 0.8f, height, 0.4f), mat);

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
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Hex(ambient);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Hex(background);
        RenderSettings.fogDensity = fog;
        var go = Group("Moonlight");
        go.transform.rotation = Quaternion.Euler(55, -30, 0);
        var light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = Hex("8FA6C8");
        light.intensity = sun;
        light.shadows = LightShadows.Soft;
    }

    static void Scene(string name, System.Action fill)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        MakeMaterials();
        fill();
        if (name == "Clockmaker" || name == "Asylum" || name == "Cathedral") Navigation(name);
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

    static void MainScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = Group("Main");
        go.AddComponent<Main>();
        go.AddComponent<GameUI>();
        go.AddComponent<Sounds>();
        EditorSceneManager.SaveScene(scene, $"{Scenes}/Main.unity");
    }

    // Баланс редактируется в Inspector, поэтому существующий файл не перезаписываем.
    public static void GameplayAssets()
    {
        Directory.CreateDirectory(GameplayResources);
        AssetDatabase.Refresh();
        var config = $"{GameplayResources}/GameplayConfig.asset";
        if (AssetDatabase.LoadAssetAtPath<GameplayConfig>(config) == null)
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<GameplayConfig>(), config);
        var balance = AssetDatabase.LoadAssetAtPath<GameplayConfig>(config);
        Link(ref balance.revolverModel, "Weapons/Vanderbilt/Vanderbilt_M1879.fbx");
        Link(ref balance.ammoNormal, "Weapons/Vanderbilt/Ammo_Normal.fbx");
        Link(ref balance.ammoTemporal, "Weapons/Vanderbilt/Ammo_Temporal.prefab");
        Link(ref balance.ammoEcho, "Weapons/Vanderbilt/Ammo_Echo.prefab");
        EditorUtility.SetDirty(balance);
        AssetDatabase.SaveAssets();
        var path = $"{GameplayResources}/FxGhost.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) == null)
        {
            Transparent("Ghost", "Universal Render Pipeline/Unlit", new Color(0.36f, 0.69f, 0.81f, 0.4f));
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
        Sky("131A24", "4A4550", 0.012f, 0.25f);
        Hall(-5, 7, 5, wood, brick);
        EndWall(-5, 5, brick);
        Cross(7, 5, brick);
        Spawn(new Vector3(0, 0.05f, -2.5f));
        Lamp(new Vector3(0, 3.4f, 1), "FFC98A", 12, 2.2f);
        Lamp(new Vector3(-4, 2.2f, -3), "FFB066", 5, 1.2f);
        Box("Window", new Vector3(4.98f, 2.2f, -1), new Vector3(0.05f, 1.6f, 2f), window);
        Box("Carpet", new Vector3(0, 0.01f, 1), new Vector3(3.5f, 0.02f, 5f), wine, null, false);
        Box("Cabinet", new Vector3(-4.6f, 1.2f, 1.2f), new Vector3(0.6f, 2.4f, 1.6f), wood);
        for (var i = 0; i < 4; i++) Box("Photo", new Vector3(4.97f, 2.3f, 0.8f + i * 0.7f), new Vector3(0.04f, 0.5f, 0.4f), paper, null, false);

        const string letter = "«Не пытайся найти убийцу.\nПопытайся вспомнить, почему ты им стал.\nУ тебя осталось меньше времени, чем ты думаешь».\n\nАртур замечает: письмо написано его собственным почерком.";
        var desk = Paper("Письмо", new Vector3(-2.2f, 0, 0.5f));
        Use(desk, Kind.Inspect, "Письмо", "Прочитать письмо", letter, "doc_letter", "desk_examined");
        When(desk, "", "looped");
        var again = Paper("Письмо после петли", new Vector3(-2.2f, 0, 0.5f));
        Use(again, Kind.Inspect, "Письмо", "Прочитать письмо", letter + "\n\nНиже новая строка: «Ты обещал, что больше не будешь этого делать».", "doc_letter", "desk_examined");
        When(again, "looped");

        var watch = Thing("Часы", new Vector3(2.4f, 0, 0), gold, new Vector3(0.22f, 0.08f, 0.22f));
        Use(watch, Kind.Inspect, "Карманные часы", "Взять карманные часы", "Крышка тёплая, будто часы только что держали. Стрелка вздрагивает.", "pocket_watch", "watch_taken");
        var gun = Thing("Револьвер", new Vector3(2.4f, 0, 2.6f), iron, new Vector3(0.45f, 0.12f, 0.16f));
        Use(gun, Kind.Inspect, "Револьвер", "Взять револьвер", "Шесть камор. Из одной пахнет свежим порохом.", "revolver", "revolver_taken");
        var photo = Thing("Фото девочки", new Vector3(-2.4f, 0, -1.6f), paper, new Vector3(0.3f, 0.35f, 0.05f));
        Use(photo, Kind.Inspect, "Фотография", "Рассмотреть фотографию", "Девочка лет семи. Имя на обороте стёрто, но пальцы сами ищут это место.");
        var news = Paper("Газета", new Vector3(2.4f, 0, -2.6f));
        Use(news, Kind.Inspect, "Газета", "Прочитать газету", "«ЕЩЁ ТРОЕ ИСЧЕЗЛИ В УАЙТЧЕПЕЛЕ». Внизу мелко: «Ремонт времени не входит в гарантию».");

        var burnt = Thing("Обгоревший документ", new Vector3(-3.8f, 0, 5.4f), coal, new Vector3(0.45f, 0.05f, 0.55f));
        Use(burnt, Kind.Echo, "Эхо: целый документ", "Увидеть эхо", "Пепел поднимается и складывается в лист. На нём адрес: переулок у часовой мастерской.",
            "doc_address", "burnt_doc_restored", Need("watch_taken"), "Без часов это просто пепел. Возьмите карманные часы.", echo: "burnt");
        When(Box("Призрачный лист", new Vector3(-3.8f, 1.8f, 5.4f), new Vector3(0.9f, 1.2f, 0.03f), ghost, null, false), "seen_burnt");

        var board = Group("Доска", new Vector3(4.75f, 0, 4.4f));
        Box("Cork", new Vector3(4.85f, 1.9f, 4.4f), new Vector3(0.15f, 1.6f, 2.2f), wood, board.transform);
        for (var i = 0; i < 5; i++) Box("Pin", new Vector3(4.74f, 1.5f + i % 2 * 0.7f, 3.6f + i * 0.4f), new Vector3(0.05f, 0.35f, 0.28f), paper, board.transform, false);
        Use(board, Kind.Board, "Доска расследования", "Открыть доску расследования");
        var table = Thing("Стол улучшений", new Vector3(-4.2f, 0, 3.4f), gold, new Vector3(0.6f, 0.12f, 0.6f));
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
        Sky("1B2634", "3E4C60", 0.028f, 0.55f);
        Hall(-5, 37, 7, cobble, brick, 7f, false);
        EndWall(-5, 7, brick, 7f);
        Cross(36, 7, brick, 7f);
        Spawn(new Vector3(0, 0.05f, -2f));
        for (var z = 0; z < 36; z += 6)
        {
            foreach (var side in new[] { -1, 1 })
            {
                Box("Window", new Vector3(side * 6.97f, 2.8f, z), new Vector3(0.05f, 1.4f, 1f), z % 12 == 0 ? glow : window, null, false);
                Box("Window", new Vector3(side * 6.97f, 5.2f, z + 2), new Vector3(0.05f, 1.2f, 1f), window, null, false);
            }
            Lamp(new Vector3(z % 12 == 0 ? -5.5f : 5.5f, 3.4f, z + 3), "FFC46B", 11, 2.6f, true);
        }
        for (var i = 0; i < 9; i++)
            Box("Silhouette", new Vector3(-24 + i * 6, 8 + i % 3 * 3, 52), new Vector3(4, 16 + i % 3 * 6, 2), coal, null, false);
        Text("ЗАКРЫТО ДО ОКОНЧАНИЯ ВЕЧНОСТИ", new Vector3(-6.7f, 2.4f, 25), "B89758").transform.rotation = Quaternion.Euler(0, -90, 0);
        Rain(new Vector3(0, 11, 16), new Vector3(14, 1, 42));

        var back = Door("Дверь кабинета", new Vector3(0, 0, -4.75f));
        Use(back, Kind.Door, "Кабинет", "Вернуться в кабинет", target: "Office");

        var body = Group("Тело", new Vector3(-4.2f, 0, 8));
        Box("Coat", new Vector3(-4.2f, 0.2f, 8), new Vector3(1.8f, 0.35f, 0.7f), coal, body.transform);
        Prim(PrimitiveType.Sphere, "Head", new Vector3(-5.3f, 0.22f, 8), Vector3.one * 0.35f, grey, body.transform, false);
        Box("Newspaper", new Vector3(-3.6f, 0.4f, 8.2f), new Vector3(0.5f, 0.03f, 0.4f), paper, body.transform, false);
        Use(body, Kind.Inspect, "Убийство, которого ещё не было", "Осмотреть тело", "Человек мёртв уже несколько часов. Рядом газета с ЗАВТРАШНЕЙ датой:\n«Исчез детектив Артур Блэквуд».", "doc_newspaper", "body_found");

        var hale = Person("Констебль", new Vector3(4.2f, 0, 12), Mat("Police", "1D2A4A"));
        Use(hale, Kind.Inspect, "Констебль Эдвард Хейл", "Поговорить с констеблем", "«Я дежурил на перекрёстке. Никто не заходил в мастерскую после одиннадцати».", "testimony_constable", "constable_testimony");
        When(hale, "body_found", "alibi_solved");
        var confession = Person("Констебль (признание)", new Vector3(4.2f, 0, 12), Mat("Police", "1D2A4A"));
        Use(confession, Kind.Inspect, "Констебль Эдвард Хейл", "Поговорить с констеблем", "«Ладно. Я стоял у самой мастерской. Видел такое, что не станешь докладывать. Тот человек… у него было ваше лицо. Возьмите ключ».");
        When(confession, "alibi_solved");
        var eleanor = Person("Элеонора", new Vector3(-4.2f, 0, 16), wine);
        Use(eleanor, Kind.Inspect, "Элеонора", "Поговорить со свидетельницей", "«Я видела человека в длинном пальто. Он вошёл туда без четверти двенадцать. Кажется, он был похож на вас».", "testimony_eleanor", "eleanor_testimony");
        When(eleanor, "body_found");

        var spot = Group("Эхо переулка", new Vector3(3, 0, 24));
        var mark = Prim(PrimitiveType.Cylinder, "Mark", new Vector3(3, 0.04f, 24), new Vector3(1.2f, 0.03f, 1.2f), blue, spot.transform, false);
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

    static void Rain(Vector3 at, Vector3 area)
    {
        var go = Group("Rain", at);
        var rain = go.AddComponent<ParticleSystem>();
        var main = rain.main;
        main.startSpeed = 0;
        main.startLifetime = 0.8f;
        main.startSize = 0.03f;
        main.maxParticles = 2500;
        main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = rain.emission;
        emission.rateOverTime = 1100;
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

    static void Gear(Vector3 at, float size, float speed)
    {
        var root = Group("Gear", at);
        for (var i = 0; i < 4; i++)
        {
            var spoke = Box("Spoke", at, new Vector3(size, size * 0.18f, 0.15f), gold, root.transform, false);
            spoke.transform.rotation = Quaternion.Euler(0, 0, i * 45);
        }
        root.AddComponent<Spinner>().speed = new Vector3(0, 0, speed);
        root.transform.rotation = Quaternion.Euler(0, 90, 0);
    }

    static void Clockmaker()
    {
        Sky("17130F", "55473A", 0.02f, 0.2f);
        Hall(0, 64, 6, iron, brick, 4.5f);
        Cross(0, 6, brick, 4.5f);
        Spawn(new Vector3(0, 0.05f, 2));
        foreach (var z in new[] { 5, 12, 21, 31, 38, 47, 55, 61 })
        {
            Lamp(new Vector3(z % 2 == 0 ? -4 : 4, 3.6f, z), "FFB45E", 11, 2f);
            Gear(new Vector3(z % 2 == 0 ? 5.9f : -5.9f, 2.6f, z + 2), 2.2f, z % 2 == 0 ? 25 : -40);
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
        for (var i = 0; i < 5; i++)
        {
            var piston = Box("Piston", new Vector3(0, 1.5f, 19 + i * 1.3f), new Vector3(2.4f, 3f, 0.5f), gold, machine.transform, false);
            pistons.Add(piston.transform);
        }
        script.pistons = pistons.ToArray();
        script.entry = entry.transform;
        script.zoneStart = 18.3f;
        script.zoneEnd = 25.1f;
        script.reach = 4.6f;
        Box("Danger line", new Vector3(0, 0.01f, 18.3f), new Vector3(12, 0.02f, 0.2f), wine, null, false);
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
        var locker = Thing("Замок", new Vector3(3, 0, 50), gold, new Vector3(0.5f, 0.5f, 0.15f), 1.1f);
        Use(locker, Kind.ClockLock, "Часовой замок", "Выставить стрелки", flag: "clock_puzzle_solved");
        Cross(52, 6, brick, 4.5f);
        Gate(52, "clock_puzzle_solved", "Решётка 3");

        // Финальная комната.
        var memory = Thing("Воспоминание часовщика", new Vector3(-3, 0, 57), blue, Vector3.one * 0.35f);
        Use(memory, Kind.Memory, "Воспоминание часовщика", "Коснуться воспоминания", item: "memory_clockmaker", flag: "clockmaker_memory_found");
        When(memory, "", "clockmaker_memory_found");
        Echoes("Заказчик", new Vector3(-3.5f, 0, 60), "clockmaker_memory_found", "Заказ: вернуть прошлое");
        var order = Paper("Заказ", new Vector3(3, 0, 57));
        Use(order, Kind.Inspect, "Заказ на механизм", "Забрать заказ", "Заказ на механизм возвращения прошлого. Подпись заказчика: А. Б.", "doc_commission", "commission_read");
        var home = Door("Выход в кабинет", new Vector3(0, 0, 63.8f));
        Use(home, Kind.Door, "Часы тянут назад", "Вернуться в кабинет", target: "Office", requires: Need("clockmaker_memory_found", "commission_read"),
            locked: "Часы не отпускают: в этой комнате остались воспоминание и заказ часовщика.");
        EndWall(64.2f, 6, brick, 4.5f);
    }

    static void Asylum()
    {
        Sky("101A1C", "415558", 0.025f, 0.25f);
        var tile = Mat("Tile", "59665F", smooth: 0.4f);
        var plaster = Mat("Plaster", "3C4A48");
        Hall(0, 12, 6, tile, plaster);
        Hall(18, 44, 6, tile, plaster);
        Box("Wall L", new Vector3(-6.2f, 0, 15), new Vector3(0.4f, 8, 6), plaster);
        Box("Wall R", new Vector3(6.2f, 0, 15), new Vector3(0.4f, 8, 6), plaster);
        Cross(0, 6, plaster);
        Spawn(new Vector3(0, 0.05f, 2));
        foreach (var z in new[] { 4, 10, 21, 27, 36, 42 }) Lamp(new Vector3(z % 2 == 0 ? -3 : 3, 3.4f, z), "9FD8C8", 10, 1.8f);
        foreach (var z in new[] { 3, 8, 22, 26 })
        {
            Box("Bed", new Vector3(4.8f, 0.35f, z), new Vector3(1.8f, 0.5f, 0.9f), grey);
            Box("Mirror", new Vector3(-5.95f, 1.8f, z + 1.5f), new Vector3(0.05f, 1.8f, 0.9f), window, null, false);
        }
        var exit = Door("Выход", new Vector3(0, 0, 0.2f));
        Use(exit, Kind.Door, "Улица", "Выйти на улицу", target: "London");
        Anchor(new Vector3(-4.5f, 0, 5), "asylum_anchor");

        // Разрушенный мост через провал.
        var bridge = Box("Мост", new Vector3(0, -0.25f, 15), new Vector3(3.2f, 0.5f, 6.1f), wood);
        var debris = Group("Обломки");
        for (var i = 0; i < 5; i++)
        {
            var plank = Box("Plank", new Vector3(-1.5f + i * 0.7f, -3 - i % 3, 13 + i), new Vector3(1.4f, 0.15f, 0.4f), wood, debris.transform, false);
            plank.transform.rotation = Quaternion.Euler(i * 23, i * 41, i * 17);
        }
        var lever = Thing("Опора моста", new Vector3(2.8f, 0, 11), blue, new Vector3(0.3f, 0.3f, 0.3f));
        var restorable = lever.AddComponent<TemporalObject>();
        restorable.restored = bridge;
        restorable.broken = debris;
        Use(lever, Kind.Restore, "Восстановление прошлого", "Восстановить прошлое", "Доски взлетают из темноты и встают на свои места. Мост снова цел.",
            flag: "bridge_restored", locked: "Часы не знают этого мгновения. Активируйте временной якорь в этой комнате.");

        // Комната 2.
        Enemy("forgotten", "forgotten_1", new Vector3(0, 0, 27));
        var lullaby = Thing("Колыбельная", new Vector3(-3.8f, 0, 29), violet, Vector3.one * 0.35f);
        Use(lullaby, Kind.Inspect, "Редкое воспоминание", "Взять воспоминание", "Кто-то поёт ребёнку. Это воспоминание плотнее прочих: им можно вытащить человека из временной петли.", "memory_lullaby", "lullaby_found");
        When(lullaby, "", "lullaby_found");
        var record = Paper("История болезни", new Vector3(3.8f, 0, 30));
        Use(record, Kind.Inspect, "История болезни", "Прочитать", "«Пациент повторяет последние 40 секунд. Приёмные часы: вчера».");
        Cross(32, 6, plaster);
        Anchor(new Vector3(4.5f, 0, 34));
        Enemy("time_eater", "time_eater_1", new Vector3(2.5f, 0, 41), "witness_resolved");

        // Комната свидетеля.
        var witness = Person("Свидетель", new Vector3(-3.5f, 0, 38), grey);
        Use(witness, Kind.Witness, "Человек в петле", "Поговорить со свидетелем", "«Не открывайте… не открывайте… не открывайте…» Он повторяет последние секунды своей жизни.",
            requires: Need("lullaby_found"), locked: "Он не видит вас. Нужно воспоминание плотнее обычного: поищите в соседней палате.");
        When(witness, "", "witness_saved,witness_lost");
        var free = Person("Свободный свидетель", new Vector3(-3.5f, 0, 38), wine);
        Use(free, Kind.Inspect, "Свидетель", "Поговорить", "«Он хотел вернуть дочь. Сначала исчезали минуты. Потом целые дни. Потом люди. Он не остановился».");
        When(free, "witness_saved");
        var archive = Door("Дверь архива", new Vector3(0, 0, 43.8f));
        Use(archive, Kind.Door, "Архив разрушенных линий", "Войти в архив", target: "Archive", requires: Need("witness_resolved"),
            locked: "За дверью ваш собственный голос: «Сначала реши, что будет с ним».");
        EndWall(44.2f, 6, plaster);
    }

    static void Archive()
    {
        Sky("16101F", "514763", 0.03f, 0.2f);
        Hall(0, 20, 6, wood, coal);
        Cross(0, 6, coal);
        Spawn(new Vector3(0, 0.05f, 2));
        foreach (var z in new[] { 4, 10, 16 })
        {
            Lamp(new Vector3(0, 3.5f, z), "B9A0E8", 12, 2f);
            for (var i = 0; i < 4; i++)
            {
                Box("Portrait", new Vector3(-5.97f, 1.4f + i % 2 * 0.9f, z - 2 + i), new Vector3(0.05f, 0.6f, 0.45f), paper, null, false);
                Box("Shelf", new Vector3(5.6f, 0.5f + i * 0.8f, z), new Vector3(0.8f, 0.15f, 3f), wood);
            }
        }
        Text("СВИДЕТЕЛЬСТВО О СМЕРТИ: А. БЛЭКВУД\nСВИДЕТЕЛЬСТВО О СМЕРТИ: А. БЛЭКВУД\nСВИДЕТЕЛЬСТВО О СМЕРТИ: А. БЛЭКВУД", new Vector3(-5.9f, 3.2f, 10), "D7C5A1").transform.rotation = Quaternion.Euler(0, -90, 0);
        var exit = Door("Назад", new Vector3(0, 0, 0.2f));
        Use(exit, Kind.Door, "Лечебница", "Вернуться в лечебницу", target: "Asylum");
        Anchor(new Vector3(3.8f, 0, 3));

        var medical = Paper("Медицинская карта", new Vector3(-3.5f, 0, 6));
        Use(medical, Kind.Inspect, "Медицинская карта", "Прочитать карту", "Пациент: Артур Блэквуд. Дат смерти несколько, и все разные.", "doc_medical", "medical_read");
        var photo = Thing("Фотография Эмили", new Vector3(3.5f, 0, 8), paper, new Vector3(0.35f, 0.45f, 0.05f));
        Use(photo, Kind.Inspect, "Фотография", "Взять фотографию", "Та самая девочка. «Эмили Блэквуд». Дата смерти зачёркнута и написана снова.", "photo_emily", "emily_photo_found");
        var emily = Thing("Смех Эмили", new Vector3(-3.5f, 0, 11), blue, Vector3.one * 0.3f);
        Use(emily, Kind.Memory, "Смех Эмили", "Коснуться воспоминания", item: "memory_emily", flag: "emily_memory_found");
        When(emily, "", "emily_memory_found");
        var journal = Paper("Журнал опытов", new Vector3(3.5f, 0, 13));
        Use(journal, Kind.Inspect, "Журнал опытов", "Прочитать журнал", "«Я проходил этот путь уже много раз. Часы передают следующему то, что я успел узнать. Каждая попытка вернуть её стирает чужую линию».", "doc_experiments", "experiments_read");
        var letters = Paper("Письма", new Vector3(-3.5f, 0, 15));
        Use(letters, Kind.Inspect, "Письма самому себе", "Прочитать письма", "Десятки писем одним почерком. «Монстры — это то, что осталось от них. Ты усиливаешься их воспоминаниями».");
        var board = Thing("Доска архива", new Vector3(-2.5f, 0, 18), paper, new Vector3(0.6f, 0.6f, 0.05f));
        Use(board, Kind.Board, "Доска расследования", "Открыть доску расследования");

        var cathedral = Door("Спуск", new Vector3(0, 0, 19.8f));
        Use(cathedral, Kind.Door, "Подземный собор", "Спуститься в собор", target: "Cathedral", requires: Need("machine_proven"),
            locked: "Замок ждёт признания. Докажите на доске связь Артура с механизмом: заказ, карта, фотография.");
        EndWall(20.2f, 6, coal);
    }

    static void Cathedral()
    {
        Sky("171120", "7A6A88", 0.014f, 0.6f);
        var stone = Mat("Stone", "3B3842", smooth: 0.35f);
        Hall(0, 32, 13, stone, coal, 9f, false);
        Cross(0, 13, coal, 9f);
        EndWall(32.2f, 13, coal, 9f);
        Spawn(new Vector3(0, 0.05f, 3));
        foreach (var z in new[] { 7, 15, 23 })
            foreach (var x in new[] { -8, 8 })
            {
                Prim(PrimitiveType.Cylinder, "Column", new Vector3(x, 4, z), new Vector3(1.3f, 4, 1.3f), stone);
                Lamp(new Vector3(x * 0.75f, 4f, z), z == 15 ? "8966B5" : "B89758", 14, 2.4f);
            }
        var face = Prim(PrimitiveType.Cylinder, "Clock face", new Vector3(0, 5, 31.7f), new Vector3(7, 0.1f, 7), paper, null, false);
        face.transform.rotation = Quaternion.Euler(90, 0, 0);
        for (var i = 0; i < 3; i++)
        {
            var pivot = Group("Hand", new Vector3(0, 5, 31.4f - i * 0.1f));
            Box("Needle", pivot.transform.position + Vector3.up * (1.4f - i * 0.3f), new Vector3(0.18f, 2.8f - i * 0.6f, 0.05f), i == 2 ? wine : coal, pivot.transform, false);
            pivot.AddComponent<Spinner>().speed = new Vector3(0, 0, (i - 1) * 55 + 12);
        }
        Plate(new Vector3(-12.9f, 1.6f, 22), new Vector3(0.2f, 2.8f, 8f));
        Plate(new Vector3(12.9f, 1.6f, 22), new Vector3(0.2f, 2.8f, 8f));
        Gear(new Vector3(-12.8f, 4, 18), 6, 15);
        Gear(new Vector3(12.8f, 5, 12), 5, -22);
        foreach (var x in new[] { -10, 10 })
            foreach (var z in new[] { 4, 27 })
                Anchor(new Vector3(x, 0, z));
        var exit = Door("Назад", new Vector3(0, 0, 0.2f));
        Use(exit, Kind.Door, "Архив", "Вернуться в архив", target: "Archive");
        Enemy("doppelganger", "doppelganger", new Vector3(0, 0, 20));
        var machine = Thing("Часовой механизм", new Vector3(0, 0, 28), gold, new Vector3(0.6f, 0.9f, 0.6f), 1.2f);
        Use(machine, Kind.Final, "Часовой механизм", "Сделать выбор");
        When(machine, "boss_defeated");
    }

    // ---------- тестовые арены ----------

    // Отполированная стальная плита: пули отскакивают.
    static void Plate(Vector3 at, Vector3 size)
    {
        var plate = Box("Ricochet plate", at, size, gold);
        plate.AddComponent<RicochetSurface>();
    }

    static void Arena(string name, System.Action fill)
    {
        Directory.CreateDirectory(Arenas);
        AssetDatabase.Refresh();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        MakeMaterials();
        Sky("141B26", "6A7080", 0.012f, 0.7f);
        Group("ArenaBoot").AddComponent<ArenaBoot>().arena = name;
        Spawn(new Vector3(0, 0.05f, 4.5f)); // подальше от стены, иначе камера упирается в спину
        var exit = Door("Выход", new Vector3(0, 0, 0.2f));
        Use(exit, Kind.Door, "Выход с арены", "Выйти в меню", target: "Office");
        fill();
        Navigation(name);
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
    }

    static void CombatArena()
    {
        Room(32, 11);
        Anchor(new Vector3(-8, 0, 3));
        foreach (var x in new[] { -5f, 5f }) Box("Cover", new Vector3(x, 1f, 12), new Vector3(2f, 2f, 0.6f), iron);
        Plate(new Vector3(-10.9f, 1.6f, 18), new Vector3(0.2f, 2.8f, 12f));
        Enemy("faceless", "arena_faceless", new Vector3(-4, 0, 18));
        Enemy("clockwork", "arena_clockwork", new Vector3(5, 0, 22));
        Enemy("forgotten", "arena_forgotten", new Vector3(0, 0, 27));
        Enemy("time_eater", "arena_time_eater", new Vector3(-7, 0, 29));
    }

    static void TimeLab()
    {
        Hall(0, 22, 6, iron, brick, 5f, false);
        Hall(28, 46, 6, iron, brick, 5f, false);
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
            var blade = Prim(PrimitiveType.Cylinder, "Blade", new Vector3(0, 1f, 9 + i * 3.5f), new Vector3(1.2f, 0.06f, 1.2f), wine, null, false);
            blade.transform.rotation = Quaternion.Euler(90, 0, 0);
            var trap = blade.AddComponent<Trap>();
            trap.travel = new Vector3(4.6f, 0, 0);
            trap.speed = 1.8f + i * 0.5f;
        }

        var bridge = Box("Мост", new Vector3(0, -0.25f, 25), new Vector3(3.2f, 0.5f, 6.1f), wood);
        var debris = Group("Обломки");
        for (var i = 0; i < 5; i++)
            Box("Plank", new Vector3(-1.5f + i * 0.7f, -3 - i % 3, 23 + i), new Vector3(1.4f, 0.15f, 0.4f), wood, debris.transform, false);
        Restorable("arena_bridge", new Vector3(2.8f, 0, 20.5f), "Разрушенный мост", bridge, debris);

        Cross(37, 6, brick, 5f);
        var closed = Box("Запертая дверь", new Vector3(0, 1.75f, 37), new Vector3(3f, 3.5f, 0.3f), wood);
        Restorable("arena_door", new Vector3(-2.8f, 0, 35), "Заклинившая дверь", null, closed);
        Enemy("faceless", "arena_lab_faceless", new Vector3(0, 0, 43));
    }

    static void Restorable(string id, Vector3 floor, string title, GameObject restored, GameObject broken)
    {
        var lever = Thing(title, floor, blue, new Vector3(0.3f, 0.3f, 0.3f));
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

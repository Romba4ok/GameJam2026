using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

// Постоянная сцена: персонаж, системы, переходы. Локации подгружаются поверх.
public class Main : MonoBehaviour
{
    public const float Reach = 3f;
    public static Main I;
    public static string StartArena; // задаёт ArenaBoot при запуске арены из редактора
    public static readonly string[] Arenas = { "combat_arena", "time_lab", "ricochet_room", "boss_arena" };

    public readonly GameState State = new GameState();
    public GameUI UI;
    public Sounds Sounds;
    public GameObject PlayerObject;
    public IPlayer Player => State.Player;
    public bool Playing, Busy;
    public bool Frozen; // кат-сцена останавливает дождь и пыль, не трогая время игрока
    public Interactable Focus;
    public string LoadedLocation = "";
    public Transform SpawnPoint;
    public bool InArena => Array.IndexOf(Arenas, LoadedLocation) >= 0;

    readonly HashSet<string> spawned = new HashSet<string>();
    readonly List<GameObject> enemies = new List<GameObject>();
    FlagSwitch[] switches = new FlagSwitch[0];
    EnemySpawn[] spawns = new EnemySpawn[0];
    TemporalObject[] bridges = new TemporalObject[0];
    LoopMechanism[] mechanisms = new LoopMechanism[0];
    ParticleSystem[] particles = new ParticleSystem[0];
    bool dirty;

    void Awake()
    {
        I = this;
        UI = GetComponent<GameUI>();
        Sounds = GetComponent<Sounds>();
        State.Changed += OnChanged;
        State.Notice += OnNotice;
        State.Taken += UI.ShowPickup;
        State.QuestClosed += UI.QuestClosed;
        GameEvents.MemoryCollected += State.CollectMemory;
        GameEvents.EnemyDefeated += State.EnemyDefeated;
        GameEvents.BossDefeated += OnBossDefeated;
        GameEvents.PlayerDied += OnPlayerDied;
        GameEvents.Hint += OnHint;
        GameEvents.AnchorDestroyed += OnAnchor;
        State.Cue += OnCue;
    }

    void OnDestroy()
    {
        GameEvents.MemoryCollected -= State.CollectMemory;
        GameEvents.EnemyDefeated -= State.EnemyDefeated;
        GameEvents.BossDefeated -= OnBossDefeated;
        GameEvents.PlayerDied -= OnPlayerDied;
        GameEvents.Hint -= OnHint;
        GameEvents.AnchorDestroyed -= OnAnchor;
    }

    IEnumerator Start()
    {
        Application.runInBackground = true;
        var player = PlayerController.Create();
        PlayerObject = player.gameObject;
        State.Player = player;
        yield return Load("London");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (StartArena != null)
        {
            UI.DebugArena(StartArena);
            StartArena = null;
            yield break;
        }
#endif
        UI.Open("menu");
    }

    public void NewGame()
    {
        Playing = false;
        State.Reset();
        SaveSystem.Erase();
        Playing = true;
        StartCoroutine(Enter("Office", true, UI.Prologue));
    }

    // «Снова полночь»: полный сброс. Новая ночь с наследованием, а не новая игра.
    public void NewCycle()
    {
        if (!State.BeginNextCycle()) return;
        Playing = true;
        StartCoroutine(Enter("Office", true, UI.Prologue));
    }

    public bool Continue()
    {
        var data = SaveSystem.Read();
        if (data == null) return false;
        State.FromData(data);
        Playing = true;
        StartCoroutine(Enter(State.Location, true, null));
        return true;
    }

    public void ToMenu()
    {
        Save();
        Playing = false;
        UI.Open("menu");
    }

    public void Save()
    {
        if (!Playing || State.Dead || InArena) return; // тестовые арены не портят прохождение
        SaveSystem.Write(State.ToData());
        dirty = false;
    }

    // Насколько затемнён экран при проходе через дверь.
    public float Curtain { get; private set; }

    public void Travel(string location, Vector3? at = null, DoorSwing door = null)
    {
        if (Busy) return;
        // Через дверь выходят из двери: из той, что ведёт назад (или названной самой дверью).
        var used = door ? door.GetComponent<Interactable>() : null;
        var back = used == null ? "" : used.arrive != "" ? used.arrive : LoadedLocation;
        var enter = Enter(location, false, at != null ? () => Player.SpawnAt(at.Value, SpawnPoint.rotation, false) : back != "" ? () => StepOut(back) : (Action)null);
        StartCoroutine(door ? Through(door, enter) : enter);
    }

    // Поставить героя перед дверью локации, ведущей в leadsTo, спиной к ней.
    public bool StepOut(string leadsTo)
    {
        // Дверь с arrive — сквозной ход в другое место; «назад» ведёт та, у которой его нет. Порядок в списке случаен.
        var door = Interactable.All.Where(i => i.kind == Interactable.Kind.Door && i.target == leadsTo && i.transform.Find("Frame")).OrderBy(i => i.arrive != "").FirstOrDefault();
        if (!door) return false;
        var inward = door.transform.Find("Frame").forward;
        Player.SpawnAt(door.transform.position + inward * 1.9f + Vector3.up * 0.08f, Quaternion.LookRotation(inward), false);
        Physics.SyncTransforms();
        arrived = door.GetComponent<DoorSwing>();
        return true;
    }

    IEnumerator Through(DoorSwing door, IEnumerator enter)
    {
        Busy = true;
        Sounds.Play(Sfx.Creak);
        for (var t = 0f; t < DoorSwing.Length; t += Time.deltaTime)
        {
            door.Pose(t / DoorSwing.Length);
            Curtain = Mathf.InverseLerp(0.4f, 1f, t / DoorSwing.Length);
            yield return null;
        }
        Curtain = 1;
        arrived = null;
        yield return enter;
        var behind = arrived;
        // Вышел из двери: пока темнота расходится, створки закрываются за спиной. Сцена управляет дверью сама.
        for (var t = 0f; t < 1.3f || Curtain > 0; t += Time.unscaledDeltaTime)
        {
            Curtain = Mathf.Max(0, Curtain - Time.unscaledDeltaTime * 2.5f);
            if (behind && UI.CutsceneId == "") behind.Pose(1f - Mathf.InverseLerp(0.3f, 1.2f, t));
            yield return null;
        }
        Curtain = 0;
    }

    DoorSwing arrived;

    IEnumerator Enter(string location, bool restore, Action then)
    {
        UI.Close();
        yield return Load(location);
        Player.SpawnAt(SpawnPoint.position, SpawnPoint.rotation, restore);
        State.Location = location;
        var arrival = location == "London" ? "london_reached" : location == "Clockmaker" ? "workshop_entered" : location == "Asylum" ? "asylum_reached"
            : location == "Archive" ? "archive_entered" : location == "Cathedral" ? "cathedral_entered" : "";
        if (!InArena) State.SetFlag(arrival);
        dirty = true;
        then?.Invoke();
    }

    IEnumerator Load(string location)
    {
        Busy = true;
        Focus = null;
        TimeController.Clear();
        foreach (var enemy in enemies)
            if (enemy) Destroy(enemy);
        enemies.Clear();
        spawned.Clear();
        switches = new FlagSwitch[0];
        spawns = new EnemySpawn[0];
        bridges = new TemporalObject[0];
        mechanisms = new LoopMechanism[0];
        particles = new ParticleSystem[0];
        if (LoadedLocation != "") yield return SceneManager.UnloadSceneAsync(LoadedLocation);
        yield return SceneManager.LoadSceneAsync(location, LoadSceneMode.Additive);
        var scene = SceneManager.GetSceneByName(location);
        SceneManager.SetActiveScene(scene);
        LoadedLocation = location;
        var roots = scene.GetRootGameObjects();
        T[] Find<T>() where T : Component => roots.SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
        switches = Find<FlagSwitch>();
        spawns = Find<EnemySpawn>();
        bridges = Find<TemporalObject>();
        mechanisms = Find<LoopMechanism>();
        particles = Find<ParticleSystem>();
        SpawnPoint = roots.First(r => r.name == "SpawnPoint").transform;
        // Арены можно проходить сколько угодно раз.
        State.Claimed.RemoveWhere(id => id.Contains("arena_"));
        State.Restored.RemoveWhere(id => id.StartsWith("arena_"));
        Player.SpawnAt(SpawnPoint.position, SpawnPoint.rotation, false);
        Physics.SyncTransforms();
        Busy = false;
        RefreshWorld();
    }

    public void RefreshWorld()
    {
        if (Busy) return;
        // В прологе револьвер ещё на столе. Вне кабинета (и на аренах) Артур всегда вооружён.
        var hero = PlayerController.Current;
        if (hero) hero.Armed = LoadedLocation != "Office" || State.Has("revolver_taken");
        foreach (var s in switches) s.Apply(State);
        foreach (var b in bridges) b.Apply(State.Restored.Contains(b.objectId) || b.startRestored && !State.Has(b.objectId + "_broken"));
        foreach (var m in mechanisms)
            if (m.Locked < 0 && !m.Driving && State.Has(m.objectId + "_locked")) m.ForceLock(m.lockable);
        foreach (var s in spawns)
        {
            if (!Playing || !s.gameObject.activeInHierarchy || spawned.Contains(s.id)) continue;
            if (State.Claimed.Contains(s.id) || (s.id == "doppelganger" && State.Has("boss_defeated"))) continue;
            spawned.Add(s.id);
            enemies.Add(EnemyFactory.Create(s.type, s.id, s.transform.position).gameObject);
        }
    }

    void OnChanged()
    {
        dirty = true;
        RefreshWorld();
    }

    void OnNotice(string message)
    {
        UI.Notify(message);
        Sounds.Click();
    }

    void OnBossDefeated(string id)
    {
        State.BossDefeated(id);
        UI.Notify(id == "doppelganger" ? "Механизм открыт. Сделайте выбор." : "Тренировочный босс побеждён.");
    }

    void OnHint(string text) => UI.Notify(text);

    void OnAnchor(int index)
    {
        if (InArena) return;
        State.AnchorDestroyed(index);
        if (index == 1) State.Break("boss_platform"); // Первый Артур рушит площадку второго якоря
    }

    void OnCue(string cue)
    {
        if (cue == "knock")
        {
            Sounds.Knock();
            UI.Notify(State.Has("photo_changed") ? "Второй стук в дверь. Элеонора стоит рядом с вами." : "Стук в дверь.");
        }
        else if (cue == "voice") UI.Notify("Голос из-за двери — голос Элеоноры.");
    }

    void OnPlayerDied()
    {
        if (!Playing) return;
        var lost = State.Inherit();
        if (lost < 0) return;
        // Итог цикла записывается сразу: экран ждёт игрока сколько угодно, и выход из игры не отменяет потерю.
        if (!InArena) SaveSystem.Write(State.ToData());
        StartCoroutine(Reborn(lost));
    }

    IEnumerator Reborn(int lost)
    {
        Player.SetControlsEnabled(false);
        UI.ExpiredOpen(lost);
        while (UI.ExpiredHolding) yield return null;
        if (!Playing || !State.Dead) yield break;
        yield return Load(State.Location);
        State.Respawn(SpawnPoint.position, SpawnPoint.rotation);
        UI.ExpiredReturn();
        dirty = true;
    }

    void Update()
    {
        foreach (var p in particles)
        {
            if (!p) continue;
            var still = TimeController.Stopped || Frozen;
            if (still && !p.isPaused) p.Pause();
            else if (!still && p.isPaused) p.Play();
        }
        Focus = null;
        if (!Playing || Busy || UI.Blocking || State.Dead) return;
        if (PlayerObject.transform.position.y < -6f) Player.SpawnAt(SpawnPoint.position, SpawnPoint.rotation, false);
        Focus = FindFocus();
        if (Focus == null) return;
        if (Controls.Down(Focus.kind == Interactable.Kind.Echo ? "time_echo" : "interact")) Focus.Interact(PlayerObject);
    }

    void LateUpdate()
    {
        if (dirty && !Busy) Save();
    }

    // Ближайший объект в пределах досягаемости, не скрытый стеной.
    public Interactable FindFocus()
    {
        var eye = PlayerObject.transform.position + Vector3.up * 1.3f;
        Interactable best = null;
        var bestDistance = Reach;
        foreach (var it in Interactable.All)
        {
            var near = it.Body ? it.Body.bounds.ClosestPoint(eye) : it.Point;
            var distance = Vector3.Distance(eye, near);
            if (distance >= bestDistance || !CanSee(eye, it)) continue;
            best = it;
            bestDistance = distance;
        }
        return best;
    }

    bool CanSee(Vector3 eye, Interactable it)
    {
        var line = it.Point - eye;
        return Physics.RaycastAll(eye, line.normalized, line.magnitude, ~0, QueryTriggerInteraction.Ignore)
            .All(h => h.transform.IsChildOf(PlayerObject.transform) || h.transform.IsChildOf(it.transform));
    }
}

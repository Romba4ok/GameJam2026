using System.Collections.Generic;
using UnityEngine;

// Механизм с собственным временем: ходит по кругу между положениями (решётка, противовес,
// дверь камеры, шестерня). Его можно остановить и замедлить вместе с миром, перемотать
// локально (не трогая остальной мир) и закрепить в нужном положении.
// Коллизии движутся вместе с деталью, поэтому остановка меняет и проходимость.
public class LoopMechanism : MonoBehaviour
{
    public string objectId = "mechanism";
    public Transform part;
    public Vector3[] positions = { Vector3.zero, Vector3.up };   // локальные положения детали
    public float[] angles = new float[0];                       // поворот вокруг оси Z (шестерни), по положениям
    public float[] holds = { 2f, 1f };                          // сколько стоит в каждом положении
    public float[] moves = { 0.5f, 0.5f };                      // сколько идёт к следующему
    public bool pingPong = true;                                // 0→1→2→1→0… или 0→1→2→0
    public float rewindSpeed = 0.4f, historyKeep = 8f;
    public int lockable = -1;                                   // какое положение можно закрепить
    public bool waits;                                          // сам не ходит: стоит, пока не запустят
    public float tolerance = 0.12f;                             // доля перехода, считающаяся «у положения»

    public TimeAffected Clock { get; private set; }
    public float Cycle { get; private set; }     // время внутри цикла
    public int Locked { get; private set; } = -1;
    public bool Reversing => reverseLeft > 0;
    public bool Frozen => Clock != null && Clock.Frozen;
    public bool Driving { get; private set; }                   // идёт к положению по команде (цепь, привод)
    public bool Parked => parked >= 0;                          // привёден приводом и удерживается, но не закреплён

    float driveFrom, driveShare, driveTime;
    int driveTo, parked = -1;
    bool driveLocks;

    readonly List<float> history = new List<float>(); // прожитые значения Cycle, от старых к новым
    float reverseLeft, sampleWait, total;
    Vector3 home;
    bool ready;

    void Awake() => Init();

    public void Init()
    {
        if (ready) return;
        ready = true;
        if (!part) part = transform;
        home = part.localPosition;
        Clock = GetComponent<TimeAffected>();
        if (!Clock) Clock = gameObject.AddComponent<TimeAffected>();
        total = 0;
        foreach (var s in Segments()) total += s.duration;
        Apply();
    }

    // Отрезки цикла: стоянки и переходы.
    IEnumerable<(int from, int to, float duration)> Segments()
    {
        var n = positions.Length;
        var order = new List<int>();
        for (var i = 0; i < n; i++) order.Add(i);
        if (pingPong) for (var i = n - 2; i > 0; i--) order.Add(i);
        for (var k = 0; k < order.Count; k++)
        {
            var a = order[k];
            var b = order[(k + 1) % order.Count];
            yield return (a, a, holds[Mathf.Min(a, holds.Length - 1)]);
            yield return (a, b, moves[Mathf.Min(a, moves.Length - 1)]);
        }
    }

    // Положение как дробное число: 1.5 — посередине между 1 и 2.
    public float Pose
    {
        get
        {
            if (Locked >= 0) return Locked;
            if (Driving) return Mathf.Lerp(driveFrom, driveTo, Mathf.SmoothStep(0, 1, driveShare));
            if (Parked) return parked;
            var t = Mathf.Repeat(Cycle, total);
            foreach (var s in Segments())
            {
                if (t <= s.duration) return s.from == s.to ? s.from : Mathf.Lerp(s.from, s.to, s.duration > 0 ? t / s.duration : 1);
                t -= s.duration;
            }
            return 0;
        }
    }

    public bool Near(int pose) => Mathf.Abs(Pose - pose) <= tolerance;

    void Update()
    {
        var main = Main.I;
        if (main != null && (!main.Playing || main.Busy)) return;
        Tick(Time.deltaTime);
    }

    public void Tick(float dt)
    {
        if (!ready) Init();
        var own = Clock.Step(dt);
        if (Locked >= 0 || own <= 0) return;
        if (Driving)
        {
            driveShare = Mathf.Min(1f, driveShare + own / driveTime);
            if (driveShare >= 1f)
            {
                Driving = false;
                if (driveLocks) ForceLock(driveTo);
                else parked = driveTo;
                Apply();
                Fx.Thud(part.position);
                return;
            }
            Apply();
            return;
        }
        if (Parked || waits) return;
        if (reverseLeft > 0)
        {
            reverseLeft -= dt;
            // Назад только по прожитому: дальше начала истории не отмотать.
            var back = own * rewindSpeed;
            var floor = history.Count > 0 ? history[0] : Cycle;
            Cycle = Mathf.Max(floor, Cycle - back);
            while (history.Count > 0 && history[history.Count - 1] > Cycle) history.RemoveAt(history.Count - 1);
            if (Cycle <= floor) reverseLeft = 0;
        }
        else
        {
            Cycle += own;
            sampleWait -= own;
            if (sampleWait <= 0)
            {
                sampleWait = 0.1f;
                history.Add(Cycle);
                while (history.Count > 0 && Cycle - history[0] > historyKeep) history.RemoveAt(0);
            }
        }
        Apply();
    }

    public int HistoryCount => history.Count;

    // Привод или цепь ведут деталь в положение pose; там она закрепляется (locks) или ждёт защёлки.
    public bool Drive(int pose, float seconds, bool locks)
    {
        if (!ready) Init();
        if (Locked >= 0 || Driving || parked == pose) return false;
        driveFrom = Pose;
        driveTo = pose;
        driveTime = seconds;
        driveShare = 0;
        driveLocks = locks;
        reverseLeft = 0;
        Driving = true;
        Sounds.Play(Sfx.Metal);
        return true;
    }

    // Локальная перемотка: механизм идёт назад, мир — вперёд.
    public bool StartLocalRewind(float seconds)
    {
        if (!ready) Init();
        if (Locked >= 0 || history.Count == 0) return false;
        reverseLeft = seconds;
        Fx.Ring(part.position, 3f, Fx.Past, 0.6f);
        Sounds.Play(Sfx.Rewind);
        return true;
    }

    // Закрепить можно только остановленный или перематываемый механизм у нужного положения.
    public bool TryLock(int pose)
    {
        if (!ready) Init();
        if (Locked >= 0) return Locked == pose;
        if (pose != lockable || !Near(pose) || !(Frozen || Reversing || Parked)) return false;
        ForceLock(pose);
        GameEvents.RaiseTemporalObjectChanged(objectId, "locked_" + pose);
        return true;
    }

    // Восстановление из сохранения или сюжета.
    public void ForceLock(int pose)
    {
        if (!ready) Init();
        Locked = pose;
        reverseLeft = 0;
        Driving = false;
        parked = -1;
        Apply();
    }

    public void Release()
    {
        Locked = parked = -1;
        Driving = false;
        Apply();
    }

    void Apply()
    {
        if (!part) return;
        var pose = Pose;
        var i = Mathf.Clamp(Mathf.FloorToInt(pose), 0, positions.Length - 1);
        var j = Mathf.Clamp(i + 1, 0, positions.Length - 1);
        var f = pose - i;
        part.localPosition = home + Vector3.Lerp(positions[i], positions[j], f);
        if (angles.Length == positions.Length) part.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(angles[i], angles[j], f));
        Physics.SyncTransforms();
    }

    public static LoopMechanism Find(string id)
    {
        foreach (var m in FindObjectsByType<LoopMechanism>(FindObjectsSortMode.None))
            if (m.objectId == id) return m;
        return null;
    }
}

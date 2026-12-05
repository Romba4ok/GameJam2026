using System.Linq;
using UnityEngine;
using UnityEngine.AI;

// Общий враг: конечный автомат, урон, реакция на время, смерть и однократная награда.
public abstract class Enemy : MonoBehaviour, IDamageable
{
    public enum State { Idle, Patrol, Chase, Attack, Recover, Dead }

    public string Id = "", Title = "";
    public float Health, MaxHealth = 75f, Speed = 2.4f, Damage = 12f, Range = 1.8f, Windup = 0.55f, Rest = 1.1f, Sight = 12f;
    public int Fragments = 2;
    public State Current { get; private set; }
    public TimeAffected Clock { get; private set; }
    public bool IsDead => Current == State.Dead;

    protected Transform visual;
    protected Color color = Color.grey;
    protected float height = 1.9f, radius = 0.4f;
    protected float stateTime;
    protected Vector3 Home { get; private set; }
    Vector3 patrol;
    float lost, hintAt = -10f;
    NavMeshPath path;
    Transform stage; // над visual: появление и вздрагивание, не мешая позам врагов
    float born, jolt;
    Vector3 joltAxis = Vector3.left;

    public Vector3 Centre => transform.position + Vector3.up * height * 0.6f;

    public void Init(string id)
    {
        Id = id;
        Configure();
        Health = MaxHealth;
        Home = transform.position;
        Clock = gameObject.AddComponent<TimeAffected>();
        var shape = gameObject.AddComponent<CapsuleCollider>();
        shape.height = height;
        shape.radius = radius;
        shape.center = Vector3.up * height / 2;
        gameObject.AddComponent<Rigidbody>().isKinematic = true;
        stage = Fx.Pivot(transform, "Stage", Vector3.zero);
        visual = Fx.Pivot(stage, "Visual", Vector3.zero);
        Build();
    }

    protected abstract void Configure();
    protected abstract void Build();

    void Update()
    {
        Tick(Time.deltaTime, PlayerController.Current);
        if (IsDead) return;
        Show();
        React(Time.deltaTime * Clock.Scale);
    }

    // Появление (вырастает, крутясь) и отклик на удар: откидывается и дрожит. Идёт по времени врага.
    public void React(float own)
    {
        born = Mathf.Min(1f, born + own / 0.7f);
        jolt = Mathf.MoveTowards(jolt, 0, own * 3.5f);
        var grown = Mathf.Lerp(0.05f, 1f, Mathf.SmoothStep(0, 1, born));
        stage.localScale = new Vector3(1f + 0.07f * jolt, 1f - 0.09f * jolt, 1f + 0.07f * jolt) * grown;
        stage.localRotation = Quaternion.AngleAxis(13f * jolt, joltAxis) * Quaternion.Euler(0, (1f - Mathf.SmoothStep(0, 1, born)) * 220f, 0);
        stage.localPosition = Vector3.right * (Mathf.Sin(jolt * 38f) * 0.035f * jolt);
    }

    void Jolt(Vector3 point, float strength)
    {
        var away = transform.InverseTransformDirection(Flat(transform.position - point));
        if (away.sqrMagnitude > 0.001f) joltAxis = Vector3.Cross(Vector3.up, away.normalized);
        jolt = Mathf.Max(jolt, strength);
        React(0); // видно сразу, даже в остановленном времени
    }

    // Внешний вид, зависящий от состояния.
    protected virtual void Show()
    {
        var lean = Current == State.Attack ? Mathf.Clamp01(stateTime / Windup) * 18f : 0f;
        visual.localRotation = Quaternion.Euler(lean, 0, 0);
    }

    public void Tick(float dt, PlayerController player)
    {
        if (IsDead) return;
        var own = Clock.Step(dt);
        // Остановленный враг не двигается и не атакует, а после продолжает с того же места.
        if (own <= 0 || player != null && Held(player)) return;
        Advance(own);
        var from = transform.position;
        if (player != null && player.InPlay)
        {
            stateTime += own;
            Think(own, player);
        }
        if (!IsDead) Pose(own, Flat(transform.position - from).magnitude);
    }

    // Что ещё, кроме остановленного времени, держит врага неподвижным.
    protected virtual bool Held(PlayerController player) => false;

    // Поза после хода: moved — сколько пройдено. Идёт по времени врага, поэтому остановка времени её держит.
    protected virtual void Pose(float own, float moved) { }

    float walkTime, idleTime;

    // Клипы художника. hit — миг удара в клипе атаки, step — сколько метров проходится за цикл ходьбы.
    // Без клипа покоя стоящий враг берёт первый кадр атаки.
    protected void Act(Transform model, AnimationClip idle, AnimationClip walk, AnimationClip attack, float hit, float step, float own, float moved)
    {
        var body = model.gameObject;
        if (Current == State.Attack) attack.SampleAnimation(body, Mathf.Clamp01(stateTime / Windup) * hit);
        else if (Current == State.Recover && stateTime < attack.length - hit) attack.SampleAnimation(body, hit + stateTime);
        else if (moved > 0.0001f) walk.SampleAnimation(body, (walkTime += moved / step * walk.length) % walk.length);
        else if (idle) idle.SampleAnimation(body, (idleTime += own) % idle.length);
        else attack.SampleAnimation(body, 0);
    }

    // Внутренние циклы врага: идут по его собственному времени.
    protected virtual void Advance(float own) { }

    protected virtual void Think(float dt, PlayerController player)
    {
        var distance = Flat(player.transform.position - transform.position).magnitude;
        var sees = Sees(player);
        switch (Current)
        {
            case State.Idle:
                if (sees) Enter(State.Chase);
                else if (stateTime > 2.5f)
                {
                    var step = Random.insideUnitCircle * 3f;
                    patrol = Home + new Vector3(step.x, 0, step.y);
                    Enter(State.Patrol);
                }
                break;
            case State.Patrol:
                if (sees) Enter(State.Chase);
                else if (stateTime > 4f || Flat(patrol - transform.position).magnitude < 0.3f) Enter(State.Idle);
                else MoveTo(patrol, Speed * 0.5f, dt);
                break;
            case State.Chase:
                lost = sees ? 0 : lost + dt;
                if (lost > 4f) Enter(State.Idle);
                else if (sees && distance <= Range) Enter(State.Attack);
                else MoveTo(player.transform.position, Speed, dt);
                break;
            case State.Attack:
                Face(player.transform.position - transform.position);
                if (stateTime < Windup) break;
                if (distance <= Range + 0.5f && sees) Strike(player);
                Enter(State.Recover);
                break;
            case State.Recover:
                if (stateTime >= Rest) Enter(State.Chase);
                break;
        }
    }

    protected virtual void Strike(PlayerController player) => player.TakeDamage(Damage);

    protected void Enter(State next)
    {
        Current = next;
        stateTime = 0;
        if (next == State.Chase) lost = 0;
    }

    protected static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

    protected bool Sees(PlayerController player)
    {
        var eye = Centre;
        var line = player.transform.position + Vector3.up * 1.2f - eye;
        if (line.magnitude > Sight) return false;
        foreach (var hit in Physics.RaycastAll(eye, line.normalized, line.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (!hit.transform.IsChildOf(player.transform) && hit.collider.GetComponentInParent<IDamageable>() == null) return false;
        return true;
    }

    protected void Face(Vector3 direction)
    {
        direction.y = 0;
        if (direction.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(direction);
    }

    // Путь по навигационной сетке; без неё (арены, тесты) идём напрямую.
    protected bool MoveTo(Vector3 goal, float speed, float dt)
    {
        if (path == null) path = new NavMeshPath();
        var next = NavMesh.CalculatePath(transform.position, goal, NavMesh.AllAreas, path) && path.corners.Length > 1 ? path.corners[1] : goal;
        var to = Flat(next - transform.position);
        if (to.magnitude < 0.05f) return false;
        var direction = to.normalized;
        Face(direction);
        var step = Mathf.Min(to.magnitude, speed * dt);
        if (Blocked(direction, step + 0.1f)) return false;
        transform.position += direction * step;
        return true;
    }

    protected bool Blocked(Vector3 direction, float distance)
    {
        var from = transform.position + Vector3.up * 0.9f;
        // Над провалом (мост ещё не перемотан) не ходит никто, даже призрак.
        if (!Physics.Raycast(from + direction * distance, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore)) return true;
        foreach (var hit in Physics.SphereCastAll(from, radius * 0.8f, direction, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(transform)) continue;
            // Уже касаемся: шаг прочь разрешён, иначе враг застревает у стены намертво.
            if (hit.distance <= 0 && Vector3.Dot(direction, Flat(hit.collider.bounds.ClosestPoint(from) - from)) <= 0.001f) continue;
            return true;
        }
        return false;
    }

    // ---------- урон ----------

    protected virtual bool Vulnerable => true;
    protected virtual string Deflect => "";

    public virtual bool Hit(float damage, Vector3 point, bool bounced, BulletKind kind)
    {
        if (IsDead) return false;
        // Магия времени действует даже сквозь броню.
        if (kind == BulletKind.Slow) Clock.Slow(3f);
        else if (kind == BulletKind.Freeze) Clock.Freeze(1.5f);
        if (!Vulnerable)
        {
            Refuse(point);
            return false;
        }
        Hurt(damage, point);
        return true;
    }

    // Сколько от удара тростью проходит сквозь защиту, от которой пуля отскакивает.
    protected virtual float CaneThrough => 0f;

    public bool Bash(float damage, Vector3 point)
    {
        if (IsDead) return false;
        if (Vulnerable || CaneThrough <= 0) return Hit(damage, point, false, BulletKind.Normal);
        Refuse(point);
        Hurt(damage * CaneThrough, point);
        return true;
    }

    void Hurt(float damage, Vector3 point)
    {
        Health = Mathf.Max(0, Health - damage);
        Fx.Sparks(point, color, 6);
        Sounds.Play(Sfx.Hit);
        Jolt(point, 1f);
        if (Current == State.Idle || Current == State.Patrol) Enter(State.Chase);
        if (Health <= 0) Die();
    }

    protected void Refuse(Vector3 point)
    {
        Fx.Sparks(point, Fx.Present, 5);
        Sounds.Play(Sfx.Armor);
        Jolt(point, 0.35f);
        if (Deflect == "" || Time.unscaledTime - hintAt < 4f) return;
        hintAt = Time.unscaledTime;
        GameEvents.RaiseHint(Deflect);
    }

    protected virtual void Die()
    {
        Enter(State.Dead);
        Fx.Sparks(Centre, color, 30, 5f);
        Fx.Ring(transform.position + Vector3.up * 0.1f, 2.5f, Fx.Past, 0.6f);
        Sounds.Play(Sfx.Death);
        Reward();
        stage.localPosition = Vector3.zero;
        stage.localRotation = Quaternion.identity;
        stage.localScale = Vector3.one;
        Fall(Remains.Take(gameObject, stage));
        Fx.Remove(gameObject);
    }

    // Как именно гибнет: поза тела по возрасту и разлетающиеся части. Общий случай — валится на спину.
    protected virtual void Fall(Remains remains)
    {
        var body = remains.Body;
        remains.Pose = age => body.localRotation = Quaternion.Euler(-85f * Mathf.SmoothStep(0, 1, age / 0.9f), 0, 0);
    }

    // Отрывает названные части модели и разбрасывает их в стороны.
    protected static void Scatter(Remains remains, float speed, params string[] prefixes)
    {
        foreach (var part in remains.Body.GetComponentsInChildren<Transform>().Where(t => prefixes.Any(p => t.name.StartsWith(p))).ToArray())
        {
            var way = Random.onUnitSphere;
            remains.Fling(part, new Vector3(way.x, Mathf.Abs(way.y) + 0.6f, way.z) * speed * Random.Range(0.6f, 1.2f));
        }
    }

    protected virtual float EnergyReward => GameplayConfig.Current.energyPerKill;

    protected virtual void Reward()
    {
        if (Fragments > 0) MemoryPickup.Spawn("fragment", Fragments, "memory:" + Id, Centre);
        if (PlayerController.Current) PlayerController.Current.RestoreTime(EnergyReward);
        GameEvents.RaiseEnemyDefeated(Id);
    }

    // Модель врага из Assets/Art целиком: ноги на полу, лицом в +Z.
    protected Transform Model(GameObject prefab) => Instantiate(prefab, visual, false).transform;
}

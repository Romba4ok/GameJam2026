using System.Collections.Generic;
using UnityEngine;

// Артур Блэквуд: движение, здоровье, энергия времени, способности и револьвер.
public class PlayerController : MonoBehaviour, IPlayer, IDamageable
{
    public static PlayerController Current;

    public Revolver Gun { get; private set; } // создаётся в Init: читает настройки из Resources
    public ThirdPersonCamera View { get; private set; }
    public PlayerModel Model { get; private set; }
    public float Health { get; private set; }
    public float Energy { get; private set; }
    public float MaxEnergy => C.baseEnergy + (upgrades.Contains("capacity_1") ? C.capacityBonus : 0);
    public bool IsDead { get; private set; }
    public bool ControlsEnabled { get; private set; }
    public bool Dodging => dodgeLeft > 0;
    public bool Slowed => slowLeft > 0;
    public bool InPlay => ControlsEnabled && !IsDead; // враги и снаряды действуют только тогда
    public BulletKind AmmoMode { get; private set; }
    public float LastHurt { get; private set; } = -10f;  // Time.unscaledTime
    public float LastHit { get; private set; } = -10f;
    public float LastRewind { get; private set; } = -10f;
    public Vector3? WalkTo; // автопрохождение
    public bool WalkRun;
    public Vector3? Push;   // съёмка движения: ход в сторону без поворота героя
    public bool Posing; // кат-сцена: герой поднимает револьвер
    public bool Armed = true; // false, пока по сюжету револьвер лежит на столе
    public bool CaneOut { get; private set; }  // в руке трость, а не револьвер
    public bool Gunning => Armed && !CaneOut;

    static GameplayConfig C => GameplayConfig.Current;
    CharacterController body;
    readonly RewindHistory history = new RewindHistory();
    readonly HashSet<string> abilities = new HashSet<string> { "unlock_echo" };
    readonly HashSet<string> upgrades = new HashSet<string>();
    float sacrificed, dodgeLeft, dodgeWait, slowLeft, fall, speedNow, aimHold;
    Vector3 velocity, dodgeDirection;
    (Vector3 origin, Vector3 direction, BulletKind kind)? lastShot;
    PlayerStats sent;

    public static PlayerController Create()
    {
        var go = new GameObject("Player") { tag = "Player" };
        var player = go.AddComponent<PlayerController>();
        player.Init();
        return player;
    }

    void Init()
    {
        Current = this;
        Gun = new Revolver();
        body = gameObject.AddComponent<CharacterController>();
        body.height = 1.8f;
        body.radius = 0.35f;
        body.center = Vector3.up * 0.9f;
        Model = gameObject.AddComponent<PlayerModel>();
        Model.Build();
        View = new GameObject("Camera").AddComponent<ThirdPersonCamera>();
        View.Init(transform);
        Health = C.maxHealth;
        Energy = C.baseEnergy;
    }

    void Update()
    {
        var dt = Time.deltaTime;
        if (ControlsEnabled && !IsDead && dt > 0) ReadInput(dt);
        else
        {
            View.Aiming = false;
            speedNow = 0;
        }
        Tick(dt);
        Model.Cane(Striking ? 1f - strikeLeft / C.caneTime : 0f, CaneOut);
        Model.Holding(Gunning && !Striking);
        Model.Dash(transform.InverseTransformDirection(dodgeDirection), Dodging ? DodgeShare : 0f);
        Model.Animate(speedNow, Gunning && (View.Aiming || aimHold > 0 || Posing), Dodging, IsDead, Gun, dt);
    }

    // Всё, что идёт само по себе: часы мира, перезарядка, история перемотки.
    public void Tick(float dt)
    {
        TimeController.Tick(dt);
        Gun.Tick(dt);
        dodgeLeft = Mathf.Max(0, dodgeLeft - dt);
        dodgeWait = Mathf.Max(0, dodgeWait - dt);
        slowLeft = Mathf.Max(0, slowLeft - dt);
        aimHold = Mathf.Max(0, aimHold - dt);
        StrikeTick(dt);
        if (!IsDead && dt > 0) history.Tick(dt, Capture);
        var stats = GetStats();
        if (!stats.Equals(sent))
        {
            sent = stats;
            GameEvents.RaisePlayerStatsChanged(stats);
        }
    }

    RewindHistory.Sample Capture() => new RewindHistory.Sample
    {
        position = transform.position, rotation = transform.rotation, velocity = velocity, health = Health, sacrificed = sacrificed,
    };

    void ReadInput(float dt)
    {
        View.Look(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
        if (Controls.Down("weapon_gun")) SelectCane(false);
        else if (Controls.Down("weapon_cane")) SelectCane(true);
        else if (Controls.Down("swap_weapon") || Input.mouseScrollDelta.y != 0) SelectCane(!CaneOut);
        View.Aiming = Gunning && Controls.Held("aim");
        var input = new Vector3(
            (Controls.Held("move_right") ? 1 : 0) - (Controls.Held("move_left") ? 1 : 0), 0,
            (Controls.Held("move_forward") ? 1 : 0) - (Controls.Held("move_backward") ? 1 : 0));
        var wish = Quaternion.Euler(0, View.Yaw, 0) * Vector3.ClampMagnitude(input, 1);
        var run = Controls.Held("sprint");
        if (WalkTo.HasValue)
        {
            var to = WalkTo.Value - transform.position;
            to.y = 0;
            wish = Vector3.ClampMagnitude(to * 3f, 1);
            run = WalkRun;
            if (to.magnitude > 0.2f) View.Yaw = Mathf.LerpAngle(View.Yaw, Quaternion.LookRotation(to).eulerAngles.y, 6f * dt);
        }
        if (Push.HasValue) wish = Quaternion.Euler(0, View.Yaw, 0) * Push.Value;
        if (Controls.Down("dodge")) Dodge(wish);
        Move(wish, run, dt);

        // Без револьвера или с пустыми карманами та же кнопка бьёт тростью.
        if (Controls.Down("melee")) Strike();
        if (Controls.Down("attack"))
        {
            if (!Gunning || Gun.Ammo == 0 && Gun.Reserve == 0) Strike();
            else Fire(View.AimPoint(C.range));
        }
        if (Controls.Down("reload")) Reload();
        if (Controls.Down("time_stop")) TryStopTime();
        if (Controls.Down("time_rewind")) TryRewind();
        if (Controls.Down("time_slow")) TrySlowTime();
        if (Controls.Down("sacrifice")) TrySacrifice();
        if (Controls.Down("temporal_ammo")) CycleAmmo();
        if (Controls.Down("echo_shot")) TryEchoShot();
    }

    public void Move(Vector3 wish, bool run, float dt)
    {
        var aiming = View.Aiming || aimHold > 0;
        var speed = (run && !aiming ? C.runSpeed : C.walkSpeed) * (View.Aiming ? 0.6f : 1f) * (Slowed ? 0.5f : 1f);
        // Рывок резкий в начале и гаснет к концу; длина та же, что при постоянной скорости.
        var flat = Dodging ? dodgeDirection * (C.dodgeSpeed * (1.5f - DodgeShare)) : wish * speed;
        fall = body.isGrounded ? -2f : fall - 20f * dt;
        velocity = flat + Vector3.up * fall;
        body.Move(velocity * dt);
        // Герой всегда повёрнут туда, куда смотрит прицел; назад пятится, шаг при этом идёт задом наперёд.
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, View.Yaw, 0), 14f * dt);
        var pace = new Vector3(flat.x, 0, flat.z);
        speedNow = Vector3.Dot(pace.normalized, transform.forward) < -0.3f ? -pace.magnitude : pace.magnitude;
    }

    float DodgeShare => 1f - dodgeLeft / C.dodgeTime; // пройденная доля рывка

    public bool Dodge(Vector3 wish)
    {
        if (IsDead || dodgeWait > 0 || wish.sqrMagnitude <= 0.01f) return false; // на месте рывка нет
        dodgeDirection = wish.normalized;
        dodgeLeft = C.dodgeTime;
        dodgeWait = C.dodgeCooldown;
        Sounds.Play(Sfx.Dodge);
        return true;
    }

    // ---------- трость ----------

    float strikeLeft, strikeWait;
    bool struck;
    public bool Striking => strikeLeft > 0;

    public void SelectCane(bool cane)
    {
        if (IsDead || CaneOut == cane) return;
        if (!cane && !Armed)
        {
            GameEvents.RaiseHint("Револьвер ещё не у вас.");
            return;
        }
        CaneOut = cane;
        Model.Swap();
        if (cane) Gun.CancelReload();
        Sounds.Play(Sfx.Reload);
        GameEvents.RaiseHint(cane ? "В руке трость: ЛКМ — удар. B — вернуть револьвер." : "В руке револьвер. B — трость.");
    }

    public bool Strike()
    {
        if (IsDead || Dodging || Striking || strikeWait > 0) return false;
        Gun.CancelReload();
        strikeLeft = C.caneTime;
        strikeWait = C.caneCooldown;
        struck = false;
        Sounds.Play(Sfx.Dodge);
        return true;
    }

    // Урон приходится на миг удара, а не на нажатие: замах можно увидеть и не успеть.
    void StrikeTick(float dt)
    {
        strikeWait = Mathf.Max(0, strikeWait - dt);
        if (!Striking) return;
        strikeLeft = Mathf.Max(0, strikeLeft - dt);
        if (struck || strikeLeft > C.caneTime * 0.5f) return;
        struck = true;
        var chest = transform.position + Vector3.up * 1.1f;
        Physics.SyncTransforms();
        var done = new HashSet<IDamageable>();
        foreach (var hit in Physics.OverlapSphere(chest + transform.forward * C.caneReach * 0.75f, C.caneReach, ~0, QueryTriggerInteraction.Collide))
        {
            var target = hit.GetComponentInParent<IDamageable>();
            if (target == null || ReferenceEquals(target, this) || target.IsDead || !done.Add(target)) continue;
            var point = hit.ClosestPointOnBounds(chest);
            var landed = target is Enemy foe ? foe.Bash(C.caneDamage, point) : target.Hit(C.caneDamage, point, false, BulletKind.Normal);
            if (landed) Sounds.Play(Sfx.Metal);
        }
    }

    // ---------- здоровье и энергия ----------

    public bool Hit(float damage, Vector3 point, bool bounced, BulletKind kind) => TakeDamage(damage);

    public bool TakeDamage(float amount)
    {
        if (IsDead || Dodging || amount <= 0) return false;
        Health = Mathf.Max(0, Health - amount);
        LastHurt = Time.unscaledTime;
        Model.Flinch();
        Sounds.Play(Sfx.Hurt);
        if (Health <= 0) Die();
        return true;
    }

    void Die()
    {
        IsDead = true;
        WalkTo = null;
        Gun.CancelReload();
        ClearEffects();
        GameEvents.RaisePlayerDied();
    }

    void ClearEffects()
    {
        TimeController.Clear();
        history.Clear();
        dodgeLeft = dodgeWait = slowLeft = aimHold = fall = strikeLeft = strikeWait = 0;
        lastShot = null;
    }

    public void ApplySlow(float seconds) => slowLeft = Mathf.Max(slowLeft, seconds);

    public void RestoreHealth(float amount)
    {
        if (!IsDead) Health = Mathf.Min(C.maxHealth, Health + Mathf.Max(0, amount));
    }

    public bool TrySpendTime(float amount)
    {
        if (IsDead || amount < 0 || amount > Energy + 0.001f) return false;
        Energy = Mathf.Max(0, Energy - amount);
        return true;
    }

    public void RestoreTime(float amount) => Energy = Mathf.Min(MaxEnergy, Energy + Mathf.Max(0, amount));

    public void DrainTime(float amount) => Energy = Mathf.Max(0, Energy - Mathf.Max(0, amount));

    public void Resupply() => Gun.Resupply();

    // ---------- способности ----------

    bool Locked(string ability, string name)
    {
        if (abilities.Contains(ability)) return false;
        GameEvents.RaiseHint(name + ": способность ещё не открыта.");
        return true;
    }

    bool Pay(float baseCost)
    {
        if (TrySpendTime(this.Cost(baseCost))) return true;
        GameEvents.RaiseHint("Не хватает энергии времени: найдите якорь или принесите жертву (G).");
        return false;
    }

    int Tier(string first, string second) => upgrades.Contains(second) ? 2 : upgrades.Contains(first) ? 1 : 0;
    public float StopDuration => C.stopDuration[Tier("stop_duration_1", "stop_duration_2")];
    public float RewindDepth => C.rewindDepth[Tier("rewind_depth_1", "rewind_depth_2")];

    public bool TryStopTime()
    {
        if (IsDead || Locked("unlock_stop", "Остановка времени") || TimeController.Stopped || !Pay(C.stopCost)) return false;
        TimeController.Stop(StopDuration);
        Used("unlock_stop", Sfx.Stop, Fx.Present, 12f);
        return true;
    }

    public bool TrySlowTime()
    {
        if (IsDead || Locked("unlock_slow", "Замедление") || TimeController.Slowed || !Pay(C.slowCost)) return false;
        TimeController.Slow(C.slowDuration);
        Used("unlock_slow", Sfx.Slow, Fx.Future, 8f);
        return true;
    }

    public bool TryRewind()
    {
        if (IsDead || Locked("unlock_rewind", "Перемотка")) return false;
        Physics.SyncTransforms();
        if (!history.Find(RewindDepth, Fits, out var past))
        {
            GameEvents.RaiseHint("Отматывать пока нечего.");
            return false;
        }
        if (!Pay(C.rewindCost)) return false;
        var from = transform.position;
        for (var i = 1; i <= 3; i++) Fx.Echo(transform, Vector3.Lerp(from, past.position, i / 4f), 0.3f + i * 0.15f);
        Teleport(past.position);
        transform.rotation = past.rotation;
        velocity = past.velocity;
        fall = Mathf.Min(0, past.velocity.y);
        // Добровольно отданное здоровье перемотка не возвращает.
        Health = Mathf.Max(Health, past.health - (sacrificed - past.sacrificed));
        history.Clear();
        LastRewind = Time.unscaledTime;
        Used("unlock_rewind", Sfx.Rewind, Fx.Past, 4f);
        return true;
    }

    // Нет ли в этой точке стены, решётки или врага.
    bool Fits(Vector3 position)
    {
        var low = position + Vector3.up * (body.radius + 0.12f);
        var high = position + Vector3.up * (body.height - body.radius);
        foreach (var other in Physics.OverlapCapsule(low, high, body.radius * 0.9f, ~0, QueryTriggerInteraction.Ignore))
            if (!other.transform.IsChildOf(transform)) return false;
        return true;
    }

    public bool TrySacrifice()
    {
        if (IsDead) return false;
        if (Health <= C.sacrificeHealth) { GameEvents.RaiseHint("Жертва убьёт вас: слишком мало здоровья."); return false; }
        if (Energy >= MaxEnergy - 0.01f) { GameEvents.RaiseHint("Энергия времени уже полна."); return false; }
        Health -= C.sacrificeHealth;
        sacrificed += C.sacrificeHealth;
        RestoreTime(upgrades.Contains("sacrifice_1") ? C.sacrificeGainUpgraded : C.sacrificeGain);
        GameEvents.RaiseSacrificeUsed(Mathf.RoundToInt(C.sacrificeHealth));
        Used("sacrifice", Sfx.Sacrifice, Fx.Rift, 3f);
        return true;
    }

    void Used(string id, Sfx sound, Color color, float ring)
    {
        Model.WatchFlare(color);
        Sounds.Play(sound);
        Fx.Ring(transform.position + Vector3.up * 0.1f, ring, color, 0.7f);
        GameEvents.RaiseAbilityUsed(id);
    }

    // ---------- револьвер ----------

    public bool Reload()
    {
        if (IsDead || !Armed || !Gun.StartReload()) return false;
        Model.DropRounds(AmmoMode, GameplayConfig.Current.magazine - Gun.Ammo);
        Sounds.Play(Sfx.Reload);
        return true;
    }

    public void CycleAmmo()
    {
        if (!upgrades.Contains("temporal_bullet_1")) GameEvents.RaiseHint("Временных пуль пока нет: купите улучшение.");
        var next = AmmoMode;
        do next = (BulletKind)(((int)next + 1) % 3);
        while (!Supports(next));
        if (next != AmmoMode) Model.ShowRound(next);
        AmmoMode = next;
    }

    bool Supports(BulletKind kind) => kind == BulletKind.Normal ||
        upgrades.Contains(kind == BulletKind.Slow ? "temporal_bullet_1" : "temporal_bullet_2");

    static Color BulletColor(BulletKind kind) => kind == BulletKind.Normal ? Fx.Present : kind == BulletKind.Slow ? Fx.Past : Fx.Future;

    public Ballistics.Result Fire(Vector3 aimPoint)
    {
        if (IsDead || !Armed || Striking) return null;
        CaneOut = false;
        if (!Gun.TryShoot())
        {
            if (Gun.Ammo == 0 && !Gun.Reloading && !Reload())
            {
                Sounds.Play(Sfx.Empty);
                GameEvents.RaiseHint("Патроны кончились. Бейте тростью (Z), ищите патроны или вернитесь к якорю.");
            }
            return null;
        }
        // Пуля вылетает от груди, чтобы нельзя было стрелять сквозь стену стволом.
        var chest = transform.position + Vector3.up * 1.4f;
        var direction = (aimPoint - chest).normalized;
        // Временная пуля стоит энергии; без неё вылетает обычная.
        var kind = AmmoMode != BulletKind.Normal && TrySpendTime(this.Cost(C.temporalBulletCost)) ? AmmoMode : BulletKind.Normal;
        lastShot = (chest, direction, kind);
        aimHold = 0.6f;
        var flat = new Vector3(direction.x, 0, direction.z);
        if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat);
        Model.Recoil(direction.y);
        var result = Shoot(chest, direction, kind);
        View.Kick(1.6f);
        Fx.Flash(Model.Muzzle.position, Fx.Present);
        Sounds.Play(Sfx.Shot);
        return result;
    }

    Ballistics.Result Shoot(Vector3 origin, Vector3 direction, BulletKind kind)
    {
        Physics.SyncTransforms();
        var result = Ballistics.Fire(origin, direction, C.damage, upgrades.Contains("ricochet_1") ? 2 : 1, C.range, kind, transform);
        var drawn = new List<Vector3>(result.path);
        if (Application.isPlaying) drawn[0] = Model.Muzzle.position;
        Fx.Tracer(drawn, BulletColor(kind));
        for (var i = 1; i <= result.bounces; i++)
        {
            Fx.Sparks(result.path[i], Fx.Present);
            Sounds.Play(Sfx.Ricochet);
        }
        if (result.target == null) Fx.Sparks(result.path[result.path.Count - 1], Fx.Hex("C8B090"), 4, 2f);
        if (result.damaged) LastHit = Time.unscaledTime;
        return result;
    }

    // Повторяет траекторию последнего выстрела. Само эхо повторить нельзя.
    public bool TryEchoShot()
    {
        if (IsDead) return false;
        if (!upgrades.Contains("echo_shot_1")) { GameEvents.RaiseHint("Эхо выстрела: нужно улучшение."); return false; }
        if (lastShot == null) { GameEvents.RaiseHint("Сначала выстрелите."); return false; }
        if (!Pay(C.echoShotCost)) return false;
        var shot = lastShot.Value;
        lastShot = null;
        Shoot(shot.origin, shot.direction, shot.kind);
        Model.ShowRound(BulletKind.Freeze); // фиолетовый эхо-патрон
        Used("echo_shot", Sfx.Shot, Fx.Future, 2f);
        return true;
    }

    // ---------- контракт ----------

    public bool ApplyUpgrade(string id) => Progression.Find(id) != null && upgrades.Add(id);
    public bool HasUpgrade(string id) => upgrades.Contains(id);
    public bool HasAbility(string id) => abilities.Contains(id);

    public void UnlockAbility(string id)
    {
        if (!string.IsNullOrEmpty(id) && abilities.Add(id)) GameEvents.RaiseAbilityUnlocked(id);
    }

    public PlayerStats GetStats() => new PlayerStats
    {
        health = Health, maxHealth = C.maxHealth, energy = Energy, maxEnergy = MaxEnergy, ammo = Gun.Ammo, reserveAmmo = Gun.Reserve,
    };

    public void SetControlsEnabled(bool enabled) => ControlsEnabled = enabled;

    void Teleport(Vector3 position)
    {
        body.enabled = false;
        transform.position = position;
        body.enabled = true;
        Physics.SyncTransforms();
    }

    public void SpawnAt(Vector3 position, Quaternion rotation, bool restore)
    {
        Teleport(position);
        transform.rotation = rotation;
        View.Yaw = rotation.eulerAngles.y;
        View.Pitch = 12f;
        WalkTo = Push = null;
        velocity = Vector3.zero;
        ClearEffects();
        if (!restore) return;
        IsDead = false;
        Health = C.maxHealth;
        Energy = MaxEnergy;
        sacrificed = 0;
    }

    public void ResetRun()
    {
        abilities.Clear();
        abilities.Add("unlock_echo");
        upgrades.Clear();
        AmmoMode = BulletKind.Normal;
        CaneOut = false;
        Gun.Reset();
        ClearEffects();
        IsDead = false;
        Health = C.maxHealth;
        Energy = C.baseEnergy;
        sacrificed = 0;
    }
}

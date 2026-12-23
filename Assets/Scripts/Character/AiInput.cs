using System;
using System.Collections.Generic;
using Attack;
using Enemies;
using Moves;
using UnityEngine;

// Drives a character the way a gamepad would. It senses, decides and then asks through ICharacterInput:
// a direction to move in, somebody to face and an attack press. Add it to any character to hand that
// character to the AI; the human-only parts on the same object are switched off.
[DefaultExecutionOrder(-1000)]
public sealed class AiInput : MonoBehaviour, ICharacterInput
{
    [SerializeField, Tooltip("Awareness, reach and toughness. Defaults apply when left empty.")]
    private EnemyProfile profile;
    [SerializeField, Tooltip("Who to fight. Left empty, the nearest hostile character is picked.")]
    private Transform target;
    [SerializeField] private LayerMask obstacles = (1 << 0) | (1 << 6);
    [SerializeField, Min(0)] private float eyeHeight = 1.4f;
    [SerializeField, Min(0)] private float targetHeight = 1f;
    [SerializeField, Min(0), Tooltip("Seconds between sight checks. Memory still bridges the gaps.")]
    private float sightInterval = 0.1f;
    [SerializeField, Min(0), Tooltip("Seconds a defeated character stays before it switches off. Zero keeps it.")]
    private float despawnDelay;
    [Header("Training dummy")]
    [SerializeField, Tooltip("Never notices, chases or attacks anyone. It still reacts to being hit.")]
    private bool passive;
    [SerializeField, Tooltip("Takes hits and reacts to them but never loses health.")]
    private bool invincible;

    readonly List<AttackPress> presses = new List<AttackPress>(1);
    // Built in Init: Unity forbids creating a NavMeshPath while a component is being constructed.
    PathFollower path;
    CharacterManager character;
    CharacterHealth health;
    IDamageable targetVitals;
    EnemyBrain brain;
    EnemySenses senses;
    Vector3 move;
    float nextSight, nextSearch;
    bool cachedSees, known, pressPending;
    ActionPlanner planner;
    EnemyAction plan;
    int hits, circleSide = 1;
    float clock, planAfter;
    bool walk;

    public EnemyProfile Profile => profile;
    public EnemyState State { get { Init(); return brain.State; } }
    public EnemyBrain Brain { get { Init(); return brain; } }

    public Vector3 Move => move;
    public Transform Target => known ? target : null;
    public bool Run => false;
    // It walks while circling and jogs while closing in.
    public bool Walk => walk;
    // What it is about to do or is doing. Null while it waits for an opening.
    public EnemyAction Plan => plan;
    public bool Jump => false;
    public bool Defend => false;
    public event Action OnRun { add { } remove { } }
    public event Action OnWalk;
    public IReadOnlyList<AttackPress> AttackPresses => presses;
    public bool ConsumeDodge() => false;
    public void ConsumeJump() { }
    public void EndInputFrame() => presses.Clear();
    public void ClearBuffered() => presses.Clear();
    public void HandleAllInput() => Think(Time.time, Time.deltaTime);

    private void Awake()
    {
        Init();
        // Runs before the other components enable, so the device and camera parts never start.
        if (TryGetComponent<InputManager>(out var device)) device.enabled = false;
        if (TryGetComponent<EnemyLockOn>(out var lockOn)) lockOn.enabled = false;
        if (TryGetComponent<UnityEngine.InputSystem.PlayerInput>(out var player)) player.enabled = false;
        if (character) character.Possess(this);
        if (health)
        {
            health.Configure(profile.maxHealth, profile.resistance, profile.knockbackResistance);
            health.Invincible = invincible;
            health.Hurt += OnHurt;
            health.Defeated += OnDefeated;
        }
    }

    private void OnDestroy()
    {
        if (!health) return;
        health.Hurt -= OnHurt;
        health.Defeated -= OnDefeated;
    }

    void Init()
    {
        if (brain != null) return;
        if (!profile) profile = ScriptableObject.CreateInstance<EnemyProfile>();
        character = GetComponent<CharacterManager>();
        health = GetComponent<CharacterHealth>();
        brain = new EnemyBrain(profile.reach, profile.recoverSeconds);
        senses = new EnemySenses(profile.loseSeconds);
        path = new PathFollower();
        planner = new ActionPlanner(profile.actions is { Length: > 0 }
            ? profile.actions
            : new[] { new EnemyAction { maxRange = profile.reach } });
        brain.Changed += OnStateChanged;
        if (target) targetVitals = target.GetComponentInParent<IDamageable>();
    }

    void OnHurt(HitData hit) => brain.Interrupt();

    void OnDefeated()
    {
        brain.Defeat();
        presses.Clear();
        move = Vector3.zero;
        // A body left in the scene must not be something to lock onto or something the AI still counts as a threat.
        gameObject.layer = 0;
        if (despawnDelay > 0) Invoke(nameof(Despawn), despawnDelay);
    }

    void Despawn() => gameObject.SetActive(false);

    void OnStateChanged(EnemyState from, EnemyState to)
    {
        // Committing starts the cooldown, so an enemy hit out of its windup cannot retry at once.
        if (from == EnemyState.Pursue && to is EnemyState.Windup or EnemyState.Attack) planner.Used(plan, clock);
        switch (to)
        {
            case EnemyState.Windup:
                if (character && character.Feedback) character.Feedback.Warn(transform.position + Vector3.up * targetHeight);
                break;
            case EnemyState.Attack:
                Press();
                pressPending = true;
                break;
            case EnemyState.Recover:
                plan = null;
                planAfter = clock + profile.recoverSeconds +
                            UnityEngine.Random.Range(profile.minCircleSeconds, Mathf.Max(profile.minCircleSeconds, profile.maxCircleSeconds));
                circleSide = UnityEngine.Random.value < 0.5f ? -1 : 1;
                break;
            case EnemyState.Hurt:
            case EnemyState.Idle:
            case EnemyState.Defeat:
                plan = null;
                break;
        }
    }

    // Attacking is only button presses. Which move comes out is the character's business.
    void Press()
    {
        bool airborne = character && !character.IsGrounded;
        presses.Add(new AttackPress(plan.button, plan.Direction, plan.running, false, airborne));
    }

    // Decides once and then walks into range, rather than rolling again every frame.
    void PlanAhead(float distance)
    {
        if (plan != null && distance < plan.minRange) plan = null;
        if (plan == null && clock >= planAfter)
        {
            plan = planner.Pick(distance, clock, UnityEngine.Random.value);
            if (plan != null) hits = UnityEngine.Random.Range(plan.minHits, Mathf.Max(plan.minHits, plan.maxHits) + 1);
        }
        brain.Reach = plan?.maxRange ?? 0;
        brain.WindupSeconds = plan?.windup ?? 0;
    }

    // Sideways around the target, drifting in or out towards the preferred distance.
    public static Vector3 Circle(Vector3 toTarget, float spacing, int side)
    {
        toTarget.y = 0;
        if (toTarget.sqrMagnitude < 0.0001f) return Vector3.zero;
        var towards = toTarget.normalized;
        float drift = Mathf.Clamp(toTarget.magnitude - spacing, -1f, 1f);
        return (Vector3.Cross(Vector3.up, towards) * side + towards * drift).normalized;
    }

    void SetWalk(bool value)
    {
        if (walk == value) return;
        walk = value;
        OnWalk?.Invoke();
    }

    public static bool Hostile(HurtboxType a, HurtboxType b) => (a == HurtboxType.Enemy) != (b == HurtboxType.Enemy);

    void FindTarget(float now)
    {
        if (now < nextSearch) return;
        nextSearch = now + 1f;
        var mine = character ? character.Team : HurtboxType.Enemy;
        float best = float.PositiveInfinity;
        foreach (var other in FindObjectsByType<CharacterManager>(FindObjectsSortMode.None))
        {
            if (other == character || !Hostile(mine, other.Team)) continue;
            float distance = (other.transform.position - transform.position).sqrMagnitude;
            if (distance >= best) continue;
            best = distance;
            target = other.transform;
        }
        if (target) targetVitals = target.GetComponentInParent<IDamageable>();
    }

    bool Sees()
    {
        var eye = transform.position + Vector3.up * eyeHeight;
        return EnemySenses.InView(transform.position, transform.forward, target.position,
                   profile.sightRange, profile.sightHalfAngle, profile.awarenessRadius) &&
               EnemySenses.ClearLine(eye, target.position + Vector3.up * targetHeight, obstacles,
                   transform, target.root);
    }

    // Takes turns between standing up, rolling back and rolling forward, so knockdowns do not all end alike.
    public static Vector3 GetUpMove(int knockdowns, Vector3 forward) => (knockdowns % 3) switch
    {
        1 => Vector3.zero,
        2 => -forward,
        _ => forward
    };

    // One decision step. Public so tests can drive it with explicit time.
    public void Think(float now, float dt)
    {
        Init();
        clock = now;
        move = Vector3.zero;
        // On the floor the stick only chooses how to get up, so even a passive character may use it.
        if (character && character.hurtState != null && character.hurtState.IsDown)
        {
            move = GetUpMove(character.hurtState.Knockdowns, transform.forward);
            return;
        }
        if (passive) return;
        if (!target) FindTarget(now);
        bool alive = target && target.gameObject.activeInHierarchy &&
                     (targetVitals == null || !targetVitals.Vitals.Defeated);
        if (alive && now >= nextSight)
        {
            cachedSees = Sees();
            nextSight = now + sightInterval;
        }
        bool sees = alive && cachedSees;
        if (!alive) senses.Reset();
        senses.Observe(now, sees, target ? target.position : default);
        known = alive && senses.Known(now);

        float distance = float.PositiveInfinity;
        if (known)
        {
            var flat = senses.LastKnown - transform.position;
            flat.y = 0;
            // A remembered position can be approached but never attacked.
            distance = sees ? flat.magnitude : Mathf.Max(flat.magnitude, profile.reach + 0.01f);
        }

        // The character needs one frame to turn the press into an attack before it can count as finished.
        bool attacking = character && character.ActiveState == character.attackState;
        bool finished = !pressPending && !attacking;
        pressPending = false;
        bool disabled = character && (character.ActiveState == character.hurtState || character.IsDefeated);
        if (known && brain.State is EnemyState.Idle or EnemyState.Pursue) PlanAhead(distance);
        brain.Tick(dt, new EnemyContext(known, distance, finished, disabled));
        // Keep pressing until the combo is as long as planned. The character stores the press when its move allows.
        if (brain.State == EnemyState.Attack && attacking && character.movesManager.ComboIndex < hits - 1) Press();
        bool circling = !disabled && brain.State == EnemyState.Pursue && plan == null;
        // Holds its range during the warning. Any closer and the swing would pass the target.
        bool backing = !disabled && brain.State == EnemyState.Windup && distance < plan.minRange;
        SetWalk(circling || backing);
        if (backing)
        {
            move = transform.position - senses.LastKnown;
            move.y = 0;
            move.Normalize();
        }
        if (disabled || brain.State != EnemyState.Pursue) return;
        if (!circling)
        {
            move = path.Direction(transform.position, senses.LastKnown, now);
            return;
        }
        move = Circle(senses.LastKnown - transform.position, profile.spacing, circleSide);
        // Turn around at walls instead of walking into them.
        if (!Physics.Raycast(transform.position + Vector3.up * targetHeight, move, 1f, obstacles, QueryTriggerInteraction.Ignore)) return;
        circleSide = -circleSide;
        move = Vector3.zero;
    }
}

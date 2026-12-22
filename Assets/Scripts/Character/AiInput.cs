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

    public EnemyProfile Profile => profile;
    public EnemyState State { get { Init(); return brain.State; } }
    public EnemyBrain Brain { get { Init(); return brain; } }

    public Vector3 Move => move;
    public Transform Target => known ? target : null;
    public bool Run => false;
    public bool Walk => false;
    public bool Jump => false;
    public bool Defend => false;
    public event Action OnRun { add { } remove { } }
    public event Action OnWalk { add { } remove { } }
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

    // Deciding to attack is one button press. Which move comes out is the character's business.
    void OnStateChanged(EnemyState from, EnemyState to)
    {
        if (to != EnemyState.Attack) return;
        bool airborne = character && !character.IsGrounded;
        presses.Add(new AttackPress(AttackType.light, Vector2.zero, false, false, airborne));
        pressPending = true;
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
        brain.Tick(dt, new EnemyContext(known, distance, finished, disabled));
        if (disabled || brain.State != EnemyState.Pursue) return;
        move = path.Direction(transform.position, senses.LastKnown, now);
    }
}

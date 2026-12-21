using UnityEngine;

public class CharacterManager : MonoBehaviour, Attack.IDefender
{
    CharacterStateMachine stateMachine;
    public CharacterState ActiveState => stateMachine?.CurrentState;

    public Attack.CombatFeedback Feedback { get; private set; }
    public Attack.HitPause HitPause { get; private set; }
    public string CurrentState => ActiveState?.ToString();
    public bool IsGrounded => locomotion.isGrounded;
    public AirActionTracker AirActions { get; } = new();

    public MovesManager movesManager;
    public InputManager inputManager;
    // The source of intent. States and movement read this, never the device.
    public ICharacterInput Input => input ??= inputManager;
    ICharacterInput input;
    // Hands the character to another source of intent, for example an AI.
    public void Possess(ICharacterInput source)
    {
        input?.ClearBuffered();
        input = source;
    }

    [Header("Team")]
    [SerializeField, Tooltip("Whose side this character is on. It decides who its attacks can hurt.")]
    private HurtboxType team = HurtboxType.Player;
    public HurtboxType Team => team;

    // Friend or foe is only this: which hurtboxes it owns and which ones its hitbox may damage.
    void ApplyTeam()
    {
        foreach (var box in GetComponentsInChildren<Hurtbox>(true))
            if (box.Owner == gameObject) box.Type = team;
        if (hitbox) hitbox.Targets = team == HurtboxType.Enemy ? HurtboxMask.Player | HurtboxMask.Ally : HurtboxMask.Enemy;
        if (team != HurtboxType.Enemy) return;
        // Lock-on and enemy sight look for this layer and tag.
        int layer = LayerMask.NameToLayer("Enemies");
        if (layer >= 0) gameObject.layer = layer;
        gameObject.tag = "Enemy";
        // Opponents slide past each other instead of standing on heads, the same as with practice targets.
        if (locomotion && locomotion.rb) Attack.CharacterContacts.Register(locomotion.rb);
    }
    [UnityEngine.Serialization.FormerlySerializedAs("playerLocamotion")] public CharacterLocomotion locomotion;
    public Animator anim;

    public IdleState idleState { get; private set; }
    public MoveState moveState { get; private set; }
    public FallState fallState { get; private set; }
    public JumpState jumpState { get; private set; }

    public AttackState attackState { get; private set; }
    public DefendState defendState { get; private set; }
    public DodgeState dodgeState { get; private set; }
    public DefeatedState defeatedState { get; private set; }
    public HurtState hurtState { get; private set; }
    public CharacterHealth Health { get; private set; }
    public bool IsDefeated => ActiveState == defeatedState;
    // Raised after the defeated state is entered. Player-only parts such as lock-on listen here.
    public event System.Action Defeated;

    [Header("Defending")]
    [SerializeField] private Attack.GuardSettings guardSettings = new Attack.GuardSettings();
    Attack.GuardMeter guardMeter;
    public Attack.GuardMeter GuardMeter => guardMeter ??= new Attack.GuardMeter(guardSettings);
    public Attack.GuardSettings GuardSettings => guardSettings;

    // Guard is up only while the character is holding it, not while the lowering animation plays out.
    public Attack.GuardState Guard => ActiveState == defendState && Input.Defend && !defendState.Parrying
        ? new Attack.GuardState(true, Time.time - defendState.StartTime, transform.position, transform.forward, guardSettings, GuardMeter)
        : Attack.GuardState.None;

    [SerializeField] private Attack.CounterSettings counterSettings = new Attack.CounterSettings();
    Attack.CounterWindow counter;
    public Attack.CounterWindow Counter => counter ??= new Attack.CounterWindow(counterSettings);

    [Header("Attacking")]
    [SerializeField] private int damage = 10;
    [HideInInspector] public Hitbox hitbox;
    public int BaseDamage => damage;

    private void Awake()
    {
        stateMachine = new CharacterStateMachine();

        SetupStates();
    }

    private void SetupStates()
    {
        idleState = new IdleState(this, stateMachine, "");
        moveState = new MoveState(this, stateMachine, "move");
        attackState = new AttackState(this, stateMachine, "attack");
        dodgeState = new DodgeState(this, stateMachine, "dodge");
        defendState = new DefendState(this, stateMachine, "defend");
        defeatedState = new DefeatedState(this, stateMachine, "");
        hurtState = new HurtState(this, stateMachine, "");

        jumpState = new JumpState(this, stateMachine, "jump");
        fallState = new FallState(this, stateMachine, "fall");
    }

    private void Start()
    {
        movesManager.Initialize(this);
        stateMachine.Initialize(idleState);

        hitbox = GetComponentInChildren<Hitbox>();
        ApplyTeam();
        Feedback = gameObject.AddComponent<Attack.CombatFeedback>();
        HitPause = gameObject.AddComponent<Attack.HitPause>();
        hitbox.Confirmed += OnHit;
        Health = GetComponent<CharacterHealth>();
        if (Health)
        {
            Health.Defeated += Defeat;
            Health.Hurt += Stagger;
            Health.Resolved += OnOutcome;
        }
    }

    // Every hit that reaches this character reports what it became. Good defence opens a counter.
    void OnOutcome(Attack.HitOutcome outcome, HitData hit)
    {
        if (outcome == Attack.HitOutcome.Hit) return;
        if (ActiveState == defendState)
        {
            if (outcome == Attack.HitOutcome.Parried)
            {
                defendState.BeginParry();
                HitPause?.Begin(anim, locomotion.rb, CharacterHealth.ParryHitStop);
            }
            else if (outcome == Attack.HitOutcome.Blocked) defendState.Flinch();
        }
        Feedback.Outcome(outcome, hit.hitPoint, ShowsOutcomeText);
        if (!Attack.CounterWindow.Rewards(outcome)) return;
        Counter.Open(Time.time);
        Feedback.Counter(counterSettings.seconds, ShowsOutcomeText);
    }

    // Only the character the player controls explains itself on screen.
    bool ShowsOutcomeText => team == HurtboxType.Player;

    // A hit strong enough to interrupt. The reaction moves the body right after this returns.
    public HitData LastHit { get; private set; }

    // What this character is doing about incoming hits right now. Read by CharacterHealth.
    public Attack.DefenseState Defense
    {
        get
        {
            var active = ActiveState;
            if (active == dodgeState) return dodgeState.Defense;
            if (active == defendState && defendState.Parrying) return new Attack.DefenseState(true, false);
            if (active == attackState && attackState.Invulnerable) return new Attack.DefenseState(true, false);
            return Attack.DefenseState.None;
        }
    }

    void Stagger(HitData hit)
    {
        if (IsDefeated) return;
        LastHit = hit;
        stateMachine.ChangeState(hurtState);
    }

    // Leaving the current state cancels its attack, motion and holds. Buffered input is cleared by the state.
    public void Defeat()
    {
        if (IsDefeated) return;
        stateMachine.ChangeState(defeatedState);
        Defeated?.Invoke();
    }

    // Restores full health and returns control from wherever the player currently is.
    public void ResetPlayer()
    {
        Health?.ResetHealth();
        stateMachine.ChangeState(idleState);
        HitPause?.Resume();
        AirActions.Land();
        Input.ClearBuffered();
    }

    private void OnHit(HitData hit)
    {
        var feedback = movesManager.CurrentAttack?.feedback;
        if (feedback == null) return;
        Feedback.Hit(hit.hitPoint);
        HitPause.Begin(anim, locomotion.rb, feedback.hitStop);
        if (hit.hurtbox.HurtResponder is ICombatTarget enemy)
            enemy.Pause(feedback.hitStop);
    }

    private void OnDestroy()
    {
        if (team == HurtboxType.Enemy && locomotion && locomotion.rb) Attack.CharacterContacts.Unregister(locomotion.rb);
        if (hitbox) hitbox.Confirmed -= OnHit;
        if (Health)
        {
            Health.Defeated -= Defeat;
            Health.Hurt -= Stagger;
            Health.Resolved -= OnOutcome;
        }
    }

    private void Update()
    {
        guardMeter?.Tick(Time.deltaTime);
        if (HitPause && HitPause.Active) return;
        Input.HandleAllInput();
        stateMachine.CurrentState.LogicUpdate();
        Input.EndInputFrame();
    }
    private void FixedUpdate()
    {
        if (!HitPause || !HitPause.Active) stateMachine.CurrentState.PhysicsUpdate();
    }

    private void OnCollisionEnter(Collision contact) => ActiveState?.OnCollision(contact);
    private void OnCollisionStay(Collision contact) => ActiveState?.OnCollision(contact);

    public void OnAnimatorMove()
    {
        if (!HitPause || !HitPause.Active) stateMachine.CurrentState.OnAnimatorMove();
    }
}

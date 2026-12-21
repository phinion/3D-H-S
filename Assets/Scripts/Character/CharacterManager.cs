using UnityEngine;

public class CharacterManager : MonoBehaviour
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
        Feedback = gameObject.AddComponent<Attack.CombatFeedback>();
        HitPause = gameObject.AddComponent<Attack.HitPause>();
        hitbox.Confirmed += OnHit;
        Health = GetComponent<CharacterHealth>();
        if (Health)
        {
            Health.Defeated += Defeat;
            Health.Hurt += Stagger;
        }
    }

    // A hit strong enough to interrupt. The reaction moves the body right after this returns.
    void Stagger(HitData hit)
    {
        if (!IsDefeated) stateMachine.ChangeState(hurtState);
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
        if (hitbox) hitbox.Confirmed -= OnHit;
        if (Health)
        {
            Health.Defeated -= Defeat;
            Health.Hurt -= Stagger;
        }
    }

    private void Update()
    {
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

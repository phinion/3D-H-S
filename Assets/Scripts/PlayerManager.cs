using UnityEngine;

public class PlayerManager : MonoBehaviour
{
    PlayerStateMachine stateMachine;
    public PlayerState ActiveState => stateMachine?.CurrentState;

    public Attack.CombatFeedback Feedback { get; private set; }
    public Attack.HitPause HitPause { get; private set; }
    public string CurrentState => ActiveState?.ToString();
    public bool IsGrounded => playerLocamotion.isGrounded;
    public AirActionTracker AirActions { get; } = new();

    public MovesManager movesManager;
    public InputManager inputManager;
    // The source of intent. States and movement read this, never the device.
    public ICharacterInput Input => input ??= inputManager;
    ICharacterInput input;
    public PlayerLocamotion playerLocamotion;
    public Animator anim;

    public PlayerIdle idleState { get; private set; }
    public PlayerMove moveState { get; private set; }
    public PlayerFall fallState { get; private set; }
    public PlayerJump jumpState { get; private set; }

    public PlayerAttack attackState { get; private set; }
    public PlayerDefend defendState { get; private set; }
    public PlayerDodge dodgeState { get; private set; }
    public PlayerDefeated defeatedState { get; private set; }
    public PlayerHealth Health { get; private set; }
    public bool IsDefeated => ActiveState == defeatedState;

    [Header("Attacking")]
    [SerializeField] private int damage = 10;
    [HideInInspector] public Hitbox hitbox;
    public int BaseDamage => damage;

    private void Awake()
    {
        stateMachine = new PlayerStateMachine();

        SetupStates();
    }

    private void SetupStates()
    {
        idleState = new PlayerIdle(this, stateMachine, "");
        moveState = new PlayerMove(this, stateMachine, "move");
        attackState = new PlayerAttack(this, stateMachine, "attack");
        dodgeState = new PlayerDodge(this, stateMachine, "dodge");
        defendState = new PlayerDefend(this, stateMachine, "defend");
        defeatedState = new PlayerDefeated(this, stateMachine, "");

        jumpState = new PlayerJump(this, stateMachine, "jump");
        fallState = new PlayerFall(this, stateMachine, "fall");
    }

    private void Start()
    {
        movesManager.Initialize(this);
        stateMachine.Initialize(idleState);

        hitbox = GetComponentInChildren<Hitbox>();
        Feedback = gameObject.AddComponent<Attack.CombatFeedback>();
        HitPause = gameObject.AddComponent<Attack.HitPause>();
        hitbox.Confirmed += OnHit;
        Health = GetComponent<PlayerHealth>();
        if (Health) Health.Defeated += Defeat;
    }

    // Leaving the current state cancels its attack, motion and holds. Lock-on and buffered input are cleared here.
    public void Defeat()
    {
        if (IsDefeated) return;
        GetComponent<EnemyLockOn>()?.ClearTarget();
        stateMachine.ChangeState(defeatedState);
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
        HitPause.Begin(anim, playerLocamotion.rb, feedback.hitStop);
        if (hit.hurtbox.HurtResponder is ICombatTarget enemy)
            enemy.Pause(feedback.hitStop);
    }

    private void OnDestroy()
    {
        if (hitbox) hitbox.Confirmed -= OnHit;
        if (Health) Health.Defeated -= Defeat;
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

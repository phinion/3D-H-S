using Attack;
using UnityEngine;

// Health and hit reaction for a character. Invulnerability comes from the character's own defence state;
// nothing else about the current action matters. The character listens to Hurt and Defeated and changes
// state; nothing here does.
public class CharacterHealth : MonoBehaviour, ICombatTarget, IDamageable
{
    [SerializeField, Min(1)] private int maxHealth = 100;
    [SerializeField, Min(0), Tooltip("Hits weaker than this still hurt but do not stagger.")] private int resistance;
    [SerializeField, Range(0, 1)] private float knockbackResistance;
    [SerializeField, Tooltip("Keeps repeated hits from stunning this character for ever.")]
    private RecoverySettings recovery = new RecoverySettings();

    Vitals vitals;
    HitReactor reactor;
    HitReactor Reactor => reactor ??= new HitReactor(this, GetComponent<Rigidbody>())
    {
        Animator = GetComponentInChildren<Animator>(), Resistance = resistance, KnockbackResistance = knockbackResistance,
        Chain = new StunChain(recovery)
    };

    public Vitals Vitals => vitals ??= new Vitals(maxHealth);
    public event System.Action Defeated;
    // Raised once per hit that reached this character, saying what became of it.
    public event System.Action<HitOutcome, HitData> Resolved;
    // Raised for hits strong enough to stagger, before the reaction moves the body.
    public event System.Action<HitData> Hurt;
    public bool Juggled => reactor?.Juggled == true;
    // Stunned, held or slamming. Whoever drives the character must wait.
    public bool Disabled => reactor?.Disabled == true;
    // Held in the air or being driven into the ground by an attacker.
    public bool AirControlled => reactor != null && (reactor.Juggled || reactor.Slamming);
    // Set from Hurt, before the reaction moves the body, when a knockdown clip does the moving.
    public bool CarriedByClip { get => Reactor.CarriedByClip; set => Reactor.CarriedByClip = value; }
    public float KnockbackScale => 1f - knockbackResistance;
    // While set, hits cost health but never stagger. Used while standing up from a knockdown.
    public bool Armored { get; set; }
    // Hits still react, report and push, but health never drops. For training dummies.
    public bool Invincible { get; set; }

    private void Awake()
    {
        foreach (var box in GetComponentsInChildren<Hurtbox>(true)) box.HurtResponder = this;
    }

    // Per-variant data, for example from an enemy profile. Call before the first hit.
    public void Configure(int maxHealth, int resistance, float knockbackResistance)
    {
        this.maxHealth = Mathf.Max(1, maxHealth);
        this.resistance = Mathf.Max(0, resistance);
        this.knockbackResistance = Mathf.Clamp01(knockbackResistance);
        vitals = null;
        reactor = null;
    }

    IDefender defender;
    object lastAvoidedSwing;

    // A hit that finds the character invulnerable never lands, and is not recorded against the swing, so the
    // same swing can still connect if the window closes before it ends.
    public bool CheckHit(HitData hit)
    {
        if (!isActiveAndEnabled || Vitals.Defeated) return false;
        defender ??= GetComponent<IDefender>();
        var state = defender?.Defense ?? DefenseState.None;
        var outcome = DefenseResolver.Resolve(state, hit.reaction?.bypass ?? DefenseBypass.None);
        if (!DefenseResolver.Avoided(outcome)) return true;
        // Report once per swing, not once per overlap check.
        var swing = hit.hitDetector?.HitResponder;
        if (!ReferenceEquals(swing, lastAvoidedSwing))
        {
            lastAvoidedSwing = swing;
            Resolved?.Invoke(outcome, hit);
        }
        return false;
    }

    public void Response(HitData hit)
    {
        defender ??= GetComponent<IDefender>();
        var guard = defender?.Guard ?? GuardState.None;
        var outcome = GuardResolver.Resolve(guard, hit.reaction?.bypass ?? DefenseBypass.None,
            hit.attacker ? hit.attacker.position : guard.Position, hit.damage);
        Resolved?.Invoke(outcome, hit);
        switch (outcome)
        {
            case HitOutcome.Parried:
                // The swing is turned back on its owner. Nothing reaches the defender.
                StaggerAttacker(hit, guard.Settings);
                return;
            case HitOutcome.Blocked:
                Land(hit, GuardResolver.Chip(guard, hit.damage), stagger: false);
                return;
            case HitOutcome.GuardBroken:
                hit.reaction = new HitReaction { damage = 0, stun = guard.Settings.breakStun, strength = int.MaxValue, knockback = 0.6f };
                Land(hit, GuardResolver.Chip(guard, hit.damage), stagger: true);
                return;
        }
        Land(hit, hit.damage, stagger: true);
    }

    void Land(HitData hit, int damage, bool stagger)
    {
        if (!Invincible && Vitals.Take(damage))
        {
            reactor?.Reset();
            Defeated?.Invoke();
            return;
        }
        if (!stagger || Armored || !Reactor.Accepts(hit)) return;
        Hurt?.Invoke(hit);
        Reactor.Apply(hit);
    }

    // Throws the attacker off balance with a hit of the defender's making.
    // The riposte lands like a heavy attack: it hurts, throws the attacker back and stuns it.
    void StaggerAttacker(HitData hit, GuardSettings settings)
    {
        if (!hit.attacker || !hit.attacker.TryGetComponent<CharacterHealth>(out var attackerHealth)) return;
        attackerHealth.Response(new HitData
        {
            damage = settings.parryDamage,
            attacker = transform,
            hitPoint = hit.hitPoint,
            hitNormal = -hit.hitNormal,
            reaction = new HitReaction { damage = settings.parryDamage, stun = settings.parryStun, strength = int.MaxValue, knockback = settings.parryKnockback }
        });
        attackerHealth.Pause(ParryHitStop);
    }

    public const float ParryHitStop = 0.12f;

    public void Pause(float seconds) => Reactor.Pause(seconds);

    public void ResetHealth()
    {
        Vitals.Reset();
        reactor?.Reset();
    }

    private void FixedUpdate() => reactor?.Tick(Time.fixedDeltaTime);
    private void OnCollisionEnter(Collision collision) => reactor?.Contact(collision);
    private void OnCollisionStay(Collision collision) => reactor?.Contact(collision);
    private void OnDisable() => reactor?.Release();
}

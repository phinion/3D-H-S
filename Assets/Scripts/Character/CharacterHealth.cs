using Attack;
using UnityEngine;

// Health and hit reaction for a character. It never inspects the current action, so a dodge gives no
// invulnerability. The character listens to Hurt and Defeated and changes state; nothing here does.
public class CharacterHealth : MonoBehaviour, ICombatTarget, IDamageable
{
    [SerializeField, Min(1)] private int maxHealth = 100;
    [SerializeField, Min(0), Tooltip("Hits weaker than this still hurt but do not stagger.")] private int resistance;
    [SerializeField, Range(0, 1)] private float knockbackResistance;

    Vitals vitals;
    HitReactor reactor;
    HitReactor Reactor => reactor ??= new HitReactor(this, GetComponent<Rigidbody>())
    {
        Animator = GetComponentInChildren<Animator>(), Resistance = resistance, KnockbackResistance = knockbackResistance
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

    public bool CheckHit(HitData hit) => isActiveAndEnabled && !Vitals.Defeated;

    public void Response(HitData hit)
    {
        Resolved?.Invoke(HitOutcome.Hit, hit);
        if (Vitals.Take(hit.damage))
        {
            reactor?.Reset();
            Defeated?.Invoke();
            return;
        }
        if (!Reactor.Accepts(hit)) return;
        Hurt?.Invoke(hit);
        Reactor.Apply(hit);
    }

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

using Attack;
using UnityEngine;

public class EnemyDummy : MonoBehaviour, ICombatTarget
{
    [SerializeField] private Rigidbody rb;
    [SerializeField] private Animator anim;
    [SerializeField, Min(0)] private int resistance;
    [SerializeField, Range(0, 1)] private float knockbackResistance;
    [SerializeField, Tooltip("Zero keeps a practice target alive indefinitely."), Min(0)] private int health;

    public int DamageTaken { get; private set; }
    public bool Stunned => Time.time < stunUntil;
    float stunUntil;
    int strength;
    bool pushing;
    EnemyAirMotion air;
    HitPause pause;

    public void Pause(float seconds)
    {
        if (!isActiveAndEnabled || seconds <= 0) return;
        if (!pause) pause = gameObject.AddComponent<HitPause>();
        float previous = pause.Remaining;
        pause.Begin(anim, rb, seconds);
        if (Stunned) stunUntil += pause.Remaining - previous;
    }
    public bool Juggled => air?.Holding == true;

    private void Awake()
    {
        if (!rb) rb = GetComponent<Rigidbody>();
        foreach (var box in GetComponentsInChildren<Hurtbox>(true)) box.HurtResponder = this;
    }

    bool IHurtResponder.CheckHit(HitData hit) => isActiveAndEnabled && (health == 0 || DamageTaken < health);

    void IHurtResponder.Response(HitData hit)
    {
        DamageTaken += Mathf.Max(0, hit.damage);
        if (health > 0 && DamageTaken >= health)
        {
            gameObject.SetActive(false);
            return;
        }

        var response = hit.reaction ?? new HitReaction();
        if (response.strength < resistance || (Stunned && response.strength < strength)) return;
        // Restore the saved velocity before applying a new impulse during hitstop.
        if (pause) pause.Resume();
        strength = response.strength;
        stunUntil = Time.time + response.stun;
        if (anim) anim.SetTrigger("Hurt");
        if (!rb || rb.isKinematic) return;
        air ??= new EnemyAirMotion(rb);
        if (air.Begin(hit.attacker, response))
        {
            pushing = false;
            return;
        }
        var push = hit.DirectionFrom(rb.position) * (response.knockback * (1 - knockbackResistance));
        rb.linearVelocity = push + Vector3.up * rb.linearVelocity.y;
        pushing = push.sqrMagnitude > 0;
    }

    private void OnEnable()
    {
        if (rb) CharacterContacts.Register(rb);
    }

    private void OnDisable()
    {
        if (rb) CharacterContacts.Unregister(rb);
        if (pause) pause.Resume();
        air?.Release();
    }

    private void OnCollisionEnter(Collision collision) => CheckLanding(collision);
    private void OnCollisionStay(Collision collision) => CheckLanding(collision);

    private void CheckLanding(Collision collision)
    {
        if (air?.Slamming != true) return;
        for (int i = 0; i < collision.contactCount; i++)
        {
            if (collision.GetContact(i).normal.y < 0.5f) continue;
            air.Release();
            stunUntil = Mathf.Max(stunUntil, Time.time + 0.2f);
            return;
        }
    }

    private void FixedUpdate()
    {
        if (pause && pause.Active) return;
        air?.Tick(Time.fixedDeltaTime);
        if (!pushing || !rb || rb.isKinematic) return;
        var velocity = rb.linearVelocity;
        float decay = Stunned ? Mathf.Exp(-6 * Time.fixedDeltaTime) : 0;
        rb.linearVelocity = new Vector3(velocity.x * decay, velocity.y, velocity.z * decay);
        if (!Stunned) pushing = false;
    }
}

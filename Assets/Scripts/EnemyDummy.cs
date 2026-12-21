using Attack;
using UnityEngine;

public class EnemyDummy : MonoBehaviour, IHurtResponder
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
        strength = response.strength;
        stunUntil = Time.time + response.stun;
        if (anim) anim.SetTrigger("Hurt");
        if (!rb || rb.isKinematic) return;
        var push = hit.DirectionFrom(rb.position) * (response.knockback * (1 - knockbackResistance));
        rb.linearVelocity = push + Vector3.up * rb.linearVelocity.y;
        pushing = push.sqrMagnitude > 0;
    }

    private void FixedUpdate()
    {
        if (!pushing || !rb || rb.isKinematic) return;
        var velocity = rb.linearVelocity;
        float decay = Stunned ? Mathf.Exp(-6 * Time.fixedDeltaTime) : 0;
        rb.linearVelocity = new Vector3(velocity.x * decay, velocity.y, velocity.z * decay);
        if (!Stunned) pushing = false;
    }
}

using Attack;
using UnityEngine;

namespace Enemies
{
    // Health, hit response, knockback, stun and juggle for anything the player can hit. It makes no AI
    // decisions; EnemyController drives behaviour from its events. Health 0 is an unlimited practice target.
    public sealed class EnemyBody : MonoBehaviour, ICombatTarget, IDamageable
    {
        [SerializeField] private Rigidbody rb;
        [SerializeField] private Animator anim;
        [SerializeField, Min(0)] private int resistance;
        [SerializeField, Range(0, 1)] private float knockbackResistance;
        [SerializeField, Tooltip("Zero keeps a practice target alive indefinitely. An EnemyController overrides this from its profile."), Min(0)]
        private int health;

        [SerializeField, Tooltip("Keep a defeated target visible this long before it switches off."), Min(0)]
        private float despawnDelay;

        Vitals vitals;
        public Vitals Vitals => vitals ??= new Vitals(health);
        public int DamageTaken => Vitals.Taken;
        public bool IsDefeated => Vitals.Defeated;
        public event System.Action<HitData> Hurt;
        public event System.Action Defeated;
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
        public bool Paused => pause && pause.Active;
        // Held, slamming or stunned: the body belongs to the hit response, not to AI.
        public bool Disabled => Stunned || Juggled || air?.Slamming == true;

        // Applies per-variant data. Call before the first hit.
        public void Configure(int maxHealth, int resistance, float knockbackResistance)
        {
            health = Mathf.Max(0, maxHealth);
            this.resistance = Mathf.Max(0, resistance);
            this.knockbackResistance = Mathf.Clamp01(knockbackResistance);
            vitals = null;
        }

        private void Awake()
        {
            if (!rb) rb = GetComponent<Rigidbody>();
            foreach (var box in GetComponentsInChildren<Hurtbox>(true)) box.HurtResponder = this;
        }

        bool IHurtResponder.CheckHit(HitData hit) => isActiveAndEnabled && !Vitals.Defeated;

        void IHurtResponder.Response(HitData hit)
        {
            if (Vitals.Take(hit.damage))
            {
                Defeated?.Invoke();
                if (despawnDelay > 0) Invoke(nameof(Despawn), despawnDelay);
                else Despawn();
                return;
            }

            var response = hit.reaction ?? new HitReaction();
            if (response.strength < resistance || (Stunned && response.strength < strength)) return;
            Hurt?.Invoke(hit);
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

        private void Despawn() => gameObject.SetActive(false);

        // Restores a defeated or damaged target to its starting condition. Safe on an inactive object.
        public void ResetTarget()
        {
            CancelInvoke(nameof(Despawn));
            gameObject.SetActive(true);
            Vitals.Reset();
            stunUntil = 0;
            strength = 0;
            pushing = false;
            if (pause) pause.Resume();
            air?.Release();
            if (rb && !rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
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
}

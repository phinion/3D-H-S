using Attack;
using UnityEngine;

namespace Enemies
{
    // A hittable target that is not a full character: the practice dummy and simple props. Health comes
    // from Vitals and the reaction from the same HitReactor characters use. Health 0 is unlimited.
    public sealed class EnemyBody : MonoBehaviour, ICombatTarget, IDamageable
    {
        [SerializeField] private Rigidbody rb;
        [SerializeField] private Animator anim;
        [SerializeField, Min(0)] private int resistance;
        [SerializeField, Range(0, 1)] private float knockbackResistance;
        [SerializeField, Tooltip("Zero keeps a practice target alive indefinitely."), Min(0)]
        private int health;

        [SerializeField, Tooltip("Keep a defeated target visible this long before it switches off."), Min(0)]
        private float despawnDelay;

        Vitals vitals;
        HitReactor reactor;
        HitReactor Reactor => reactor ??= new HitReactor(this, rb)
        {
            Animator = anim, Resistance = resistance, KnockbackResistance = knockbackResistance
        };

        public Vitals Vitals => vitals ??= new Vitals(health);
        public int DamageTaken => Vitals.Taken;
        public bool IsDefeated => Vitals.Defeated;
        public event System.Action<HitData> Hurt;
        public event System.Action Defeated;
        public bool Stunned => Reactor.Stunned;
        public bool Juggled => Reactor.Juggled;
        public bool Paused => Reactor.Paused;
        public bool Disabled => Reactor.Disabled;

        public void Pause(float seconds) => Reactor.Pause(seconds);

        // Applies per-variant data. Call before the first hit.
        public void Configure(int maxHealth, int resistance, float knockbackResistance)
        {
            health = Mathf.Max(0, maxHealth);
            this.resistance = Mathf.Max(0, resistance);
            this.knockbackResistance = Mathf.Clamp01(knockbackResistance);
            vitals = null;
            reactor = null;
        }

        private void Awake()
        {
            if (!rb) rb = GetComponent<Rigidbody>();
            reactor = null;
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

            if (!Reactor.Accepts(hit)) return;
            Hurt?.Invoke(hit);
            Reactor.Apply(hit);
            if (anim) anim.SetTrigger("Hurt");
        }

        private void Despawn() => gameObject.SetActive(false);

        // Restores a defeated or damaged target to its starting condition. Safe on an inactive object.
        public void ResetTarget()
        {
            CancelInvoke(nameof(Despawn));
            gameObject.SetActive(true);
            Vitals.Reset();
            Reactor.Reset();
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
            reactor?.Release();
        }

        private void OnCollisionEnter(Collision collision) => reactor?.Contact(collision);
        private void OnCollisionStay(Collision collision) => reactor?.Contact(collision);

        private void FixedUpdate() => reactor?.Tick(Time.fixedDeltaTime);
    }
}

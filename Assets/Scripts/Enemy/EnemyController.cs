using UnityEngine;

namespace Enemies
{
    // Wires one enemy together: senses feed the brain, the brain picks the state, and this component
    // runs the matching movement or swing. Health and hit response stay in EnemyBody, which must sit on
    // the rigidbody root so lock-on and aerial tracking find it.
    [RequireComponent(typeof(EnemyBody), typeof(Rigidbody))]
    public sealed class EnemyController : MonoBehaviour
    {
        [SerializeField] private EnemyProfile profile;
        [SerializeField] private Hitbox hitbox;
        [SerializeField] private Transform target;
        [SerializeField] private CharacterHealth targetHealth;
        [SerializeField] private LayerMask obstacles = (1 << 0) | (1 << 6);
        [SerializeField, Min(0)] private float eyeHeight = 1.4f;
        [SerializeField, Min(0)] private float targetHeight = 1f;
        [SerializeField, Min(0)] private float turnDegreesPerSecond = 360f;
        [SerializeField, Min(0), Tooltip("Seconds between sight checks. Memory still bridges the gaps.")]
        private float sightInterval = 0.1f;

        EnemyBody dummy;
        EnemyBrain brain;
        EnemySenses senses;
        EnemyMover mover;
        EnemyAttackRunner runner;
        float nextSight;
        bool cachedSees;

        public EnemyProfile Profile => profile;
        public EnemyState State => brain?.State ?? EnemyState.Idle;
        public AttackStage Stage => runner?.Stage ?? AttackStage.None;
        public EnemyBrain Brain { get { Init(); return brain; } }

        private void Awake() => Init();

        private void OnEnable()
        {
            Init();
            brain?.Reset();
            senses?.Reset();
            runner?.Cancel();
            nextSight = 0;
        }

        private void OnDisable() => runner?.Cancel();

        private void OnDestroy()
        {
            if (!dummy) return;
            dummy.Hurt -= OnHurt;
            dummy.Defeated -= OnDefeated;
        }

        void Init()
        {
            if (brain != null) return;
            if (!profile || !profile.attack || !hitbox)
            {
                if (Application.isPlaying)
                {
                    Debug.LogError("EnemyController needs a profile with an attack and a hitbox.", this);
                    enabled = false;
                }
                return;
            }
            // Scene enemies cannot reference the player prefab instance, so unassigned targets resolve at start.
            if (!targetHealth) targetHealth = FindFirstObjectByType<CharacterHealth>();
            if (!target && targetHealth) target = targetHealth.transform;
            dummy = GetComponent<EnemyBody>();
            dummy.Configure(profile.maxHealth, profile.resistance, profile.knockbackResistance);
            brain = new EnemyBrain(profile.reach, profile.recoverSeconds);
            senses = new EnemySenses(profile.loseSeconds);
            mover = new EnemyMover(GetComponent<Rigidbody>(), turnDegreesPerSecond);
            runner = new EnemyAttackRunner(hitbox, transform);
            brain.Changed += OnStateChanged;
            dummy.Hurt += OnHurt;
            dummy.Defeated += OnDefeated;
        }

        void OnStateChanged(EnemyState from, EnemyState to)
        {
            if (from == EnemyState.Attack) runner.Cancel();
            if (to == EnemyState.Attack)
                runner.Begin(profile.attack, profile.damage, profile.attackSeconds, profile.ReachScale);
        }

        void OnHurt(HitData hit) => brain.Interrupt();
        void OnDefeated() => brain.Defeat();

        private void FixedUpdate() => Step(Time.time, Time.fixedDeltaTime);

        bool Sees()
        {
            var eye = transform.position + Vector3.up * eyeHeight;
            return EnemySenses.InView(transform.position, transform.forward, target.position,
                       profile.sightRange, profile.sightHalfAngle, profile.awarenessRadius) &&
                   EnemySenses.ClearLine(eye, target.position + Vector3.up * targetHeight, obstacles,
                           transform, target.root);
        }

        // One simulation step. Public so tests can drive it with explicit time.
        public void Step(float now, float dt)
        {
            Init();
            if (brain == null || dummy.Paused) return;
            bool alive = target && (!targetHealth || !targetHealth.Vitals.Defeated);
            if (alive && now >= nextSight)
            {
                cachedSees = Sees();
                nextSight = now + sightInterval;
            }
            bool sees = alive && cachedSees;
            if (!alive)
            {
                senses.Reset();
                runner.Cancel();
            }
            senses.Observe(now, sees, target ? target.position : default);
            bool known = alive && senses.Known(now);

            float distance = float.PositiveInfinity;
            if (known)
            {
                var flat = senses.LastKnown - transform.position;
                flat.y = 0;
                // A remembered position can be approached but never attacked.
                distance = sees ? flat.magnitude : Mathf.Max(flat.magnitude, profile.reach + 0.01f);
            }

            bool disabled = dummy.Disabled;
            brain.Tick(dt, new EnemyContext(known, distance, !runner.Running, disabled));
            if (disabled) return;

            switch (brain.State)
            {
                case EnemyState.Pursue:
                    mover.MoveToward(senses.LastKnown, profile.moveSpeed, now, dt);
                    break;
                case EnemyState.Attack:
                    mover.Stop();
                    if (alive && runner.Stage == AttackStage.Windup) mover.Face(target.position - transform.position, dt);
                    runner.Tick(dt);
                    break;
                case EnemyState.Idle:
                case EnemyState.Recover:
                    mover.Stop();
                    break;
            }
        }
    }
}

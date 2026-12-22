using UnityEngine;

namespace Attack
{
    // What a hit does to a body: stun, knockback, air hold, slam and hit pause. Every combatant owns one,
    // so a character and a practice target react by the same rules. It decides nothing about health or AI.
    public sealed class HitReactor
    {
        readonly Rigidbody body;
        readonly MonoBehaviour host;
        readonly EnemyAirMotion air;
        HitPause pause;
        float stunUntil;
        int strength;
        bool pushing;

        public Animator Animator { get; set; }
        public int Resistance { get; set; }
        public float KnockbackResistance { get; set; }
        // The reaction clip moves the body itself, so a push on top would fight it.
        public bool CarriedByClip { get; set; }
        // Optional. A practice target leaves it empty so combos can run as long as the tester likes.
        public StunChain Chain { get; set; }

        public HitReactor(MonoBehaviour host, Rigidbody body)
        {
            this.host = host;
            this.body = body;
            if (body) air = new EnemyAirMotion(body);
        }

        public bool Stunned => Time.time < stunUntil;
        public bool Juggled => air?.Holding == true;
        public bool Slamming => air?.Slamming == true;
        public bool Paused => pause && pause.Active;
        // Held, slamming or stunned: the body belongs to the hit response, not to whoever drives it.
        public bool Disabled => Stunned || Juggled || Slamming;

        // Weak hits still cost health but do not interrupt. Ask before announcing the hit.
        public bool Accepts(HitData hit)
        {
            int incoming = (hit.reaction ?? Default).strength;
            return incoming >= Resistance && (!Stunned || incoming >= strength) && (Chain?.CanStagger(Time.time) ?? true);
        }

        static readonly HitReaction Default = new HitReaction();

        // Call after anything the hit interrupts has been cancelled, so this owns gravity and velocity.
        public void Apply(HitData hit)
        {
            var response = hit.reaction ?? Default;
            // Restore the saved velocity before applying a new impulse during hitstop.
            if (pause) pause.Resume();
            strength = response.strength;
            stunUntil = Time.time + response.stun;
            Chain?.Staggered(Time.time);
            if (!body || body.isKinematic) return;
            if (air.Begin(hit.attacker, response))
            {
                pushing = false;
                return;
            }
            if (CarriedByClip)
            {
                pushing = false;
                body.linearVelocity = Vector3.up * body.linearVelocity.y;
                return;
            }
            var push = hit.DirectionFrom(body.position) * (response.knockback * (1 - Mathf.Clamp01(KnockbackResistance)));
            body.linearVelocity = push + Vector3.up * body.linearVelocity.y;
            pushing = push.sqrMagnitude > 0;
        }

        public void Pause(float seconds)
        {
            if (!host.isActiveAndEnabled || seconds <= 0) return;
            if (!pause && !host.TryGetComponent(out pause)) pause = host.gameObject.AddComponent<HitPause>();
            float previous = pause.Remaining;
            pause.Begin(Animator, body, seconds);
            if (Stunned) stunUntil += pause.Remaining - previous;
        }

        public void Tick(float dt)
        {
            Chain?.Update(Time.time, Disabled);
            if (Paused) return;
            air?.Tick(dt);
            if (!pushing || !body || body.isKinematic) return;
            var velocity = body.linearVelocity;
            float decay = Stunned ? Mathf.Exp(-6 * dt) : 0;
            body.linearVelocity = new Vector3(velocity.x * decay, velocity.y, velocity.z * decay);
            if (!Stunned) pushing = false;
        }

        // A slam ends on the first surface that can be stood on.
        public void Contact(Collision collision)
        {
            if (!Slamming) return;
            for (int i = 0; i < collision.contactCount; i++)
            {
                if (collision.GetContact(i).normal.y < 0.5f) continue;
                air.Release();
                stunUntil = Mathf.Max(stunUntil, Time.time + 0.2f);
                return;
            }
        }

        // Lets go of the body without clearing the stun timer. Used when the object switches off.
        public void Release()
        {
            if (pause) pause.Resume();
            air?.Release();
        }

        public void Reset()
        {
            stunUntil = 0;
            strength = 0;
            Chain?.Reset();
            pushing = false;
            Release();
        }
    }
}

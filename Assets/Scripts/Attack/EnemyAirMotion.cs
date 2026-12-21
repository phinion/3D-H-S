using UnityEngine;

namespace Attack
{
    // Follow the attacker's actual rise. A missed follow-up releases the target automatically.
    public sealed class EnemyAirMotion
    {
        readonly Rigidbody body;
        Transform source;
        float remaining;
        bool savedGravity;
        Vector3 offset;
        public bool Holding { get; private set; }
        public bool Slamming { get; private set; }

        public EnemyAirMotion(Rigidbody body) => this.body = body;

        public bool Begin(Transform attacker, HitReaction reaction)
        {
            if (!attacker || reaction.air == AirResponse.None)
            {
                Release();
                return false;
            }
            if (!Holding && !Slamming) savedGravity = body.useGravity;
            source = attacker;
            if (reaction.air == AirResponse.Slam)
            {
                Holding = false;
                Slamming = true;
                remaining = 1.5f;
                body.useGravity = true;
                body.linearVelocity = Vector3.down * reaction.slamSpeed;
                return true;
            }

            Holding = true;
            Slamming = false;
            remaining = reaction.holdSeconds;
            body.useGravity = false;
            body.linearVelocity = Vector3.zero;
            offset = Vector3.up * 0.95f + attacker.forward * 1.15f;
            return true;
        }

        public void Tick(float dt)
        {
            if (!Holding && !Slamming) return;
            remaining -= dt;
            if (remaining <= 0 || !source || !source.gameObject.activeInHierarchy)
            {
                Release();
                return;
            }
            if (!Holding) return;
            var delta = source.position + offset - body.position;
            // Bound the correction so a teleport cannot drag an enemy across the arena.
            if (delta.sqrMagnitude > 36f) { Release(); return; }
            body.linearVelocity = Vector3.ClampMagnitude(delta / Mathf.Max(0.04f, dt), 30f);
        }

        public void Release()
        {
            if (!Holding && !Slamming) return;
            if (body)
            {
                if (Holding && !body.isKinematic) body.linearVelocity = Vector3.zero;
                body.useGravity = savedGravity;
            }
            Holding = Slamming = false;
            source = null;
        }
    }
}

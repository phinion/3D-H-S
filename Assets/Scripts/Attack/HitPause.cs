using UnityEngine;

namespace Attack
{
    // Only the two actors stop. Input callbacks, the camera and the rest of the scene keep running.
    [DefaultExecutionOrder(-200)]
    public sealed class HitPause : MonoBehaviour
    {
        Animator animator;
        Rigidbody body;
        float previousSpeed, until;
        RigidbodyConstraints constraints;
        Vector3 velocity, angular;
        bool frozen;
        public bool Active { get; private set; }

        public float Remaining => Active ? Mathf.Max(0, until - Time.unscaledTime) : 0;

        public void Begin(Animator target, Rigidbody physics, float seconds)
        {
            if (seconds <= 0 || !isActiveAndEnabled) return;
            until = Mathf.Max(until, Time.unscaledTime + seconds);
            if (Active) return;
            Active = true;
            animator = target;
            body = physics;
            if (animator)
            {
                previousSpeed = animator.speed;
                animator.speed = 0;
            }
            frozen = body && !body.isKinematic;
            if (!frozen) return;
            constraints = body.constraints;
            velocity = body.linearVelocity;
            angular = body.angularVelocity;
            body.constraints = RigidbodyConstraints.FreezeAll;
        }

        void Update()
        {
            if (Active && Time.unscaledTime >= until) Resume();
        }

        void OnDisable() => Resume();

        public void Resume()
        {
            if (!Active) return;
            Active = false;
            until = 0;
            if (animator) animator.speed = previousSpeed;
            if (!frozen || !body) return;
            body.constraints = constraints;
            if (body.isKinematic) return;
            body.linearVelocity = velocity;
            body.angularVelocity = angular;
        }
    }
}

using UnityEngine;

namespace Enemies
{
    // Moves a rigidbody along a PathFollower. It uses no NavMeshAgent so the hit response keeps sole
    // control of the body.
    public sealed class EnemyMover
    {
        readonly Rigidbody body;
        readonly float turnDegrees;
        readonly PathFollower path = new PathFollower();

        public EnemyMover(Rigidbody body, float turnDegreesPerSecond)
        {
            this.body = body;
            turnDegrees = turnDegreesPerSecond;
        }

        public static Vector3 PickCorner(Vector3[] corners, Vector3 position, Vector3 fallback) =>
            PathFollower.PickCorner(corners, position, fallback);

        public void MoveToward(Vector3 goal, float speed, float now, float dt)
        {
            var direction = path.Direction(body.position, goal, now);
            if (direction == Vector3.zero)
            {
                Stop();
                return;
            }
            body.linearVelocity = direction * speed + Vector3.up * body.linearVelocity.y;
            Face(direction, dt);
        }

        public void Face(Vector3 direction, float dt)
        {
            direction.y = 0;
            if (direction.sqrMagnitude < 0.0001f) return;
            body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(direction), turnDegrees * dt);
        }

        public void Stop()
        {
            var velocity = body.linearVelocity;
            body.linearVelocity = new Vector3(0, velocity.y, 0);
        }
    }
}

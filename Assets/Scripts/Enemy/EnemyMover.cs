using UnityEngine;
using UnityEngine.AI;

namespace Enemies
{
    // Moves a rigidbody toward a goal. Follows NavMesh corners when baked data exists and steers
    // straight otherwise. It uses no NavMeshAgent so the hit response keeps sole control of the body.
    public sealed class EnemyMover
    {
        const float Arrive = 0.5f;
        readonly Rigidbody body;
        readonly float turnDegrees;
        readonly NavMeshPath path = new NavMeshPath();
        Vector3[] corners = System.Array.Empty<Vector3>();
        Vector3 lastGoal;
        float repathAt;
        bool partial;

        public EnemyMover(Rigidbody body, float turnDegreesPerSecond)
        {
            this.body = body;
            turnDegrees = turnDegreesPerSecond;
        }

        public static Vector3 PickCorner(Vector3[] corners, Vector3 position, Vector3 fallback)
        {
            for (int i = 1; i < corners.Length; i++)
            {
                var flat = corners[i] - position;
                flat.y = 0;
                if (flat.sqrMagnitude > Arrive * Arrive) return corners[i];
            }
            return fallback;
        }

        void Refresh(Vector3 goal, float now)
        {
            if (now < repathAt && (goal - lastGoal).sqrMagnitude < 1f) return;
            repathAt = now + 0.3f;
            lastGoal = goal;
            corners = System.Array.Empty<Vector3>();
            partial = false;
            if (!NavMesh.SamplePosition(body.position, out var from, 2f, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(goal, out var to, 2f, NavMesh.AllAreas) ||
                !NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) ||
                path.status == NavMeshPathStatus.PathInvalid) return;
            corners = path.corners;
            partial = path.status == NavMeshPathStatus.PathPartial;
        }

        public void MoveToward(Vector3 goal, float speed, float now, float dt)
        {
            Refresh(goal, now);
            var next = PickCorner(corners, body.position, partial ? body.position : goal);
            var direction = next - body.position;
            direction.y = 0;
            if (direction.sqrMagnitude < 0.0001f)
            {
                Stop();
                return;
            }
            direction.Normalize();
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

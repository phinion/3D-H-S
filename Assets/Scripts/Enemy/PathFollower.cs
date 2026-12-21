using UnityEngine;
using UnityEngine.AI;

namespace Enemies
{
    // Turns "get to that point" into "head this way now". Follows NavMesh corners when baked data exists
    // and points straight at the goal otherwise. It moves nothing.
    public sealed class PathFollower
    {
        const float Arrive = 0.5f;
        readonly NavMeshPath path = new NavMeshPath();
        Vector3[] corners = System.Array.Empty<Vector3>();
        Vector3 lastGoal;
        float repathAt = float.NegativeInfinity;
        bool partial;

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

        void Refresh(Vector3 position, Vector3 goal, float now)
        {
            if (now < repathAt && (goal - lastGoal).sqrMagnitude < 1f) return;
            repathAt = now + 0.3f;
            lastGoal = goal;
            corners = System.Array.Empty<Vector3>();
            partial = false;
            if (!NavMesh.SamplePosition(position, out var from, 2f, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(goal, out var to, 2f, NavMesh.AllAreas) ||
                !NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) ||
                path.status == NavMeshPathStatus.PathInvalid) return;
            corners = path.corners;
            partial = path.status == NavMeshPathStatus.PathPartial;
        }

        // Flat unit direction toward the next waypoint, or zero when there is nowhere left to go.
        public Vector3 Direction(Vector3 position, Vector3 goal, float now)
        {
            Refresh(position, goal, now);
            var direction = PickCorner(corners, position, partial ? position : goal) - position;
            direction.y = 0;
            return direction.sqrMagnitude < 0.0001f ? Vector3.zero : direction.normalized;
        }
    }
}

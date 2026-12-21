using UnityEngine;

namespace Enemies
{
    // Sight, close awareness and a short memory. Reports what is known; never moves anything.
    public sealed class EnemySenses
    {
        readonly float loseSeconds;
        float lastSeen = float.NegativeInfinity;

        // Shared scratch buffer. Sight checks run on the main thread one at a time.
        static readonly RaycastHit[] Hits = new RaycastHit[16];

        public Vector3 LastKnown { get; private set; }

        public EnemySenses(float loseSeconds) => this.loseSeconds = loseSeconds;

        // Flat range and view cone. Anything inside the awareness radius is noticed from any direction.
        public static bool InView(Vector3 origin, Vector3 forward, Vector3 point,
            float range, float halfAngle, float awarenessRadius)
        {
            var delta = point - origin;
            delta.y = 0;
            forward.y = 0;
            float distance = delta.magnitude;
            if (distance <= awarenessRadius) return true;
            return distance <= range && Vector3.Angle(forward, delta) <= halfAngle;
        }

        // Colliders under the ignored roots (the viewer and the viewed) never block the line, otherwise the
        // player's own collider would hide the player.
        public static bool ClearLine(Vector3 from, Vector3 to, LayerMask obstacles,
            Transform ignoreA = null, Transform ignoreB = null)
        {
            var delta = to - from;
            int count = Physics.RaycastNonAlloc(from, delta, Hits, delta.magnitude, obstacles, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var t = Hits[i].collider.transform;
                if (ignoreA && t.IsChildOf(ignoreA)) continue;
                if (ignoreB && t.IsChildOf(ignoreB)) continue;
                return false;
            }
            return true;
        }

        public void Observe(float now, bool visible, Vector3 position)
        {
            if (!visible) return;
            lastSeen = now;
            LastKnown = position;
        }

        public bool Known(float now) => now - lastSeen <= loseSeconds;

        public void Reset() => lastSeen = float.NegativeInfinity;
    }
}

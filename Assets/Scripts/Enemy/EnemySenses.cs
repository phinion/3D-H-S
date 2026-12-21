using UnityEngine;

namespace Enemies
{
    // Sight, close awareness and a short memory. Reports what is known; never moves anything.
    public sealed class EnemySenses
    {
        readonly float loseSeconds;
        float lastSeen = float.NegativeInfinity;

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

        public static bool ClearLine(Vector3 from, Vector3 to, LayerMask obstacles) =>
            !Physics.Linecast(from, to, obstacles, QueryTriggerInteraction.Ignore);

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

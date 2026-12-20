using UnityEditor;
using UnityEngine;

namespace CombatAuthoring
{
    internal enum DragPart { None, Start, End, Body, Closed }

    // Both timelines supply a normalized displacement from the initial press.
    internal struct TimingDrag
    {
        public DragPart Part { get; private set; }
        readonly float start, end;

        public TimingDrag(DragPart part, float start, float end)
        {
            Part = part;
            this.start = start;
            this.end = end;
        }

        public void Apply(float delta, float frames, SerializedProperty first, SerializedProperty last)
        {
            float Snap(float t) => frames > 0 && t > 0 && t < 1 ? Mathf.Round(t * frames) / frames : t;
            if (Part == DragPart.Closed && delta != 0)
                Part = delta < 0 ? DragPart.Start : DragPart.End;

            switch (Part)
            {
                case DragPart.Body:
                    // Snap the displacement so an off-frame window keeps its exact duration.
                    if (frames > 0 && delta > -start && delta < 1 - end)
                        delta = Mathf.Round(delta * frames) / frames;
                    delta = Mathf.Clamp(delta, -start, 1 - end);
                    first.floatValue = start + delta;
                    last.floatValue = end + delta;
                    break;
                case DragPart.Start:
                    first.floatValue = delta == 0 ? start : Mathf.Clamp(Snap(start + delta), 0, end);
                    break;
                case DragPart.End:
                    last.floatValue = delta == 0 ? end : Mathf.Clamp(Snap(end + delta), start, 1);
                    break;
            }
        }
    }
}

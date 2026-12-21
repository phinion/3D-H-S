using Attack;
using UnityEditor;
using UnityEngine;

namespace CombatAuthoring
{
    // The preview renders to a texture, so picking and drawing share the same GUI projection.
    internal sealed class ShapeHandles
    {
        internal enum Mode { Move, Rotate, Size }
        public Mode Tool { get => mode; set => mode = value; }
        static readonly string[] Modes = { "Move", "Rotate", "Size" };
        static readonly Vector3[] Axes = { Vector3.right, Vector3.up, Vector3.forward };
        static readonly Color[] Colors = { new Color(1, 0.35f, 0.28f), new Color(0.4f, 1, 0.36f), new Color(0.3f, 0.63f, 1) };
        Mode mode;
        HitboxShape initial;
        Vector2 start, direction;
        int axis, control, undoGroup;
        public bool Dragging => control != 0 && GUIUtility.hotControl == control;

        public void Toolbar(Rect rect, HitboxKind kind)
        {
            if (kind == HitboxKind.Sphere && mode == Mode.Rotate) mode = Mode.Move;
            rect.width /= 3;
            for (int i = 0; i < Modes.Length; i++)
            {
                using (new EditorGUI.DisabledScope(kind == HitboxKind.Sphere && i == (int)Mode.Rotate))
                    if (GUI.Toggle(rect, (int)mode == i, Modes[i], EditorStyles.miniButton)) mode = (Mode)i;
                rect.x += rect.width;
            }
        }

        public bool Draw(Camera camera, Rect view, ref HitboxShape shape, Transform anchor)
        {
            var e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive);
            var rotation = anchor.rotation * Quaternion.Euler(shape.rotation);
            var center = anchor.position + anchor.rotation * shape.offset;
            Vector2 Project(Vector3 p)
            {
                var v = camera.WorldToViewportPoint(p);
                return new Vector2(v.x * view.width, (1 - v.y) * view.height);
            }

            if (Dragging)
            {
                if (e.type == EventType.MouseUp || e.type == EventType.Ignore)
                {
                    GUIUtility.hotControl = control = 0;
                    Undo.CollapseUndoOperations(undoGroup);
                    e.Use();
                }
                else if (e.type == EventType.MouseDrag)
                {
                    float amount = Vector2.Dot(e.mousePosition - start, direction) / direction.sqrMagnitude;
                    shape = initial;
                    if (mode == Mode.Move) shape.offset[axis] += amount;
                    else if (mode == Mode.Rotate)
                        shape.rotation = (Quaternion.Euler(initial.rotation) *
                            Quaternion.AngleAxis(amount * Mathf.Rad2Deg, Axes[axis])).eulerAngles;
                    else Resize(ref shape, axis, amount);
                    GUI.changed = true;
                    e.Use();
                    return true;
                }
            }

            bool picking = e.type == EventType.MouseDown && e.button == 0 && !e.shift &&
                GUIUtility.hotControl == 0 && new Rect(Vector2.zero, view.size).Contains(e.mousePosition);
            if (!picking && e.type != EventType.Repaint) return false;
            float depth = camera.WorldToViewportPoint(center).z;
            if (depth <= camera.nearClipPlane) return false;
            float unit = 2 * depth * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f) / view.height;
            float best = 8;
            int closest = -1;
            Vector2 drag = default;
            var origin = Project(center);
            var oldColor = Handles.color;

            void Segment(Vector2 a, Vector2 b, int i, Vector2 vector, bool knob)
            {
                if (picking)
                {
                    float d = HandleUtility.DistancePointToLineSegment(e.mousePosition, a, b);
                    if (d >= best || vector.sqrMagnitude < 1) return;
                    best = d;
                    closest = i;
                    drag = vector;
                    return;
                }
                Handles.color = Dragging && i == axis ? Color.yellow : Colors[i];
                Handles.DrawAAPolyLine(3, a, b);
                if (knob) EditorGUI.DrawRect(new Rect(b.x - 4, b.y - 4, 8, 8), Handles.color);
            }

            for (int i = 0; i < 3; i++)
            {
                if (mode == Mode.Rotate)
                {
                    var u = rotation * Axes[(i + 1) % 3] * (54 * unit);
                    var v = rotation * Axes[(i + 2) % 3] * (54 * unit);
                    Vector2 Ring(float t) => Project(center + u * Mathf.Cos(t) + v * Mathf.Sin(t));
                    const float step = Mathf.PI / 24;
                    var a = Ring(0);
                    for (int j = 1; j <= 48; j++)
                    {
                        var b = Ring(j * step);
                        Segment(a, b, i, (b - a) / step, false);
                        a = b;
                    }
                    continue;
                }
                if (mode == Mode.Move)
                {
                    var delta = Project(center + anchor.rotation * Axes[i] * (65 * unit)) - origin;
                    if (delta.magnitude > 8)
                        Segment(origin + delta.normalized * 7, origin + delta, i, delta / (65 * unit), true);
                    continue;
                }

                float extent = shape.kind == HitboxKind.Box ? shape.size[i] * 0.5f :
                    shape.kind == HitboxKind.Capsule && i == 1 ? Mathf.Max(shape.radius, shape.height * 0.5f) : shape.radius;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var normal = rotation * Axes[i] * sign;
                    var end = Project(center + normal * Mathf.Max(14 * unit, extent));
                    var delta = Project(center + normal * unit) - origin;
                    if (delta.magnitude > 0.15f)
                        Segment(end - delta.normalized * 10, end, i, delta / unit, true);
                }
            }
            Handles.color = oldColor;
            if (closest >= 0)
            {
                initial = shape;
                axis = closest;
                direction = drag;
                start = e.mousePosition;
                control = GUIUtility.hotControl = id;
                undoGroup = Undo.GetCurrentGroup();
                e.Use();
            }
            return false;
        }

        static void Resize(ref HitboxShape shape, int axis, float amount)
        {
            if (shape.kind == HitboxKind.Box)
                shape.size[axis] = Mathf.Max(0.01f, shape.size[axis] + amount * 2);
            else if (shape.kind == HitboxKind.Capsule && axis == 1)
                shape.height = Mathf.Max(shape.radius * 2, shape.height + amount * 2);
            else
            {
                shape.radius = Mathf.Max(0.01f, shape.radius + amount);
                if (shape.kind == HitboxKind.Capsule) shape.height = Mathf.Max(shape.height, shape.radius * 2);
            }
        }
    }
}

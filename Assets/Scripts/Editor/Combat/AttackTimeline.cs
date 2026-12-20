using UnityEditor;
using UnityEngine;

namespace CombatAuthoring
{
    internal sealed class AttackTimeline
    {
        Vector2 scroll;
        enum DragPart { None, Start, End, Body, Collapsed }
        DragPart drag;
        float pressX, originalStart, originalEnd;
        static readonly Color Damage = new Color(0.94f, 0.36f, 0.28f);
        static readonly Color Shape = new Color(0.24f, 0.8f, 0.85f);

        public void Draw(Rect area, SerializedProperty phase, SerializedProperty commit, float progress,
            AnimationClip clip)
        {
            var shapes = phase.FindPropertyRelative("hitboxes");
            int rows = 5 + shapes.arraySize + (commit != null ? 1 : 0);
            float width = area.width - 18;
            scroll = GUI.BeginScrollView(area, scroll, new Rect(0, 0, width, rows * 23));
            int row = 0;
            var damage = phase.FindPropertyRelative("damage");
            if (commit != null) Track("Commit", commit, Color.white, true);
            Track("Damage", damage, Damage);
            for (int i = 0; i < shapes.arraySize; ++i)
            {
                var shape = shapes.GetArrayElementAtIndex(i);
                var kind = shape.FindPropertyRelative("kind");
                var custom = shape.FindPropertyRelative("overrideDamageWindow");
                string label = (i + 1) + "   " + kind.enumDisplayNames[kind.enumValueIndex];
                var window = shape.FindPropertyRelative("damageWindow");
                var toggle = new GUIContent(custom.boolValue ? "Custom" : "Linked",
                    "Linked shapes follow Damage. Click to edit this shape independently.");
                if (GUI.Button(new Rect(127, row * 23 + 1, 57, 19), toggle, EditorStyles.miniButton))
                {
                    custom.boolValue = !custom.boolValue;
                    if (custom.boolValue && window.FindPropertyRelative("start").floatValue ==
                        window.FindPropertyRelative("end").floatValue)
                        window.boxedValue = damage.boxedValue;
                }
                using (new EditorGUI.DisabledScope(!custom.boolValue))
                    Track(label, custom.boolValue ? window : damage, Shape);
            }
            Track("Input buffer", phase.FindPropertyRelative("buffer"), new Color(0.28f, 0.62f, 1));
            Track("Combo", phase.FindPropertyRelative("combo"), new Color(0.26f, 0.8f, 0.5f));
            Track("Dodge cancel", phase.FindPropertyRelative("dodgeCancel"), new Color(0.76f, 0.52f, 1));
            Track("Move cancel", phase.FindPropertyRelative("movementCancel"), new Color(1, 0.75f, 0.25f));
            GUI.EndScrollView();

            void Track(string label, SerializedProperty property, Color color, bool single = false)
            {
                float y = row++ * 23;
                var bar = new Rect(188, y + 2, width - 245, 18);
                GUI.Label(new Rect(6, y, 120, 21), label, EditorStyles.miniLabel);
                var start = single ? null : property.FindPropertyRelative("start");
                var end = single ? property : property.FindPropertyRelative("end");
                DrawBar(bar, start, end, color, clip ? clip.length * clip.frameRate : 0);
                float a = start?.floatValue ?? 0f, b = end.floatValue;
                EditorGUI.DrawRect(new Rect(bar.x + progress * bar.width, y, 1, 22), Color.white);
                string Range(float t) => clip ? Mathf.RoundToInt(t * clip.length * clip.frameRate).ToString() : t.ToString("0.00");
                string value = single ? Range(b) : a >= b ? "Off" : Range(a) + " - " + Range(b);
                GUI.Label(new Rect(bar.xMax + 6, y, 54, 20), value, EditorStyles.miniLabel);
            }
        }

        void DrawBar(Rect bar, SerializedProperty start, SerializedProperty end, Color color, float frames)
        {
            int id = GUIUtility.GetControlID(FocusType.Passive);
            var e = Event.current;
            float a = start?.floatValue ?? 0f, b = end.floatValue;
            float left = bar.x + a * bar.width, right = bar.x + b * bar.width;
            // Keep the middle draggable even on very short windows.
            float inset = Mathf.Clamp((right - left) * 0.25f, 0, 3);
            var first = new Rect(left - 5, bar.y, 5 + inset, bar.height);
            var last = start == null ? new Rect(right - 4, bar.y, 8, bar.height) :
                new Rect(right - inset, bar.y, 5 + inset, bar.height);
            var body = new Rect(left + inset, bar.y + 3, Mathf.Max(0, right - left - 2 * inset), 12);
            bool range = start != null;
            if (e.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(new Rect(bar.x, bar.center.y - 2, bar.width, 4), new Color(0, 0, 0, 0.35f));
                if (!GUI.enabled) color.a *= 0.4f;
                if (b > a) EditorGUI.DrawRect(new Rect(left, bar.y + 3, right - left, 12), color * new Color(1, 1, 1, 0.65f));
                if (range) EditorGUI.DrawRect(first, color);
                EditorGUI.DrawRect(last, color);
                if (GUI.enabled)
                {
                    if (range) EditorGUIUtility.AddCursorRect(first, MouseCursor.ResizeHorizontal);
                    EditorGUIUtility.AddCursorRect(last, MouseCursor.ResizeHorizontal);
                    if (range && body.width > 0) EditorGUIUtility.AddCursorRect(body, MouseCursor.Pan);
                }
            }

            if (e.type == EventType.MouseDown && e.button == 0 && GUI.enabled && GUIUtility.hotControl == 0)
            {
                var mouse = e.mousePosition;
                drag = range && first.Contains(mouse) ? DragPart.Start :
                    last.Contains(mouse) ? DragPart.End :
                    range && body.Contains(mouse) ? DragPart.Body : DragPart.None;
                if (drag == DragPart.None) return;
                if (range && a == b) drag = DragPart.Collapsed;
                GUIUtility.hotControl = id;
                pressX = mouse.x;
                originalStart = a;
                originalEnd = b;
                e.Use();
            }
            if (GUIUtility.hotControl != id) return;
            if (e.type == EventType.MouseUp || e.type == EventType.Ignore)
            {
                GUIUtility.hotControl = 0;
                drag = DragPart.None;
                e.Use();
            }
            if (e.type != EventType.MouseDrag) return;

            float delta = (e.mousePosition.x - pressX) / bar.width;
            float Snap(float t) => frames > 0 && t > 0 && t < 1 ? Mathf.Round(t * frames) / frames : t;
            if (drag == DragPart.Body)
            {
                // Snap the displacement so an off-frame window keeps its exact duration.
                if (frames > 0 && delta > -originalStart && delta < 1 - originalEnd)
                    delta = Mathf.Round(delta * frames) / frames;
                delta = Mathf.Clamp(delta, -originalStart, 1 - originalEnd);
                start.floatValue = originalStart + delta;
                end.floatValue = originalEnd + delta;
            }
            else
            {
                if (drag == DragPart.Collapsed && delta != 0) drag = delta < 0 ? DragPart.Start : DragPart.End;
                if (drag == DragPart.Start)
                    start.floatValue = delta == 0 ? originalStart : Mathf.Clamp(Snap(originalStart + delta), 0, originalEnd);
                if (drag == DragPart.End)
                    end.floatValue = delta == 0 ? originalEnd : Mathf.Clamp(Snap(originalEnd + delta), originalStart, 1);
            }
            GUI.changed = true;
            e.Use();
        }
    }
}

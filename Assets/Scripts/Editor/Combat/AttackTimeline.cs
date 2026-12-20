using UnityEditor;
using UnityEngine;

namespace CombatAuthoring
{
    internal sealed class AttackTimeline
    {
        Vector2 scroll;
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
                float a = start?.floatValue ?? 0f, b = end.floatValue;
                EditorGUI.BeginChangeCheck();
                if (single) b = GUI.HorizontalSlider(bar, b, 0, 1);
                else EditorGUI.MinMaxSlider(bar, ref a, ref b, 0, 1);
                if (EditorGUI.EndChangeCheck())
                {
                    float frames = clip ? clip.length * clip.frameRate : 0;
                    float Snap(float t) => frames <= 0 || t >= 1 ? t : Mathf.Clamp01(Mathf.Round(t * frames) / frames);
                    if (start != null) start.floatValue = Snap(a);
                    end.floatValue = Snap(b);
                }
                if (a < b)
                    EditorGUI.DrawRect(new Rect(bar.x + a * bar.width, y + 16, (b - a) * bar.width, 3), color);
                EditorGUI.DrawRect(new Rect(bar.x + progress * bar.width, y, 1, 22), Color.white);
                string Range(float t) => clip ? Mathf.RoundToInt(t * clip.length * clip.frameRate).ToString() : t.ToString("0.00");
                string value = single ? Range(b) : a >= b ? "Off" : Range(a) + " - " + Range(b);
                GUI.Label(new Rect(bar.xMax + 6, y, 54, 20), value, EditorStyles.miniLabel);
            }
        }
    }
}

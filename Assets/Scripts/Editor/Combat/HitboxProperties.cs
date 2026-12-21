using Attack;
using UnityEditor;
using UnityEngine;

namespace CombatAuthoring
{
    internal static class HitboxProperties
    {
        public static SerializedProperty Shapes(SerializedProperty phase, bool impact, out bool inherited)
        {
            var shapes = phase.FindPropertyRelative(impact ? "impactHitboxes" : "hitboxes");
            inherited = impact && shapes.arraySize == 0;
            return inherited ? phase.FindPropertyRelative("hitboxes") : shapes;
        }

        public static string[] Labels(SerializedProperty shapes, bool inherited)
        {
            int count = Mathf.Max(1, shapes.arraySize);
            var labels = new string[count + 1];
            labels[0] = "View only";
            for (int i = 0; i < count; i++)
            {
                var kind = shapes.arraySize == 0 ? HitboxKind.WeaponCollider :
                    (HitboxKind)shapes.GetArrayElementAtIndex(i).FindPropertyRelative("kind").enumValueIndex;
                labels[i + 1] = $"{i + 1}   {kind}" + (inherited ? " (shared)" : "");
            }

            return labels;
        }
    }
}

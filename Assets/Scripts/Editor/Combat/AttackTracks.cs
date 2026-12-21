using System.Collections.Generic;
using Attack;
using UnityEditor;
using UnityEngine;

namespace CombatAuthoring
{
    internal static class AttackTracks
    {
        public static readonly (string Key, string Title, Color Color)[] Windows =
        {
            (nameof(AttackTiming.damage), "Damage", new Color(0.94f, 0.36f, 0.28f)),
            (nameof(AttackTiming.buffer), "Input buffer", new Color(0.28f, 0.62f, 1)),
            (nameof(AttackTiming.combo), "Combo", new Color(0.26f, 0.8f, 0.5f)),
            (nameof(AttackTiming.dodgeCancel), "Dodge cancel", new Color(0.76f, 0.52f, 1)),
            (nameof(AttackTiming.invulnerable), "Invulnerable", new Color(0.95f, 0.9f, 0.35f)),
            (nameof(AttackTiming.movementCancel), "Move cancel", new Color(1, 0.75f, 0.25f))
        };

        // Rows retain paths only. Both editors resolve them against the current serialized object.
        internal readonly struct Row
        {
            public readonly string Key, Title, Path, OverridePath;
            public readonly Color Color;
            public readonly bool Single;

            public Row(string key, string title, string path, Color color, bool single = false, string link = null)
            {
                Key = key;
                Title = title;
                Path = path;
                Color = color;
                Single = single;
                OverridePath = link;
            }
        }

        public static IEnumerable<Row> Rows(string phase, SerializedProperty shapes, string[] labels)
        {
            if (phase == nameof(AttackSO.timing))
                yield return new Row("commit", "Commit", nameof(AttackSO.commitTime), Color.white, single: true);
            foreach (var window in Windows)
            {
                yield return new Row(window.Key, window.Title, phase + "." + window.Key, window.Color);
                if (window.Key != nameof(AttackTiming.damage)) continue;
                for (int i = 0; i < shapes.arraySize; i++)
                {
                    var path = shapes.GetArrayElementAtIndex(i).propertyPath;
                    yield return new Row("shape-" + i, labels[i + 1], path + ".damageWindow",
                        new Color(0.24f, 0.8f, 0.85f), link: path + ".overrideDamageWindow");
                }
            }
        }

        public static void ToggleLink(SerializedProperty custom, SerializedProperty window, SerializedProperty damage)
        {
            custom.boolValue = !custom.boolValue;
            if (custom.boolValue && window.FindPropertyRelative("start").floatValue ==
                window.FindPropertyRelative("end").floatValue)
                window.boxedValue = damage.boxedValue;
        }
    }
}

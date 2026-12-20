using System.Collections.Generic;
using System.Linq;
using Attack;
using Moves;
using UnityEditor;
using UnityEngine;

namespace CombatAuthoring
{
    internal static class MoveRegistration
    {
        // Each branch is independent. Add a new path without changing the original combo.
        public static List<AttackSO[]> Paths(MovesManager manager)
        {
            var paths = new List<AttackSO[]>();
            if (!manager) return paths;
            using var data = new SerializedObject(manager);
            var moves = data.FindProperty("moves");
            for (int i = 0; i < moves.arraySize; i++)
            {
                var combo = moves.GetArrayElementAtIndex(i).FindPropertyRelative("combo");
                var path = new AttackSO[combo.arraySize];
                for (int j = 0; j < path.Length; j++)
                    path[j] = (AttackSO)combo.GetArrayElementAtIndex(j).objectReferenceValue;
                if (path.Length > 0 && path.All(a => a)) paths.Add(path);
            }
            return paths;
        }

        public static string Validate(MovesManager manager, AttackSO attack, AttackSO[] prefix, AttackSO original)
        {
            if (!manager || EditorUtility.IsPersistent(manager))
                return "Select the scene player's MovesManager.";
            var paths = Paths(manager);
            if (prefix.Length > 0 && !paths.Any(p => p.Take(prefix.Length).SequenceEqual(prefix)))
                return "The chosen combo changed. Reopen setup to refresh the list.";
            var options = paths.Where(p => p.Length > prefix.Length && p.Take(prefix.Length).SequenceEqual(prefix))
                .Select(p => p[prefix.Length]).Distinct().ToArray();
            if (original && options.Contains(original)) return "This move is already registered here.";

            using var data = new SerializedObject(attack);
            var inputs = data.FindProperty("requiredInputs");
            bool button = false;
            for (int i = 0; i < inputs.arraySize; i++)
            {
                var input = inputs.GetArrayElementAtIndex(i).objectReferenceValue;
                if (input is AttackInput) button = true;
                else if (!(input is InputType)) return "Assign a valid button or modifier in every input slot.";
            }
            if (!button) return "Add a Light or Heavy button to Required Inputs.";

            // Equal priority goes to the earlier branch in MovesManager.Resolve.
            bool matched = false;
            foreach (var direction in new[] { Vector2.zero, Vector2.up, Vector2.down })
            for (int flags = 0; flags < 16; flags++)
            {
                var press = new AttackPress((AttackType)(flags & 1), direction, (flags & 2) != 0,
                    (flags & 4) != 0, (flags & 8) != 0);
                if (!attack.ExistsIn(press)) continue;
                matched = true;
                if (!options.Any(a => a.priority >= attack.priority && a.ExistsIn(press))) return null;
            }
            return matched ? "An existing move wins every matching input. Change the requirements, priority or combo path."
                : "The input requirements cannot be satisfied together.";
        }

        public static void Add(MovesManager manager, AttackSO attack, AttackSO[] prefix)
        {
            string problem = Validate(manager, attack, prefix, attack);
            if (problem != null) throw new System.InvalidOperationException(problem);
            using var data = new SerializedObject(manager);
            var moves = data.FindProperty("moves");
            int index = moves.arraySize++;
            var combo = prefix.Append(attack).ToList();
            moves.GetArrayElementAtIndex(index).boxedValue = new AttackCombo
            {
                name = string.Join(" > ", combo.Select(a => a.Name)),
                combo = combo,
                transitionTimes = new List<int>()
            };
            data.ApplyModifiedProperties();
        }
    }
}

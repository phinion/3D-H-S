using System;
using System.Collections.Generic;
using System.Linq;
using Attack;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CombatAuthoring
{
    internal static class AttackAnimatorBuilder
    {
        internal static AnimatorState[] States(AnimatorController source)
        {
            var result = new List<AnimatorState>();
            void Collect(AnimatorStateMachine machine)
            {
                foreach (var child in machine.states) result.Add(child.state);
                foreach (var child in machine.stateMachines) Collect(child.stateMachine);
            }
            if (source && source.layers.Length > 0) Collect(source.layers[0].stateMachine);
            return result.ToArray();
        }

        internal static AnimatorState ResolveState(AnimatorState[] candidates, string key, bool byTag)
        {
            if (string.IsNullOrEmpty(key)) return null;
            return candidates.FirstOrDefault(s => s && (byTag ? s.tag : s.name) == key);
        }

        [Serializable]
        internal class Phase
        {
            public AnimationClip clip;
            public float speed = 1;
            public int source = -1;
        }

        static string Marker(AttackSO attack) =>
            "CombatEditor_" + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(attack));

        static string Key(string name, int i) => i == 0 ? name : $"{name} Phase {i + 1}";

        static AnimatorStateMachine OwnedMachine(AnimatorController controller, AttackSO attack)
        {
            if (!controller || controller.layers.Length == 0 || !attack || !AssetDatabase.Contains(attack)) return null;
            string marker = Marker(attack);
            return controller.layers[0].stateMachine.stateMachines.Select(m => m.stateMachine)
                .FirstOrDefault(m => m.defaultState && m.defaultState.tag == marker);
        }

        public static bool IsGenerated(AnimatorController controller, AttackSO attack) =>
            OwnedMachine(controller, attack) != null;

        public static List<Phase> Read(AnimatorController controller, AttackSO attack)
        {
            var result = new List<Phase>();
            var states = States(controller);
            using var data = new SerializedObject(attack);
            var phases = data.FindProperty("additionalPhases");
            for (int i = 0; i <= phases.arraySize; i++)
            {
                string key = i == 0 ? attack.Anim :
                    phases.GetArrayElementAtIndex(i - 1).FindPropertyRelative("animatorTag").stringValue;
                var state = ResolveState(states, key, i > 0);
                result.Add(new Phase { clip = state ? state.motion as AnimationClip : null,
                    speed = state ? state.speed : 1, source = i });
            }
            return result;
        }

        public static string Validate(AnimatorController controller, AttackSO owner, string name,
            List<Phase> phases, bool smash, string exit)
        {
            if (!controller || controller.layers.Length == 0 || !AssetDatabase.GetAssetPath(controller).StartsWith("Assets/"))
                return "Choose a project Animator Controller with a base layer.";
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(new[] { '.', '/', '\\' }) >= 0)
                return "Give the opening state a unique name without periods or slashes.";
            if (phases.Count == 0 || phases.Any(p => !p.clip || p.clip.legacy || p.clip.length <= 0 ||
                !AssetDatabase.Contains(p.clip) || !(p.speed > 0) || float.IsInfinity(p.speed)))
                return "Each phase needs a saved, non-legacy clip and positive speed.";
            if (smash && phases.Count < 3) return "A smash needs an opening, dive and landing.";
            if (smash && !controller.parameters.Any(p => p.name == "smashLanded" && p.type == AnimatorControllerParameterType.Bool))
                return "This controller needs a smashLanded bool for impact transitions.";

            var states = States(controller);
            var machine = OwnedMachine(controller, owner);
            var owned = machine ? machine.states.Select(c => c.state).ToArray() : Array.Empty<AnimatorState>();
            if (machine)
            {
                var tags = Enumerable.Range(1, owned.Length - 1).Select(i => Marker(owner) + "_" + i).ToArray();
                if (machine.stateMachines.Length != 0 || tags.Any(tag => !owned.Any(s => s.tag == tag)) ||
                    owned.Any(s => s.transitions.Length > 1 || s.behaviours.Length != 0) ||
                    machine.anyStateTransitions.Length != 0 || machine.entryTransitions.Length != 0)
                    return "This group contains custom wiring. Duplicate the attack to build a separate group.";
                if (owned.Length > phases.Count && states.Except(owned).Any(s =>
                    s.transitions.Any(t => owned.Contains(t.destinationState) && t.destinationState != machine.defaultState)))
                    return "Another state transitions into these phases. Remove that connection before shortening the sequence.";
            }
            if (states.Count(s => s.name == exit && !owned.Contains(s)) != 1)
                return $"Expected one {exit} state on the base layer.";
            for (int i = 0; i < phases.Count; i++)
            {
                string key = Key(name, i);
                if (states.Any(s => !owned.Contains(s) && s.name == key))
                    return $"State '{key}' already exists. Pick a different name or duplicate the attack.";
            }
            return null;
        }

        public static void Build(AnimatorController controller, AttackSO attack, List<Phase> phases, string exit)
        {
            string problem = Validate(controller, attack, attack.Anim, phases, attack.IsSmash, exit);
            if (problem != null) throw new InvalidOperationException(problem);
            var root = controller.layers[0].stateMachine;
            var destination = States(controller).Single(s => s.name == exit);
            Undo.RegisterCompleteObjectUndo(root, "Configure combat states");
            var machine = OwnedMachine(controller, attack) ?? root.AddStateMachine("Move - " + attack.Anim);
            Undo.RegisterCompleteObjectUndo(machine, "Configure attack phases");
            var states = machine.states.Select(child => child.state)
                .OrderBy(s => s == machine.defaultState ? 0 : int.Parse(s.tag.Substring(Marker(attack).Length + 1))).ToList();

            using var data = new SerializedObject(attack);
            var additional = data.FindProperty("additionalPhases");
            var old = new AttackPhaseTiming[additional.arraySize];
            for (int i = 0; i < old.Length; i++)
                old[i] = (AttackPhaseTiming)additional.GetArrayElementAtIndex(i).boxedValue;
            additional.arraySize = phases.Count - 1;

            foreach (var state in states)
            {
                Undo.RegisterCompleteObjectUndo(state, "Update attack state");
                foreach (var transition in state.transitions) state.RemoveTransition(transition);
            }
            while (states.Count > phases.Count)
            {
                machine.RemoveState(states[states.Count - 1]);
                states.RemoveAt(states.Count - 1);
            }
            string marker = Marker(attack);
            for (int i = 0; i < phases.Count; i++)
            {
                var phase = phases[i];
                string key = Key(attack.Anim, i);
                if (i >= states.Count) states.Add(machine.AddState(key, new Vector3(300, 60 + i * 90, 0)));
                var state = states[i];
                state.name = key;
                state.motion = phase.clip;
                state.speed = phase.speed;
                state.tag = i == 0 ? marker : marker + "_" + i;
                if (i > 0)
                {
                    var timing = phase.source > 0 ? old[phase.source - 1] : new AttackPhaseTiming();
                    timing.animatorTag = state.tag;
                    additional.GetArrayElementAtIndex(i - 1).boxedValue = timing;
                }
            }
            machine.defaultState = states[0];
            for (int i = 0; i < states.Count; i++)
            {
                bool onImpact = attack.IsSmash && i == states.Count - 2;
                var link = states[i].AddTransition(i + 1 < states.Count ? states[i + 1] : destination);
                link.hasFixedDuration = true;
                link.duration = Mathf.Min(0.06f, link.destinationState.motion ?
                    link.destinationState.motion.averageDuration * 0.2f / Mathf.Max(0.01f, link.destinationState.speed) : 0.06f);
                link.hasExitTime = !onImpact;
                link.exitTime = 1;
                if (onImpact) link.AddCondition(AnimatorConditionMode.If, 0, "smashLanded");
                EditorUtility.SetDirty(states[i]);
                EditorUtility.SetDirty(link);
            }
            data.ApplyModifiedProperties();
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);
        }
    }
}

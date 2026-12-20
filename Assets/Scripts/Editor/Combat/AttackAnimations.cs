using System;
using System.Collections.Generic;
using System.Linq;
using Attack;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CombatAuthoring
{
    internal sealed class AttackAnimations
    {
        public AnimatorState[] States { get; }

        public AttackAnimations(AnimatorController source)
        {
            var result = new List<AnimatorState>();
            void Collect(AnimatorStateMachine machine)
            {
                foreach (var child in machine.states) result.Add(child.state);
                foreach (var child in machine.stateMachines) Collect(child.stateMachine);
            }
            if (source && source.layers.Length > 0) Collect(source.layers[0].stateMachine);
            States = result.ToArray();
        }

        public AnimatorState Resolve(string key, bool byTag)
        {
            if (string.IsNullOrEmpty(key)) return null;
            return States.FirstOrDefault(s => s && (byTag ? s.tag : s.name) == key);
        }

        public List<AnimationPhase> Read(AttackSO attack)
        {
            var result = new List<AnimationPhase>();
            using var data = new SerializedObject(attack);
            var phases = data.FindProperty("additionalPhases");
            for (int i = 0; i <= phases.arraySize; i++)
            {
                string key = i == 0 ? attack.Anim :
                    phases.GetArrayElementAtIndex(i - 1).FindPropertyRelative("animatorTag").stringValue;
                var state = Resolve(key, i > 0);
                result.Add(new AnimationPhase { clip = state ? state.motion as AnimationClip : null,
                    speed = state ? state.speed : 1, source = i });
            }
            return result;
        }
    }

    [Serializable]
    internal sealed class AnimationPhase
    {
        public AnimationClip clip;
        public float speed = 1;
        public int source = -1;
    }
}

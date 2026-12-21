using Attack;
using UnityEditor;

namespace CombatAuthoring
{
    // Index zero is the opening. Resolve properties on demand so Undo and array edits
    // never leave a window holding an element from an earlier version of the asset.
    internal readonly struct AttackPhases
    {
        readonly SerializedObject data;
        SerializedProperty FollowUps => data.FindProperty("additionalPhases");
        public int Count => 1 + FollowUps.arraySize;

        public AttackPhases(SerializedObject data) => this.data = data;

        public SerializedProperty this[int index] => index == 0
            ? data.FindProperty(nameof(AttackSO.timing))
            : FollowUps.GetArrayElementAtIndex(index - 1);

        public string StateKey(int index) => index == 0
            ? ((AttackSO)data.targetObject).Anim
            : this[index].FindPropertyRelative(nameof(AttackPhaseTiming.animatorTag)).stringValue;

        public static string Label(int index, int count, bool smash)
        {
            if (index == 0) return "Opening";
            if (smash && count >= 3)
            {
                if (index == count - 2) return "Dive";
                if (index == count - 1) return "Landing";
            }
            return $"Phase {index + 1}";
        }
    }
}

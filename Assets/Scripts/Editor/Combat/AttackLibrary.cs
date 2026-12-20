using System;
using System.Collections.Generic;
using System.Linq;
using Attack;
using UnityEditor;

namespace CombatAuthoring
{
    internal static class AttackLibrary
    {
        public static AttackSO[] Load() => AssetDatabase.FindAssets("t:AttackSO")
            .Select(g => AssetDatabase.LoadAssetAtPath<AttackSO>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(a => a).OrderBy(a => a.name).ToArray();

        public static string Title(AttackSO attack) =>
            string.IsNullOrWhiteSpace(attack.Name) ? attack.name : attack.Name;

        public static AttackSO[] ByTitle(IEnumerable<AttackSO> attacks) =>
            attacks.Where(a => a).OrderBy(Title, StringComparer.OrdinalIgnoreCase).ThenBy(a => a.name).ToArray();

        public static bool Matches(AttackSO attack, string query) =>
            $"{Title(attack)} {attack.name} {attack.Anim}".IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}

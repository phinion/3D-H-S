using Enemies;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CombatAuthoring.Tests
{
    // Variation comes from data only: the authored profiles and the hittable character prefab.
    public sealed class EnemyVariantTests
    {
        [Test]
        public void AuthoredProfilesAreValidAndDiffer()
        {
            var grunt = AssetDatabase.LoadAssetAtPath<EnemyProfile>("Assets/Scripts/Enemy/Data/Grunt.asset");
            var brute = AssetDatabase.LoadAssetAtPath<EnemyProfile>("Assets/Scripts/Enemy/Data/Brute.asset");
            Assert.IsNotNull(grunt);
            Assert.IsNotNull(brute);
            foreach (var profile in new[] { grunt, brute })
            {
                Assert.Greater(profile.maxHealth, 0);
                Assert.Greater(profile.sightRange, profile.reach, "It must notice a target before it can reach it");
            }
            Assert.AreNotEqual(grunt.reach, brute.reach);
            Assert.AreNotEqual(grunt.resistance, brute.resistance);
            Assert.AreNotEqual(grunt.maxHealth, brute.maxHealth);
        }

        [Test]
        public void PlayerPrefabCanBeHit()
        {
            var root = PrefabUtility.LoadPrefabContents("Assets/Prefabs/Player.prefab");
            try
            {
                Assert.IsNotNull(root.GetComponent<CharacterHealth>());
                var hurtbox = root.GetComponentInChildren<Hurtbox>(true);
                Assert.IsNotNull(hurtbox);
                Assert.AreEqual(HurtboxType.Player, hurtbox.Type);
                Assert.AreEqual(root, hurtbox.Owner, "A hurtbox without an owner silently rejects every hit");
                Assert.AreEqual(LayerMask.NameToLayer("Hurtbox"), hurtbox.gameObject.layer);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}

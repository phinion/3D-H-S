using System.Linq;
using Attack;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CombatAuthoring.Tests
{
    // Use transient attacks so these checks never edit project assets or the open scene.
    public sealed class CombatAuthoringTests
    {
        AttackSO attack;
        SerializedObject data;

        [SetUp]
        public void CreateAttack()
        {
            attack = ScriptableObject.CreateInstance<AttackSO>();
            attack.Anim = "Opening";
            attack.timing.hitboxes = new[] { new HitboxShape { kind = HitboxKind.Box } };
            data = new SerializedObject(attack);
        }

        [TearDown]
        public void Release()
        {
            data.Dispose();
            Object.DestroyImmediate(attack);
        }

        [Test]
        public void OpeningAndFollowUpsResolveTheirOwnTracks()
        {
            var phases = new AttackPhases(data);
            data.FindProperty("additionalPhases").arraySize = 1;
            phases[1].FindPropertyRelative("animatorTag").stringValue = "Follow";
            Assert.AreEqual("Opening", phases.StateKey(0));
            Assert.AreEqual("Follow", phases.StateKey(1));
            for (int i = 0; i < phases.Count; i++)
            {
                var phase = phases[i];
                var shapes = HitboxProperties.Shapes(phase, false, out _);
                var rows = AttackTracks.Rows(phase.propertyPath, shapes, HitboxProperties.Labels(shapes, false)).ToArray();
                Assert.AreEqual(i == 0, rows.Any(r => r.Single));
                Assert.AreEqual(shapes.arraySize, rows.Count(r => r.OverridePath != null));
                foreach (var row in rows) Assert.IsNotNull(data.FindProperty(row.Path), row.Path);
            }
        }

        [Test]
        public void SharedImpactShapesKeepCustomTimingWhenRelinked()
        {
            var phase = new AttackPhases(data)[0];
            var shapes = HitboxProperties.Shapes(phase, true, out bool shared);
            Assert.IsTrue(shared);
            var shape = shapes.GetArrayElementAtIndex(0);
            var custom = shape.FindPropertyRelative("overrideDamageWindow");
            var window = shape.FindPropertyRelative("damageWindow");
            var damage = phase.FindPropertyRelative("damage");
            AttackTracks.ToggleLink(custom, window, damage);
            Assert.AreEqual(damage.boxedValue, window.boxedValue);
            window.boxedValue = new AttackWindow(0.3f, 0.7f);
            AttackTracks.ToggleLink(custom, window, damage);
            AttackTracks.ToggleLink(custom, window, damage);
            Assert.AreEqual(new AttackWindow(0.3f, 0.7f), window.boxedValue);
        }

        [TestCase(-0.5f, 0f)]
        [TestCase(0.126f, 0.28f)]
        [TestCase(1f, 0.6f)]
        public void DragBodyPreservesDuration(float delta, float expectedStart)
        {
            var window = data.FindProperty("timing.damage");
            var first = window.FindPropertyRelative("start");
            var last = window.FindPropertyRelative("end");
            var drag = new TimingDrag(DragPart.Body, 0.13f, 0.53f);
            drag.Apply(delta, 20, first, last);
            Assert.AreEqual(expectedStart, first.floatValue, 0.0001f);
            Assert.AreEqual(0.4f, last.floatValue - first.floatValue, 0.0001f);
        }

        [TestCase(-0.2f, 0.3f, 0.5f)]
        [TestCase(0.2f, 0.5f, 0.7f)]
        public void ClosedWindowOpensInDragDirection(float delta, float start, float end)
        {
            var window = data.FindProperty("timing.damage");
            window.boxedValue = new AttackWindow(0.5f, 0.5f);
            var drag = new TimingDrag(DragPart.Closed, 0.5f, 0.5f);
            drag.Apply(delta, 30, window.FindPropertyRelative("start"), window.FindPropertyRelative("end"));
            Assert.AreEqual(new AttackWindow(start, end), window.boxedValue);
        }

        [Test]
        public void SetupRejectsAChangedSourceWithoutWriting()
        {
            using var setup = new AttackSetupSession(null, attack, false, null, 0);
            attack.priority++;
            Assert.That(setup.Save(null, out var saved), Does.Contain("source attack changed"));
            Assert.IsNull(saved);
            Assert.AreEqual(1, attack.priority);
        }
    }
}

using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace CombatAuthoring
{
    internal sealed class AttackInspector
    {
        readonly VisualElement fields;
        readonly Action changed;

        public AttackInspector(VisualElement root, Action changed)
        {
            fields = root.Q("properties");
            this.changed = changed;
        }

        public void Clear()
        {
            fields.Unbind();
            fields.Clear();
        }

        public void Bind(SerializedObject data, SerializedProperty phase, bool opening)
        {
            Clear();
            if (data == null) return;

            var general = Section("Attack", true);
            Field(general, "Name");
            Field(general, "priority");
            if (opening) Field(general, "commitTime");
            Field(general, "requiredInputs");

            var timing = Section("Phase timing", true);
            foreach (string key in new[] { "damage", "buffer", "combo", "dodgeCancel", "movementCancel" })
                Field(timing, key, phase);

            var hitboxes = Section("Hitboxes", true);
            Field(hitboxes, "hitboxes", phase);
            Field(hitboxes, "damageOnImpact", phase);
            var impact = Field(hitboxes, "impactHitboxes", phase);

            var movement = Section("Movement", false);
            foreach (string key in new[] { "forwardImpulse", "useRootY", "suspendGravity", "smashSpeed", "isLauncher" })
                Field(movement, key);
            var launch = new VisualElement { name = "launch-settings" };
            movement.Add(launch);
            Field(launch, "launchHeight");
            Field(launch, "launchStart");
            Field(launch, "launchDuration");

            string impactPath = phase.propertyPath + ".damageOnImpact";
            void Visibility(SerializedObject obj)
            {
                impact.style.display = obj.FindProperty(impactPath)?.boolValue == true ? DisplayStyle.Flex : DisplayStyle.None;
                launch.style.display = obj.FindProperty("isLauncher").boolValue ? DisplayStyle.Flex : DisplayStyle.None;
            }
            Visibility(data);
            fields.Bind(data);
            fields.TrackSerializedObjectValue(data, obj =>
            {
                Visibility(obj);
                changed();
            });
        }

        Foldout Section(string title, bool expanded)
        {
            var group = new Foldout { text = title, value = expanded, viewDataKey = "combat-" + title };
            fields.Add(group);
            return group;
        }

        static PropertyField Field(VisualElement parent, string key, SerializedProperty phase = null)
        {
            var field = new PropertyField
            {
                name = "field-" + key,
                bindingPath = phase == null ? key : phase.propertyPath + "." + key
            };
            parent.Add(field);
            return field;
        }
    }
}

using System;
using System.Linq;
using Attack;
using UnityEditor;
using UnityEngine.UIElements;
using Mode = CombatAuthoring.ShapeHandles.Mode;

namespace CombatAuthoring
{
    internal sealed class PreviewTools
    {
        readonly DropdownField shape, target;
        readonly Toggle visible, inactive, impact;
        readonly Button[] tools;
        readonly Button convert, reset;
        readonly VisualElement root;
        readonly Action repaint;
        readonly Func<SerializedProperty> current;
        Mode tool;

        public bool Visible => visible.value;
        public bool Inactive => inactive.value;
        public bool Impact => impact.value;

        public PreviewTools(VisualElement root, Func<SerializedProperty> current, Action repaint,
            Action makeBox, Action resetEnemy)
        {
            this.root = root;
            this.current = current;
            this.repaint = repaint;
            visible = root.Q<Toggle>("shapes");
            inactive = root.Q<Toggle>("inactive");
            impact = root.Q<Toggle>("impact");
            shape = root.Q<DropdownField>("shape");
            target = root.Q<DropdownField>("target");
            target.choices = new() { "No target", "Show target", "Edit target" };
            target.SetValueWithoutNotify(target.choices[0]);
            reset = root.Q<Button>("reset-target");
            reset.clicked += resetEnemy;
            convert = root.Q<Button>("make-box");
            convert.clicked += makeBox;
            tools = new[] { root.Q<Button>("move-shape"), root.Q<Button>("rotate-shape"), root.Q<Button>("size-shape") };
            for (int i = 0; i < tools.Length; i++)
            {
                var mode = (Mode)i;
                tools[i].clicked += () => { tool = mode; UpdateTools(); };
            }
            target.RegisterValueChangedCallback(_ => UpdateTools());
            shape.RegisterValueChangedCallback(_ =>
            {
                if (target.index == 2) target.SetValueWithoutNotify(target.choices[1]);
                UpdateTools();
            });
            visible.RegisterValueChangedCallback(_ => UpdateTools());
            impact.RegisterValueChangedCallback(_ => Refresh(true));
            inactive.RegisterValueChangedCallback(_ => repaint());
        }

        SerializedProperty Shapes() => HitboxProperties.Shapes(current(), Impact, out _);

        public void Refresh(bool clearSelection)
        {
            var phase = current();
            bool canImpact = phase.FindPropertyRelative("damageOnImpact").boolValue;
            impact.style.display = canImpact ? DisplayStyle.Flex : DisplayStyle.None;
            if (!canImpact) impact.SetValueWithoutNotify(false);
            var shapes = HitboxProperties.Shapes(phase, Impact, out bool shared);
            var labels = HitboxProperties.Labels(shapes, shared);
            int choice = clearSelection || shape.index >= labels.Length ? 0 : Math.Max(0, shape.index);
            if (!shape.choices.SequenceEqual(labels)) shape.choices = labels.ToList();
            shape.SetValueWithoutNotify(labels[choice]);
            UpdateTools();
        }

        void UpdateTools()
        {
            root.Q("hitbox-tools").SetEnabled(Visible);
            target.SetEnabled(Visible);
            reset.SetEnabled(Visible && target.index > 0);
            inactive.SetEnabled(Visible);
            impact.SetEnabled(Visible);
            bool dummy = target.index == 2;
            int index = shape.index - 1;
            var shapes = Shapes();
            var kind = dummy ? HitboxKind.Capsule : index >= 0 && index < shapes.arraySize ?
                (HitboxKind)shapes.GetArrayElementAtIndex(index).FindPropertyRelative("kind").enumValueIndex :
                HitboxKind.WeaponCollider;
            bool blade = index >= 0 && kind == HitboxKind.WeaponCollider;
            convert.style.display = blade ? DisplayStyle.Flex : DisplayStyle.None;
            if (tool == Mode.Rotate && kind == HitboxKind.Sphere) tool = Mode.Move;
            for (int i = 0; i < tools.Length; i++)
            {
                tools[i].style.display = blade ? DisplayStyle.None : DisplayStyle.Flex;
                tools[i].SetEnabled((dummy || index >= 0) && !(kind == HitboxKind.Sphere && i == (int)Mode.Rotate));
                tools[i].EnableInClassList("selected", (dummy || index >= 0) && i == (int)tool);
            }
            repaint();
        }

        public void Configure(HitboxEditor editor)
        {
            editor.Configure(Shapes(), shape.index - 1, tool, target.index);
        }

        public bool MakeBox(HitboxEditor editor)
        {
            Configure(editor);
            return editor.MakeBox(Shapes());
        }
    }
}

using Attack;
using UnityEditor;
using UnityEngine;

namespace CombatAuthoring
{
    internal sealed class HitboxEditor
    {
        readonly ShapeHandles handles = new ShapeHandles();
        readonly Hitbox weapon;
        readonly Transform player;
        int index = -1;
        bool dummy, editDummy;
        HitboxShape enemy;
        SerializedProperty selected;
        public bool ShowTarget => dummy;
        public bool EditingTarget => editDummy;
        public HitboxShape Target => enemy;
        public bool Dragging => handles.Dragging;
        public bool IsSelected(int i) => !editDummy && i == index;

        public HitboxEditor(Hitbox weapon, Transform player)
        {
            this.weapon = weapon;
            this.player = player;
            ResetEnemy();
        }

        public void ResetEnemy()
        {
            enemy = new HitboxShape
            {
                kind = HitboxKind.Capsule, height = 2, radius = 0.5f, offset = new Vector3(0, 1, 1.6f)
            };
        }

        public void ClearSelection()
        {
            index = -1;
            selected = null;
            editDummy = false;
        }

        public void Configure(SerializedProperty shapes, int choice, ShapeHandles.Mode tool, int targetMode)
        {
            index = choice;
            selected = index >= 0 && index < shapes.arraySize ? shapes.GetArrayElementAtIndex(index) : null;
            handles.Tool = tool;
            dummy = targetMode > 0;
            editDummy = targetMode == 2;
        }

        public bool MakeBox(SerializedProperty shapes)
        {
            if (!weapon || index < 0 || index >= Mathf.Max(1, shapes.arraySize)) return false;
            var shape = selected == null ? default : (HitboxShape)selected.boxedValue;
            if (shape.kind != HitboxKind.WeaponCollider ||
                !weapon.TryResolveShape(ref shape, player, out var center, out var rotation)) return false;
            shape.kind = HitboxKind.Box;
            shape.anchor = HitboxAnchor.Weapon;
            Quaternion inverse = Quaternion.Inverse(weapon.transform.rotation);
            shape.offset = inverse * (center - weapon.transform.position);
            shape.rotation = (inverse * rotation).eulerAngles;
            if (shapes.arraySize == 0) shapes.arraySize = 1;
            selected = shapes.GetArrayElementAtIndex(index);
            selected.boxedValue = shape;
            return true;
        }

        public void Toolbar(Rect rect, SerializedProperty phase, bool impact)
        {
            var shapes = HitboxProperties.Shapes(phase, impact, out bool inherited);
            var labels = HitboxProperties.Labels(shapes, inherited);
            float x = rect.x;
            Rect Next(float width)
            {
                var r = new Rect(x, rect.y, width, rect.height);
                x += width + 5;
                return r;
            }

            if (index >= labels.Length - 1) ClearSelection();
            EditorGUI.BeginChangeCheck();
            int choice = EditorGUI.Popup(Next(rect.width - 339), editDummy ? 0 : index + 1, labels);
            if (EditorGUI.EndChangeCheck())
            {
                index = choice - 1;
                editDummy = false;
            }

            selected = index < 0 || shapes.arraySize == 0 ? null : shapes.GetArrayElementAtIndex(index);
            var shape = selected == null ? default : (HitboxShape)selected.boxedValue;
            var tools = Next(162);
            if (!editDummy && index >= 0 && shape.kind == HitboxKind.WeaponCollider)
            {
                using (new EditorGUI.DisabledScope(!weapon))
                {
                    if (GUI.Button(tools, new GUIContent("Make box", "Replace the shared blade with an editable weapon-relative box for this phase."), EditorStyles.miniButton))
                        MakeBox(shapes);
                }
            }
            else
            {
                using (new EditorGUI.DisabledScope(!editDummy && index < 0))
                    handles.Toolbar(tools, editDummy ? enemy.kind : shape.kind);
            }

            dummy = GUI.Toggle(Next(62), dummy, "Target", EditorStyles.miniButton);
            if (!dummy) editDummy = false;
            using (new EditorGUI.DisabledScope(!dummy))
            {
                editDummy = GUI.Toggle(Next(44), editDummy, "Edit", EditorStyles.miniButton);
                if (GUI.Button(Next(48), "Reset", EditorStyles.miniButton)) ResetEnemy();
            }
        }

        public void Manipulate(Camera camera, Rect viewport)
        {
            if (editDummy)
            {
                handles.Draw(camera, viewport, ref enemy, player);
                return;
            }
            if (selected == null || !weapon) return;
            var shape = (HitboxShape)selected.boxedValue;
            if (shape.kind == HitboxKind.WeaponCollider) return;
            var anchor = shape.anchor == HitboxAnchor.Player ? player : weapon.transform;
            if (handles.Draw(camera, viewport, ref shape, anchor)) selected.boxedValue = shape;
        }
    }
}

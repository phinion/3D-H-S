using Attack;
using UnityEditor;
using UnityEngine;

namespace CombatAuthoring
{
    // All probes live in the preview scene. They never participate in gameplay physics.
    internal sealed class HitboxEditor
    {
        readonly BoxCollider box;
        readonly SphereCollider sphere;
        readonly CapsuleCollider capsule, target;
        readonly ShapeHandles handles = new ShapeHandles();
        readonly Hitbox weapon;
        readonly Transform player;
        int index = -1;
        bool dummy, editDummy;
        HitboxShape enemy;
        SerializedProperty selected;
        bool touching, activeHit;
        public bool Dragging => handles.Dragging;
        public bool IsSelected(int i) => !editDummy && i == index;

        public HitboxEditor(GameObject holder, Hitbox weapon, Transform player)
        {
            this.weapon = weapon;
            this.player = player;
            box = holder.AddComponent<BoxCollider>();
            sphere = holder.AddComponent<SphereCollider>();
            capsule = holder.AddComponent<CapsuleCollider>();
            target = holder.AddComponent<CapsuleCollider>();
            // ComputePenetration needs live PhysX shapes, even with explicit poses.
            box.isTrigger = sphere.isTrigger = capsule.isTrigger = target.isTrigger = true;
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

        public static SerializedProperty Shapes(SerializedProperty phase, bool impact, out bool inherited)
        {
            var shapes = phase.FindPropertyRelative(impact ? "impactHitboxes" : "hitboxes");
            inherited = impact && shapes.arraySize == 0;
            return inherited ? phase.FindPropertyRelative("hitboxes") : shapes;
        }

        public static string[] Labels(SerializedProperty shapes, bool inherited)
        {
            int count = Mathf.Max(1, shapes.arraySize);
            var labels = new string[count + 1];
            labels[0] = "View only";
            for (int i = 0; i < count; i++)
            {
                var kind = shapes.arraySize == 0 ? HitboxKind.WeaponCollider :
                    (HitboxKind)shapes.GetArrayElementAtIndex(i).FindPropertyRelative("kind").enumValueIndex;
                labels[i + 1] = $"{i + 1}   {kind}" + (inherited ? " (shared)" : "");
            }

            return labels;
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
            var shapes = Shapes(phase, impact, out bool inherited);
            var labels = Labels(shapes, inherited);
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

        public void BeginFrame() => touching = activeHit = false;

        public bool CheckTarget(HitboxShape shape, Vector3 center, Quaternion orientation, bool active)
        {
            if (!dummy) return false;
            Collider probe;
            switch (shape.kind)
            {
                case HitboxKind.Sphere:
                    if (shape.radius <= 0) return false;
                    sphere.radius = shape.radius;
                    probe = sphere;
                    break;
                case HitboxKind.Capsule:
                    if (shape.radius <= 0) return false;
                    capsule.radius = shape.radius;
                    capsule.height = Mathf.Max(shape.height, 2 * shape.radius);
                    probe = capsule;
                    break;
                default:
                    if (shape.size.x <= 0 || shape.size.y <= 0 || shape.size.z <= 0) return false;
                    box.size = shape.size;
                    probe = box;
                    break;
            }
            target.radius = enemy.radius;
            target.height = enemy.height;
            if (!Physics.ComputePenetration(probe, center, orientation, target, enemy.offset,
                    Quaternion.Euler(enemy.rotation), out _, out _)) return false;
            touching = true;
            activeHit |= active;
            return true;
        }

        public void DrawTarget(Rect viewport, System.Action<HitboxShape, Vector3, Quaternion> draw)
        {
            if (!dummy) return;
            Handles.color = activeHit ? Color.green : touching ? new Color(1, 0.65f, 0.2f) : Color.white;
            draw(enemy, enemy.offset, Quaternion.Euler(enemy.rotation));
            var badge = new Rect(9, 29, 148, 21);
            EditorGUI.DrawRect(badge, new Color(0.04f, 0.05f, 0.08f, 0.9f));
            var style = new GUIStyle(EditorStyles.centeredGreyMiniLabel);
            style.normal.textColor = Handles.color;
            GUI.Label(badge, activeHit ? "ACTIVE OVERLAP" : touching ? "INACTIVE OVERLAP" : "NO OVERLAP", style);
            if (editDummy)
                GUI.Label(new Rect(9, viewport.height - 44, viewport.width - 18, 20),
                    $"Target    {enemy.offset:F2}    Radius {enemy.radius:F2} m    Height {enemy.height:F2} m", EditorStyles.whiteMiniLabel);
        }
    }
}

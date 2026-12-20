using Attack;
using UnityEditor;
using UnityEngine;

namespace CombatAuthoring
{
    // Read-only view of the selection. All overlap probes belong to the preview scene.
    internal sealed class HitboxOverlay
    {
        readonly Camera camera;
        readonly Hitbox weapon;
        readonly Transform player;
        readonly HitboxEditor selection;
        readonly BoxCollider box;
        readonly SphereCollider sphere;
        readonly CapsuleCollider capsule, target;
        Rect viewport;
        bool touching, activeHit;

        public HitboxOverlay(GameObject holder, Camera camera, Hitbox weapon, Transform player, HitboxEditor selection)
        {
            this.camera = camera;
            this.weapon = weapon;
            this.player = player;
            this.selection = selection;
            box = holder.AddComponent<BoxCollider>();
            sphere = holder.AddComponent<SphereCollider>();
            capsule = holder.AddComponent<CapsuleCollider>();
            target = holder.AddComponent<CapsuleCollider>();
            // ComputePenetration needs live PhysX shapes, even with explicit poses.
            box.isTrigger = sphere.isTrigger = capsule.isTrigger = target.isTrigger = true;
        }

        public void Draw(Rect rect, AttackTiming timing, float progress, bool showShapes, bool showInactive, bool impact)
        {
            viewport = rect;
            var old = Handles.color;
            Handles.color = new Color(0.25f, 0.85f, 1f);
            Line(Vector3.zero, Vector3.forward);
            Line(Vector3.forward, new Vector3(0.08f, 0, 0.83f));
            Line(Vector3.forward, new Vector3(-0.08f, 0, 0.83f));

            touching = activeHit = false;
            if (showShapes && weapon)
            {
                var shapes = impact ? timing.ImpactShapes : timing.hitboxes;
                if (shapes == null || shapes.Length == 0) DrawShape(default, 0);
                else for (int i = 0; i < shapes.Length; i++) DrawShape(shapes[i], i);
                if (selection.ShowTarget) DrawTarget();
            }
            else if (showShapes) GUI.Label(new Rect(10, 30, rect.width - 20, 24), "No Hitbox on this rig");
            Handles.color = old;

            void DrawShape(HitboxShape shape, int index)
            {
                bool active = impact || shape.DamageWindowFor(timing.damage).Contains(progress);
                if (!weapon.TryResolveShape(ref shape, player, out var center, out var orientation)) return;
                bool overlap = CheckTarget(shape, center, orientation, active);
                if (!active && !showInactive && !selection.IsSelected(index) && !overlap) return;
                Handles.color = overlap ? (active ? Color.green : new Color(1, 0.65f, 0.2f)) :
                    !active ? new Color(0.7f, 0.76f, 0.82f, 0.55f) :
                    impact ? Color.magenta : shape.kind == HitboxKind.WeaponCollider ? Color.yellow : Color.cyan;
                DrawVolume(shape, center, orientation);
            }
        }

        void Line(Vector3 a, Vector3 b)
        {
            var p = camera.WorldToViewportPoint(a);
            var q = camera.WorldToViewportPoint(b);
            if (p.z <= 0 || q.z <= 0) return;
            Handles.DrawLine(new Vector3(p.x * viewport.width, (1 - p.y) * viewport.height),
                new Vector3(q.x * viewport.width, (1 - q.y) * viewport.height));
        }

        void DrawVolume(HitboxShape shape, Vector3 center, Quaternion rotation)
        {
            void Edge(Vector3 a, Vector3 b) => Line(center + rotation * a, center + rotation * b);
            if (shape.kind == HitboxKind.Box || shape.kind == HitboxKind.WeaponCollider)
            {
                var half = shape.size * 0.5f;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? -half.x : half.x,
                        (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z);
                    if ((i & 1) == 0) Edge(corner, corner + Vector3.right * shape.size.x);
                    if ((i & 2) == 0) Edge(corner, corner + Vector3.up * shape.size.y);
                    if ((i & 4) == 0) Edge(corner, corner + Vector3.forward * shape.size.z);
                }
                return;
            }

            float r = shape.radius;
            float h = shape.kind == HitboxKind.Capsule ? Mathf.Max(0, shape.height * 0.5f - r) : 0;
            for (int side = -1; side <= 1; side += 2)
            {
                var end = Vector3.up * (side * h);
                for (int i = 0; i < 32; i++)
                {
                    float a = i * Mathf.PI / 16, b = (i + 1) * Mathf.PI / 16;
                    Vector3 Ring(float t) => new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t)) * r;
                    if (side == 1 || h > 0) Edge(end + Ring(a), end + Ring(b));
                    if (i % 8 == 0 && side == 1 && h > 0) Edge(end + Ring(a), -end + Ring(a));
                    if (i >= 16) continue;
                    Vector3 Arc(float t, Vector3 axis) => end + (axis * Mathf.Cos(t) + Vector3.up * (side * Mathf.Sin(t))) * r;
                    Edge(Arc(a, Vector3.right), Arc(b, Vector3.right));
                    Edge(Arc(a, Vector3.forward), Arc(b, Vector3.forward));
                }
            }
        }

        bool CheckTarget(HitboxShape shape, Vector3 center, Quaternion orientation, bool active)
        {
            if (!selection.ShowTarget) return false;
            var enemy = selection.Target;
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

        void DrawTarget()
        {
            var enemy = selection.Target;
            Handles.color = activeHit ? Color.green : touching ? new Color(1, 0.65f, 0.2f) : Color.white;
            DrawVolume(enemy, enemy.offset, Quaternion.Euler(enemy.rotation));
            var badge = new Rect(9, 29, 148, 21);
            EditorGUI.DrawRect(badge, new Color(0.04f, 0.05f, 0.08f, 0.9f));
            var style = new GUIStyle(EditorStyles.centeredGreyMiniLabel);
            style.normal.textColor = Handles.color;
            GUI.Label(badge, activeHit ? "ACTIVE OVERLAP" : touching ? "INACTIVE OVERLAP" : "NO OVERLAP", style);
            if (selection.EditingTarget)
                GUI.Label(new Rect(9, viewport.height - 44, viewport.width - 18, 20),
                    $"Target    {enemy.offset:F2}    Radius {enemy.radius:F2} m    Height {enemy.height:F2} m", EditorStyles.whiteMiniLabel);
        }
    }
}

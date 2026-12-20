using System;
using Attack;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace CombatAuthoring
{
    internal sealed class CombatPreview : IDisposable
    {
        readonly PreviewRenderUtility view = new PreviewRenderUtility();
        readonly Camera camera;
        readonly Animator animator;
        readonly Transform player;
        readonly Vector3 origin;
        readonly Quaternion facing;
        readonly Hitbox weapon;
        public HitboxEditor Hitboxes { get; }
        PlayableGraph graph;
        AnimationClipPlayable playable;
        AnimationClip current;
        Vector3 pivot;
        float yaw, pitch, distance;
        Rect viewport;

        public CombatPreview(Animator source)
        {
            try
            {
                // Disable gameplay components before the preview copy ever becomes active.
                var holder = new GameObject("Combat preview") { hideFlags = HideFlags.HideAndDontSave };
                holder.SetActive(false);
                view.AddSingleGO(holder);
                // The player's scale lives above the Animator. Preserve that hierarchy for the blade.
                var owner = source.GetComponentInParent<PlayerManager>();
                bool useOwner = owner && owner.anim == source;
                var model = Object.Instantiate(useOwner ? owner.gameObject : source.gameObject, holder.transform, false);
                player = model.transform;
                player.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var script in model.GetComponentsInChildren<MonoBehaviour>(true))
                    if (script) script.enabled = false;
                foreach (var body in model.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
                foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                weapon = model.GetComponentInChildren<Hitbox>(true);
                Hitboxes = new HitboxEditor(holder, weapon, player);
                animator = useOwner ? model.GetComponent<PlayerManager>().anim : model.GetComponent<Animator>();
                origin = animator.transform.localPosition;
                facing = animator.transform.localRotation;
                animator.runtimeAnimatorController = null;
                animator.applyRootMotion = false;
                animator.fireEvents = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.enabled = true;
                model.SetActive(true);
                holder.SetActive(true);

                camera = view.camera;
                camera.fieldOfView = 32;
                camera.nearClipPlane = 0.02f;
                camera.farClipPlane = 80;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.105f, 0.125f, 0.16f);
                view.ambientColor = new Color(0.55f, 0.55f, 0.6f);
                view.lights[0].intensity = 1.3f;
                view.lights[0].transform.rotation = Quaternion.Euler(35, 145, 0);
                view.lights[1].intensity = 1f;
                view.lights[1].transform.rotation = Quaternion.Euler(30, -30, 0);
                ResetCamera();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void ResetCamera()
        {
            pivot = Vector3.up;
            yaw = 145;
            pitch = 12;
            distance = 5.4f;
        }

        internal void Sample(AnimationClip clip, float time)
        {
            if (clip != current)
            {
                if (graph.IsValid()) graph.Destroy();
                animator.Rebind();
                graph = PlayableGraph.Create("Combat clip preview");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                playable = AnimationClipPlayable.Create(graph, clip);
                playable.SetApplyFootIK(false);
                AnimationPlayableOutput.Create(graph, "Pose", animator).SetSourcePlayable(playable);
                graph.Play();
                current = clip;
            }
            playable.SetTime(time);
            graph.Evaluate(0);
            animator.transform.SetLocalPositionAndRotation(origin, facing);
        }

        public void Draw(Rect rect, AnimationClip clip, float progress, AttackTiming timing,
            bool showShapes, bool showInactive, bool impact)
        {
            var e = Event.current;
            var id = GUIUtility.GetControlID(FocusType.Passive);
            // Handle picking gets first refusal before the orbit controls.
            if (showShapes && e.type != EventType.Repaint)
            {
                GUI.BeginGroup(rect);
                Hitboxes.Manipulate(camera, rect);
                GUI.EndGroup();
            }
            if (e.type == EventType.MouseDown && rect.Contains(e.mousePosition))
            {
                GUIUtility.hotControl = id;
                e.Use();
            }
            if (e.type == EventType.MouseUp && GUIUtility.hotControl == id)
            {
                GUIUtility.hotControl = 0;
                e.Use();
            }
            if (e.type == EventType.MouseDrag && GUIUtility.hotControl == id)
            {
                if (e.button == 0 && !e.shift)
                {
                    yaw += e.delta.x * 0.45f;
                    pitch = Mathf.Clamp(pitch + e.delta.y * 0.45f, -85, 85);
                }
                else pivot += camera.transform.rotation * new Vector3(-e.delta.x, e.delta.y, 0) * (distance / rect.height * 0.6f);
                GUI.changed = true;
                e.Use();
            }
            if (e.type == EventType.ScrollWheel && rect.Contains(e.mousePosition))
            {
                distance = Mathf.Clamp(distance * Mathf.Exp(e.delta.y * 0.05f), 0.5f, 20);
                GUI.changed = true;
                e.Use();
            }
            if (e.type != EventType.Repaint) return;

            Sample(clip, progress * clip.length);
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            camera.transform.SetPositionAndRotation(pivot - rotation * Vector3.forward * distance, rotation);
            view.BeginPreview(rect, GUIStyle.none);
            try { view.Render(true); }
            finally { GUI.DrawTexture(rect, view.EndPreview(), ScaleMode.StretchToFill, false); }

            viewport = rect;
            GUI.BeginGroup(rect);
            var old = Handles.color;
            Handles.color = new Color(0.25f, 0.85f, 1f);
            Line(Vector3.zero, Vector3.forward);
            Line(Vector3.forward, new Vector3(0.08f, 0, 0.83f));
            Line(Vector3.forward, new Vector3(-0.08f, 0, 0.83f));

            Hitboxes.BeginFrame();
            if (showShapes && weapon)
            {
                var shapes = impact ? timing.ImpactShapes : timing.hitboxes;
                if (shapes == null || shapes.Length == 0) DrawShape(default, 0);
                else for (int i = 0; i < shapes.Length; i++) DrawShape(shapes[i], i);
                Hitboxes.DrawTarget(rect, DrawVolume);
                Hitboxes.Manipulate(camera, rect);
            }
            else if (showShapes) GUI.Label(new Rect(10, 30, rect.width - 20, 24), "No Hitbox on this rig");
            Handles.color = old;
            GUI.EndGroup();

            void DrawShape(HitboxShape shape, int index)
            {
                bool active = impact || shape.DamageWindowFor(timing.damage).Contains(progress);
                if (!weapon.TryResolveShape(ref shape, player, out var center, out var orientation)) return;
                bool overlap = Hitboxes.CheckTarget(shape, center, orientation, active);
                if (!active && !showInactive && !Hitboxes.IsSelected(index) && !overlap) return;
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

        public void Dispose()
        {
            if (graph.IsValid()) graph.Destroy();
            view.Cleanup();
        }
    }
}

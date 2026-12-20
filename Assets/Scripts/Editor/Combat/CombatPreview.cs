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
        readonly Vector3 origin;
        readonly Quaternion facing;
        readonly HitboxOverlay overlay;
        public HitboxEditor Hitboxes { get; }
        PlayableGraph graph;
        AnimationClipPlayable playable;
        AnimationClip current;
        Vector3 pivot;
        float yaw, pitch, distance;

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
                var player = model.transform;
                player.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var script in model.GetComponentsInChildren<MonoBehaviour>(true))
                    if (script) script.enabled = false;
                foreach (var body in model.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
                foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                var weapon = model.GetComponentInChildren<Hitbox>(true);
                Hitboxes = new HitboxEditor(weapon, player);
                overlay = new HitboxOverlay(holder, view.camera, weapon, player, Hitboxes);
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

            GUI.BeginGroup(rect);
            try
            {
                overlay.Draw(rect, timing, progress, showShapes, showInactive, impact);
                if (showShapes) Hitboxes.Manipulate(camera, rect);
            }
            finally { GUI.EndGroup(); }
        }

        public void Dispose()
        {
            if (graph.IsValid()) graph.Destroy();
            view.Cleanup();
        }
    }
}

using System;
using System.Linq;
using Attack;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CombatAuthoring
{
    public sealed class CombatEditorWindow : EditorWindow
    {
        [SerializeField] AttackSO attack;
        [SerializeField] Animator rig;
        [SerializeField] int phaseIndex;
        [SerializeField] bool loop = true, showShapes = true, showInactive;
        [SerializeField] float progress;
        [SerializeField] int speedIndex = 2;

        readonly AttackTimeline timeline = new AttackTimeline();
        static readonly string[] Rates = { "0.25x", "0.5x", "1x", "2x" };
        static readonly float[] Speeds = { 0.25f, 0.5f, 1, 2 };
        AttackSO[] library = Array.Empty<AttackSO>();
        SerializedObject data;
        CombatPreview preview;
        AnimationClip audition, clip;
        AnimatorController controller;
        AnimatorState[] states;
        Vector2 listScroll, inspectorScroll;
        string search = "";
        bool playing, impact, movement;
        float stateSpeed = 1;
        double lastTick;

        [MenuItem("Tools/Combat Editor")]
        public static void Open()
        {
            var window = GetWindow<CombatEditorWindow>("Combat Editor");
            if (Selection.activeObject is AttackSO selected) window.Select(selected);
            window.Show();
        }

        void OnEnable()
        {
            minSize = new Vector2(1030, 640);
            Refresh();
            Undo.undoRedoPerformed += Repaint;
            EditorApplication.playModeStateChanged += ModeChanged;
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= Repaint;
            EditorApplication.playModeStateChanged -= ModeChanged;
            Release();
            data?.Dispose();
            data = null;
        }

        void Release()
        {
            playing = false;
            preview?.Dispose();
            preview = null;
        }

        void ModeChanged(PlayModeStateChange state)
        {
            Release();
            if (state == PlayModeStateChange.EnteredEditMode) Refresh();
        }

        void OnProjectChange() => Refresh();

        void Refresh()
        {
            library = AssetDatabase.FindAssets("t:AttackSO")
                .Select(g => AssetDatabase.LoadAssetAtPath<AttackSO>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(a => a).OrderBy(a => a.name).ToArray();
            if (!attack) Select(library.FirstOrDefault());
            if (!rig && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                var player = FindAnyObjectByType<PlayerManager>();
                if (player) rig = player.anim ? player.anim : player.GetComponent<Animator>();
            }
            states = null;
            Release();
            Repaint();
        }

        internal void ShowAttack(AttackSO next)
        {
            search = "";
            Select(next);
            Refresh();
        }

        void Select(AttackSO next)
        {
            data?.Dispose();
            data = null;
            attack = next;
            inspectorScroll = Vector2.zero;
            SetPhase(0);
        }

        void SetPhase(int index)
        {
            preview?.Hitboxes.ClearSelection();
            phaseIndex = index;
            audition = null;
            progress = 0;
            playing = impact = false;
        }

        internal static AnimatorState[] States(AnimatorController source)
        {
            var result = new System.Collections.Generic.List<AnimatorState>();
            void Collect(AnimatorStateMachine machine)
            {
                foreach (var child in machine.states) result.Add(child.state);
                foreach (var child in machine.stateMachines) Collect(child.stateMachine);
            }
            if (source && source.layers.Length > 0) Collect(source.layers[0].stateMachine);
            return result.ToArray();
        }

        internal static AnimatorState ResolveState(AnimatorState[] candidates, string key, bool byTag)
        {
            if (string.IsNullOrEmpty(key)) return null;
            return candidates.FirstOrDefault(s => s && (byTag ? s.tag : s.name) == key);
        }

        void Update()
        {
            if (!playing || !clip || clip.length <= 0) return;
            double now = EditorApplication.timeSinceStartup;
            progress += (float)(now - lastTick) * Speeds[speedIndex] * stateSpeed / clip.length;
            lastTick = now;
            if (progress >= 1)
            {
                if (loop) progress %= 1;
                else { progress = 1; playing = false; }
            }
            Repaint();
        }

        void OnGUI()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("Return to Edit Mode to preview combat animations.", MessageType.Info);
                return;
            }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("COMBAT", EditorStyles.boldLabel, GUILayout.Width(90));
                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton)) Refresh();
                if (GUILayout.Button("New", EditorStyles.toolbarButton))
                    AttackSetupWindow.Open(this, rig, null, true, audition, 0);
                using (new EditorGUI.DisabledScope(!attack))
                {
                    if (GUILayout.Button("Duplicate", EditorStyles.toolbarButton))
                        AttackSetupWindow.Open(this, rig, attack, true, audition, phaseIndex);
                    if (GUILayout.Button("Setup", EditorStyles.toolbarButton))
                        AttackSetupWindow.Open(this, rig, attack, false, audition, phaseIndex);
                }
                GUILayout.FlexibleSpace();
                GUILayout.Label("Preview rig", GUILayout.Width(74));
                var next = (Animator)EditorGUILayout.ObjectField(rig, typeof(Animator), true, GUILayout.Width(210));
                if (next != rig) { Release(); rig = next; }
                using (new EditorGUI.DisabledScope(!attack))
                {
                    if (GUILayout.Button("Ping asset", EditorStyles.toolbarButton)) EditorGUIUtility.PingObject(attack);
                    if (GUILayout.Button(attack && EditorUtility.IsDirty(attack) ? "Save attack *" : "Save attack",
                        EditorStyles.toolbarButton)) AssetDatabase.SaveAssetIfDirty(attack);
                }
            }

            float w = position.width, h = position.height;
            var libraryArea = new Rect(5, 27, 176, h - 34);
            GUILayout.BeginArea(libraryArea);
            GUILayout.Label("ATTACKS   /   " + library.Length, EditorStyles.boldLabel);
            search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
            listScroll = EditorGUILayout.BeginScrollView(listScroll);
            foreach (var item in library)
            {
                if (!item) continue;
                string title = string.IsNullOrEmpty(item.Name) ? item.name : item.Name;
                if ((title + " " + item.name).IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (GUILayout.Toggle(item == attack, new GUIContent(title, item.name), "Button",
                    GUILayout.Height(27)) && item != attack) Select(item);
            }
            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();
            if (!attack) return;

            data ??= new SerializedObject(attack);
            data.Update();
            var phases = data.FindProperty("additionalPhases");
            if (phaseIndex > phases.arraySize) SetPhase(0);
            string[] names = new string[phases.arraySize + 1];
            names[0] = attack.Anim;
            for (int i = 1; i < names.Length; i++)
                names[i] = phases.GetArrayElementAtIndex(i - 1).FindPropertyRelative("animatorTag").stringValue;

            float left = 190, width = w - left - 313;
            string Label(string key, int i) => i > 0 && key.StartsWith("CombatEditor_", StringComparison.Ordinal)
                ? $"Phase {i + 1}" : key;
            int chosen = EditorGUI.Popup(new Rect(left, 30, 170, 20), phaseIndex, names.Select(Label).ToArray());
            if (chosen != phaseIndex) SetPhase(chosen);
            var phase = phaseIndex == 0 ? data.FindProperty("timing") : phases.GetArrayElementAtIndex(phaseIndex - 1);
            var timing = (AttackTiming)phase.boxedValue;
            var nextController = rig ? rig.runtimeAnimatorController as AnimatorController : null;
            if (states == null || nextController != controller)
            {
                controller = nextController;
                states = States(controller);
            }
            var state = ResolveState(states, names[phaseIndex], phaseIndex > 0);
            var mapped = state ? state.motion as AnimationClip : null;
            var canvas = new Rect(left, 82, width, h - 361);
            var chosenClip = (AnimationClip)EditorGUI.ObjectField(new Rect(left + 177, 30, width - 246, 20),
                audition ? audition : mapped, typeof(AnimationClip), false);
            var e = Event.current;
            if ((e.type == EventType.DragUpdated || e.type == EventType.DragPerform) &&
                canvas.Contains(e.mousePosition) && DragAndDrop.objectReferences.FirstOrDefault() is AnimationClip dropped)
            {
                DragAndDrop.visualMode = DragAndDropVisualMode.Link;
                if (e.type == EventType.DragPerform)
                {
                    DragAndDrop.AcceptDrag();
                    chosenClip = dropped;
                    Repaint();
                }
                e.Use();
            }
            if (GUI.Button(new Rect(left + width - 64, 30, 64, 20), "Restore")) chosenClip = mapped;
            audition = chosenClip == mapped ? null : chosenClip;
            stateSpeed = !audition && state && state.speed > 0 ? state.speed : 1;
            var nextClip = audition ? audition : mapped;
            if (clip != nextClip) { clip = nextClip; progress = 0; playing = false; }
            if (!timing.damageOnImpact) impact = false;

            EditorGUI.DrawRect(canvas, new Color(0.105f, 0.125f, 0.16f));
            if (!rig || !clip || clip.legacy || clip.length <= 0)
            {
                string hint = !rig ? "Open SampleScene and refresh, or assign an Animator above." :
                    "Select a non-legacy AnimationClip above to preview this phase.";
                EditorGUI.HelpBox(new Rect(left + 10, 92, width - 20, 46), hint, MessageType.Info);
            }
            else
            {
                preview ??= new CombatPreview(rig);
                using (new EditorGUI.DisabledScope(!showShapes))
                    preview.Hitboxes.Toolbar(new Rect(left, 56, width, 20), phase, impact);
                preview.Draw(canvas, clip, progress, timing, showShapes, showInactive, impact);
                if (preview.Hitboxes.Dragging) playing = false;
                GUI.Label(new Rect(canvas.x + 9, canvas.y + 6, canvas.width - 18, 20),
                    audition ? "PREVIEW ONLY    /    Restore returns to the Animator clip" :
                        $"IN PLACE    /    {clip.name}    /    State speed {stateSpeed:0.##}x",
                    EditorStyles.whiteMiniLabel);
                GUI.Label(new Rect(left + 9, canvas.yMax - 23, width - 14, 20),
                    "Drag to orbit    /    Shift-drag to pan    /    Scroll to zoom    /    Drop a clip to preview", EditorStyles.whiteMiniLabel);
            }

            GUILayout.BeginArea(new Rect(left, canvas.yMax + 3, width, 76));
            using (new EditorGUILayout.HorizontalScope())
            {
                showShapes = GUILayout.Toggle(showShapes, "Hitboxes");
                showInactive = GUILayout.Toggle(showInactive, "Inactive");
                if (timing.damageOnImpact)
                {
                    bool nextImpact = GUILayout.Toggle(impact, "Impact only");
                    if (impact != nextImpact) preview?.Hitboxes.ClearSelection();
                    impact = nextImpact;
                }
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Reset view")) preview?.ResetCamera();
            }
            using (new EditorGUI.DisabledScope(!clip || clip.length <= 0))
                Transport();
            GUILayout.EndArea();

            GUI.Label(new Rect(left, h - 197, width, 20), "TIMING    /    Drag endpoints to edit frames", EditorStyles.boldLabel);
            timeline.Draw(new Rect(left, h - 174, w - left - 8, 170), phase,
                phaseIndex == 0 ? data.FindProperty("commitTime") : null, progress, clip);

            DrawInspector(new Rect(w - 301, 28, 294, h - 231), phase);
            if (data.ApplyModifiedProperties() || GUI.changed) Repaint();
        }

        void DrawInspector(Rect area, SerializedProperty phase)
        {
            GUILayout.BeginArea(area);
            float previousWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 114;
            GUILayout.Label("ATTACK SETTINGS", EditorStyles.boldLabel);
            inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll);
            EditorGUILayout.PropertyField(data.FindProperty("Name"));
            EditorGUILayout.PropertyField(data.FindProperty("priority"));
            if (phaseIndex == 0) EditorGUILayout.PropertyField(data.FindProperty("commitTime"));
            GUILayout.Space(6);
            GUILayout.Label("Selected phase", EditorStyles.boldLabel);
            foreach (string field in new[] { "damage", "buffer", "combo", "dodgeCancel", "movementCancel",
                "hitboxes", "damageOnImpact" })
                EditorGUILayout.PropertyField(phase.FindPropertyRelative(field), true);
            if (phase.FindPropertyRelative("damageOnImpact").boolValue)
                EditorGUILayout.PropertyField(phase.FindPropertyRelative("impactHitboxes"), true);
            GUILayout.Space(6);
            EditorGUILayout.PropertyField(data.FindProperty("requiredInputs"), true);
            movement = EditorGUILayout.Foldout(movement, "Movement", true);
            if (movement)
            {
                foreach (string field in new[] { "forwardImpulse", "useRootY", "suspendGravity", "smashSpeed", "isLauncher" })
                    EditorGUILayout.PropertyField(data.FindProperty(field));
                if (data.FindProperty("isLauncher").boolValue)
                    foreach (string field in new[] { "launchHeight", "launchStart", "launchDuration" })
                        EditorGUILayout.PropertyField(data.FindProperty(field));
            }
            EditorGUILayout.EndScrollView();
            EditorGUIUtility.labelWidth = previousWidth;
            GUILayout.EndArea();
        }

        void Transport()
        {
            float frames = clip ? clip.length * clip.frameRate : 0;
            int frame = Mathf.RoundToInt(progress * frames);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("|<")) Seek(0);
                if (GUILayout.Button("<")) Seek((frame - 1) / Mathf.Max(frames, 1));
                if (GUILayout.Button(playing ? "Pause" : "Play", GUILayout.Width(56)))
                {
                    if (progress >= 1) progress = 0;
                    playing = !playing;
                    lastTick = EditorApplication.timeSinceStartup;
                }
                if (GUILayout.Button(">")) Seek((frame + 1) / Mathf.Max(frames, 1));
                loop = GUILayout.Toggle(loop, "Loop");
                speedIndex = EditorGUILayout.Popup(speedIndex, Rates, GUILayout.Width(60));
                GUILayout.FlexibleSpace();
                GUILayout.Label($"Frame {frame} / {Mathf.RoundToInt(frames)}    {(clip ? progress * clip.length : 0):0.000}s");
            }
            EditorGUI.BeginChangeCheck();
            float t = GUILayout.HorizontalSlider(progress, 0, 1);
            if (EditorGUI.EndChangeCheck()) Seek(t);
        }

        void Seek(float t)
        {
            playing = false;
            progress = Mathf.Clamp01(t);
        }
    }
}

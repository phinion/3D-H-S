using System;
using System.Collections.Generic;
using System.Linq;
using Attack;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Phase = CombatAuthoring.AttackAnimatorBuilder.Phase;

namespace CombatAuthoring
{
    internal sealed class AttackSetupWindow : EditorWindow
    {
        Action<AttackSO> onSaved;
        AnimatorController controller;
        MovesManager manager;
        AttackSO draft, original;
        SerializedObject data;
        List<Phase> phases;
        readonly List<AttackSO[]> prefixes = new List<AttackSO[]>();
        string[] paths;
        int selectedPath, destination;
        bool manual, register;
        Vector2 scroll;
        string error, snapshot;

        public static void Open(CombatEditorWindow editor, Animator rig, AttackSO source, bool create,
            AnimationClip audition, int phaseIndex)
        {
            OpenFor(asset => { if (editor) editor.ShowAttack(asset); }, rig, source, create, audition, phaseIndex);
        }

        internal static void OpenFor(Action<AttackSO> onSaved, Animator rig, AttackSO source, bool create,
            AnimationClip audition = null, int phaseIndex = 0)
        {
            var setup = CreateInstance<AttackSetupWindow>();
            setup.onSaved = onSaved;
            setup.controller = rig ? rig.runtimeAnimatorController as AnimatorController : null;
            var player = rig ? rig.GetComponentInParent<PlayerManager>() : null;
            setup.manager = player ? player.movesManager : null;
            setup.original = create ? null : source;
            setup.draft = source ? Instantiate(source) : CreateInstance<AttackSO>();
            setup.draft.hideFlags = HideFlags.HideAndDontSave;
            if (create)
            {
                setup.draft.Name = source ? source.Name + " Copy" : "";
                if (!source) setup.draft.commitTime = 0.15f;
            }
            else setup.snapshot = EditorJsonUtility.ToJson(source);

            setup.data = new SerializedObject(setup.draft);
            setup.phases = AttackAnimatorBuilder.Read(setup.controller, setup.draft);
            if (audition && phaseIndex < setup.phases.Count) setup.phases[phaseIndex].clip = audition;
            var existing = CombatEditorWindow.ResolveState(CombatEditorWindow.States(setup.controller),
                setup.draft.Anim, false);
            setup.manual = !create && existing && !AttackAnimatorBuilder.IsGenerated(setup.controller, source);
            setup.destination = setup.draft.isLauncher || (setup.draft.suspendGravity && !setup.draft.IsSmash) ? 1 : 0;
            if (source)
            {
                var last = CombatEditorWindow.ResolveState(CombatEditorWindow.States(setup.controller),
                    setup.phases.Count == 1 ? source.Anim : ((AttackPhaseTiming)source.FinalTiming).animatorTag,
                    setup.phases.Count > 1);
                if (last && last.transitions.Any(t => t.destinationState && t.destinationState.name == "Fall"))
                    setup.destination = 1;
            }
            setup.register = setup.manual;
            setup.LoadPaths();
            setup.minSize = new Vector2(485, 430);
            setup.titleContent = new GUIContent(create ? "Create attack" : "Attack setup");
            setup.ShowUtility();
        }

        void LoadPaths()
        {
            prefixes.Clear();
            prefixes.Add(Array.Empty<AttackSO>());
            foreach (var branch in MoveRegistration.Paths(manager))
                for (int length = 1; length <= branch.Length; length++)
                {
                    var path = branch.Take(length).ToArray();
                    if (!prefixes.Any(p => p.SequenceEqual(path))) prefixes.Add(path);
                }
            paths = prefixes.Select(p => p.Length == 0 ? "Standalone" :
                "After " + string.Join(" > ", p.Select(a => a.Name))).ToArray();
            selectedPath = 0;
        }

        void OnDestroy()
        {
            data?.Dispose();
            if (draft) DestroyImmediate(draft);
        }

        void OnGUI()
        {
            if (!draft || data == null || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("Reopen attack setup in Edit Mode.", MessageType.Info);
                return;
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField(original ? original.Name : "New attack", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("Animator", controller, typeof(AnimatorController), false);

            if (manual)
                EditorGUILayout.HelpBox("This attack uses hand-authored states. Duplicate it to build a separate sequence. Registration leaves its Animator unchanged.", MessageType.Info);
            else
            {
                data.Update();
                EditorGUILayout.PropertyField(data.FindProperty("Name"));
                if (original && !string.IsNullOrEmpty(original.Anim))
                    EditorGUILayout.LabelField("Opening state", original.Anim);
                EditorGUILayout.PropertyField(data.FindProperty("priority"));
                EditorGUILayout.PropertyField(data.FindProperty("requiredInputs"), true);
                EditorGUILayout.PropertyField(data.FindProperty("smashSpeed"));
                data.ApplyModifiedProperties();
                DrawSequence();
                destination = EditorGUILayout.Popup("Return to", destination, new[] { "Idle", "Fall" });
                EditorGUILayout.HelpBox("Apply writes the attack and its generated states. The opening plays by crossfade. Follow-up clips play in order.", MessageType.Info);
                register = EditorGUILayout.ToggleLeft("Register in moveset", register);
            }

            if (register)
            {
                var next = (MovesManager)EditorGUILayout.ObjectField("Scene moveset", manager, typeof(MovesManager), true);
                if (next != manager) { manager = next; LoadPaths(); }
                selectedPath = EditorGUILayout.Popup("Combo path", selectedPath, paths);
                EditorGUILayout.HelpBox("Adds a new branch. Save the scene to keep the registration.", MessageType.Info);
            }
            string stateName = original && !string.IsNullOrEmpty(original.Anim) ? original.Anim : draft.Name?.Trim();
            string exit = destination == 0 ? "Idle" : "Fall";
            string problem = manual ? null : AttackAnimatorBuilder.Validate(controller, original, stateName, phases, draft.IsSmash, exit);
            if (string.IsNullOrWhiteSpace(draft.Name)) problem = "Enter an attack name.";
            if (original && EditorJsonUtility.ToJson(original) != snapshot) problem = "The source attack changed. Reopen setup before saving.";
            if (problem == null && register)
                problem = MoveRegistration.Validate(manager, draft, prefixes[selectedPath], original);
            if (problem != null) EditorGUILayout.HelpBox(problem, MessageType.Warning);
            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Error);
            EditorGUILayout.EndScrollView();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Cancel")) { Close(); return; }
                using (new EditorGUI.DisabledScope(problem != null))
                    if (GUILayout.Button(manual ? "Register branch" : original ? "Apply setup" : "Create attack..."))
                        Apply(stateName, exit);
            }
        }

        void DrawSequence()
        {
            GUILayout.Space(8);
            EditorGUILayout.LabelField("Phase sequence", "Clip                                         Speed", EditorStyles.boldLabel);
            for (int i = 0; i < phases.Count; i++)
            {
                var phase = phases[i];
                bool smash = draft.IsSmash && phases.Count >= 3;
                string label = i == 0 ? "Opening" : smash && i == phases.Count - 2 ? "Dive" :
                    smash && i == phases.Count - 1 ? "Landing" : $"Phase {i + 1}";
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(label, GUILayout.Width(65));
                    phase.clip = (AnimationClip)EditorGUILayout.ObjectField(phase.clip, typeof(AnimationClip), false);
                    phase.speed = EditorGUILayout.FloatField(phase.speed, GUILayout.Width(45));
                    using (new EditorGUI.DisabledScope(i <= 1))
                        if (GUILayout.Button("Up", GUILayout.Width(36))) Swap(i, i - 1);
                    using (new EditorGUI.DisabledScope(i == 0 || i == phases.Count - 1))
                        if (GUILayout.Button("Down", GUILayout.Width(48))) Swap(i, i + 1);
                    using (new EditorGUI.DisabledScope(i == 0))
                        if (GUILayout.Button("-", GUILayout.Width(24))) phases.RemoveAt(i);
                }
            }
            if (GUILayout.Button("+ Add follow-up clip")) phases.Add(new Phase());
            if (draft.IsSmash) EditorGUILayout.HelpBox("The dive holds until ground contact. Enable Damage On Impact in the dive timing for an impact hit.", MessageType.Info);
        }

        void Swap(int i, int j) => (phases[i], phases[j]) = (phases[j], phases[i]);

        void Apply(string stateName, string exit)
        {
            string path = null;
            if (!original)
            {
                path = EditorUtility.SaveFilePanelInProject("Save new attack", stateName, "asset",
                    "Choose a new asset path.", "Assets/Scripts/Moves/Attacks");
                if (string.IsNullOrEmpty(path)) return;
            }
            Save(stateName, exit, path);
        }

        void Save(string stateName, string exit, string path)
        {
            var asset = original;
            if (!asset && System.IO.File.Exists(path)) { error = "Choose a new filename. Existing assets are preserved."; return; }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Configure combat attack");
            try
            {
                if (!manual)
                {
                    draft.Anim = stateName;
                    draft.Name = draft.Name.Trim();
                    if (!asset)
                    {
                        asset = Instantiate(draft);
                        asset.hideFlags = HideFlags.None;
                        AssetDatabase.CreateAsset(asset, path);
                        if (!AssetDatabase.Contains(asset)) throw new InvalidOperationException("Could not create the attack.");
                    }
                    else
                    {
                        Undo.RegisterCompleteObjectUndo(asset, "Configure attack");
                        EditorUtility.CopySerializedManagedFieldsOnly(draft, asset);
                    }
                    AttackAnimatorBuilder.Build(controller, asset, phases, exit);
                }
                if (register) MoveRegistration.Add(manager, asset, prefixes[selectedPath]);
                if (!manual)
                {
                    EditorUtility.SetDirty(asset);
                    AssetDatabase.SaveAssetIfDirty(asset);
                    AssetDatabase.SaveAssetIfDirty(controller);
                }
                Undo.CollapseUndoOperations(group);
            }
            catch (Exception ex)
            {
                Undo.RevertAllDownToGroup(group);
                if (path != null && asset && AssetDatabase.GetAssetPath(asset) == path) AssetDatabase.DeleteAsset(path);
                error = ex.Message;
                Debug.LogException(ex);
                return;
            }
            onSaved?.Invoke(asset);
            Close();
        }
    }
}

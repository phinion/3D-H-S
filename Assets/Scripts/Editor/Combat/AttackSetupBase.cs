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
    internal abstract class AttackSetupBase : EditorWindow
    {
        Action<AttackSO> onSaved;
        protected AnimatorController controller;
        protected MovesManager manager;
        protected AttackSO draft, original;
        protected SerializedObject data;
        protected List<Phase> phases;
        readonly List<AttackSO[]> prefixes = new List<AttackSO[]>();
        protected string[] paths;
        protected int selectedPath, destination;
        protected bool manual, register;
        protected string error, snapshot;

        protected static void Launch<T>(Action<AttackSO> onSaved, Animator rig, AttackSO source, bool create,
            AnimationClip audition = null, int phaseIndex = 0) where T : AttackSetupBase
        {
            var setup = CreateInstance<T>();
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
            var states = AttackAnimatorBuilder.States(setup.controller);
            var existing = AttackAnimatorBuilder.ResolveState(states,
                setup.draft.Anim, false);
            setup.manual = !create && existing && !AttackAnimatorBuilder.IsGenerated(setup.controller, source);
            setup.destination = setup.draft.isLauncher || (setup.draft.suspendGravity && !setup.draft.IsSmash) ? 1 : 0;
            if (source)
            {
                var last = AttackAnimatorBuilder.ResolveState(states,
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

        protected void LoadPaths()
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

        protected virtual void OnDestroy()
        {
            data?.Dispose();
            if (draft) DestroyImmediate(draft);
        }

        protected string StateName => original && !string.IsNullOrEmpty(original.Anim) ? original.Anim : draft.Name?.Trim();
        protected string ExitState => destination == 0 ? "Idle" : "Fall";
        protected string SubmitLabel => manual ? "Register branch" : original ? "Apply setup" : "Create attack...";

        protected string ValidateSetup()
        {
            if (!draft || data == null || EditorApplication.isPlayingOrWillChangePlaymode)
                return "Reopen attack setup in Edit Mode.";
            if (!original && snapshot != null) return "The original attack has been deleted.";
            string problem = manual ? null : AttackAnimatorBuilder.Validate(controller, original, StateName, phases, draft.IsSmash, ExitState);
            if (string.IsNullOrWhiteSpace(draft.Name)) problem = "Enter an attack name.";
            if (original && EditorJsonUtility.ToJson(original) != snapshot) problem = "The source attack changed. Reopen setup before saving.";
            if (problem == null && register)
                problem = MoveRegistration.Validate(manager, draft, prefixes[selectedPath], original);
            return problem;
        }

        protected string PhaseLabel(int i)
        {
            bool smash = draft.IsSmash && phases.Count >= 3;
            return i == 0 ? "Opening" : smash && i == phases.Count - 2 ? "Dive" :
                smash && i == phases.Count - 1 ? "Landing" : $"Phase {i + 1}";
        }

        protected void Swap(int i, int j) => (phases[i], phases[j]) = (phases[j], phases[i]);

        protected void Apply()
        {
            if (ValidateSetup() != null) return;
            string stateName = StateName, exit = ExitState;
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

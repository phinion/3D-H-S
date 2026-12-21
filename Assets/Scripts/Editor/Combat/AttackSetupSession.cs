using System;
using System.Collections.Generic;
using System.Linq;
using Attack;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CombatAuthoring
{
    internal sealed class AttackSetupSession : IDisposable
    {
        public readonly AnimatorController Controller;
        public MovesManager Manager { get; private set; }
        public readonly AttackSO Draft, Original;
        public readonly SerializedObject Data;
        public readonly List<AnimationPhase> Phases;
        readonly List<AttackSO[]> prefixes = new List<AttackSO[]>();
        public string[] Paths { get; private set; }
        public int SelectedPath, Destination;
        public readonly bool Manual;
        public bool Register;
        readonly string snapshot;

        public AttackSetupSession(Animator rig, AttackSO source, bool create, AnimationClip audition, int phaseIndex)
        {
            Controller = rig ? rig.runtimeAnimatorController as AnimatorController : null;
            Original = create ? null : source;
            Draft = source ? UnityEngine.Object.Instantiate(source) : ScriptableObject.CreateInstance<AttackSO>();
            Draft.hideFlags = HideFlags.HideAndDontSave;
            if (create)
            {
                Draft.Name = source ? source.Name + " Copy" : "";
                if (!source) Draft.commitTime = 0.15f;
            }
            else snapshot = EditorJsonUtility.ToJson(source);

            Data = new SerializedObject(Draft);
            var animations = new AttackAnimations(Controller);
            Phases = animations.Read(Draft);
            if (audition && phaseIndex >= 0 && phaseIndex < Phases.Count) Phases[phaseIndex].clip = audition;
            var existing = animations.Resolve(Draft.Anim, false);
            Manual = !create && existing && !AttackAnimatorBuilder.IsGenerated(Controller, source);
            Destination = (Draft.FinalTiming.motion is LaunchMotion or SuspendMotion) && !Draft.IsSmash ? 1 : 0;
            if (source)
            {
                int lastIndex = Phases.Count - 1;
                var last = animations.Resolve(new AttackPhases(Data).StateKey(lastIndex), lastIndex > 0);
                if (last && last.transitions.Any(t => t.destinationState && t.destinationState.name == "Fall"))
                    Destination = 1;
            }
            Register = Manual;
            SetManager(CombatRig.MovesFor(rig));
        }

        public void SetManager(MovesManager manager)
        {
            Manager = manager;
            prefixes.Clear();
            prefixes.Add(Array.Empty<AttackSO>());
            foreach (var branch in MoveRegistration.Paths(Manager))
                for (int length = 1; length <= branch.Length; length++)
                {
                    var path = branch.Take(length).ToArray();
                    if (!prefixes.Any(p => p.SequenceEqual(path))) prefixes.Add(path);
                }
            Paths = prefixes.Select(p => p.Length == 0 ? "Standalone" :
                "After " + string.Join(" > ", p.Select(a => a.Name))).ToArray();
            SelectedPath = 0;
        }

        public void Dispose()
        {
            Data?.Dispose();
            if (Draft) UnityEngine.Object.DestroyImmediate(Draft);
        }

        public string StateName => Original && !string.IsNullOrEmpty(Original.Anim) ? Original.Anim : Draft.Name?.Trim();
        public string ExitState => Destination == 0 ? "Idle" : "Fall";

        public string ValidateSetup()
        {
            if (!Draft || Data == null || EditorApplication.isPlayingOrWillChangePlaymode)
                return "Reopen attack setup in Edit Mode.";
            if (!Original && snapshot != null) return "The original attack has been deleted.";
            string problem = Manual ? null : AttackAnimatorBuilder.Validate(Controller, Original, StateName, Phases, Draft.IsSmash, ExitState);
            if (string.IsNullOrWhiteSpace(Draft.Name)) problem = "Enter an attack name.";
            if (Original && EditorJsonUtility.ToJson(Original) != snapshot) problem = "The source attack changed. Reopen setup before saving.";
            if (Register && (SelectedPath < 0 || SelectedPath >= prefixes.Count)) return "Choose a combo path.";
            if (problem == null && Register)
                problem = MoveRegistration.Validate(Manager, Draft, prefixes[SelectedPath], Original);
            return problem;
        }

        public string PhaseLabel(int i) => AttackPhases.Label(i, Phases.Count, Draft.IsSmash);

        public void Swap(int i, int j) => (Phases[i], Phases[j]) = (Phases[j], Phases[i]);

        // Revalidate after the file picker. Assets and scene branches can change while setup is open.
        public string Save(string path, out AttackSO saved)
        {
            saved = null;
            string problem = ValidateSetup();
            if (problem != null) return problem;
            var asset = Original;
            if (!asset && (string.IsNullOrEmpty(path) || System.IO.File.Exists(path)))
                return "Choose a new filename. Existing assets are preserved.";
            bool created = false;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Configure combat attack");
            try
            {
                if (!Manual)
                {
                    Draft.Anim = StateName;
                    Draft.Name = Draft.Name.Trim();
                    if (!asset)
                    {
                        asset = UnityEngine.Object.Instantiate(Draft);
                        asset.hideFlags = HideFlags.None;
                        AssetDatabase.CreateAsset(asset, path);
                        created = AssetDatabase.Contains(asset);
                        if (!created) throw new InvalidOperationException("Could not create the attack.");
                    }
                    else
                    {
                        Undo.RegisterCompleteObjectUndo(asset, "Configure attack");
                        EditorUtility.CopySerializedManagedFieldsOnly(Draft, asset);
                    }
                    AttackAnimatorBuilder.Build(Controller, asset, Phases, ExitState);
                }
                if (Register) MoveRegistration.Add(Manager, asset, prefixes[SelectedPath]);
                if (!Manual)
                {
                    EditorUtility.SetDirty(asset);
                    AssetDatabase.SaveAssetIfDirty(asset);
                    AssetDatabase.SaveAssetIfDirty(Controller);
                }
                Undo.CollapseUndoOperations(group);
            }
            catch (Exception ex)
            {
                Undo.RevertAllDownToGroup(group);
                if (created && asset && AssetDatabase.GetAssetPath(asset) == path) AssetDatabase.DeleteAsset(path);
                Debug.LogException(ex);
                return ex.Message;
            }
            saved = asset;
            return null;
        }
    }
}

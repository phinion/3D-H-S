using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Attack;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Phase = CombatAuthoring.AttackAnimatorBuilder.Phase;

namespace CombatAuthoring
{
    internal sealed class ToolkitSetupWindow : AttackSetupBase
    {
        VisualElement root;
        DropdownField path;
        bool wasSmash;

        public static void Open(Action<AttackSO> saved, Animator rig, AttackSO source, bool create,
            AnimationClip audition, int phaseIndex) =>
            Launch<ToolkitSetupWindow>(saved, rig, source, create, audition, phaseIndex);

        public void CreateGUI()
        {
            rootVisualElement.Clear();
            if (!draft || data == null)
            {
                rootVisualElement.Add(new HelpBox("Reopen attack setup in Edit Mode.", HelpBoxMessageType.Info));
                return;
            }

            var folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this)));
            var layout = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(folder.Replace('\\', '/') + "/ToolkitSetup.uxml");
            layout.CloneTree(rootVisualElement);
            root = rootVisualElement.Q("setup-root");
            root.EnableInClassList("light-theme", !EditorGUIUtility.isProSkin);
            root.Q<Label>("heading").text = original ? original.Name : "Create attack";
            var animator = root.Q<ObjectField>("controller");
            animator.objectType = typeof(AnimatorController);
            animator.SetValueWithoutNotify(controller);
            animator.SetEnabled(false);
            Show("manual", manual);
            Show("configure", !manual);
            path = root.Q<DropdownField>("path");
            var managerField = root.Q<ObjectField>("manager");
            managerField.objectType = typeof(MovesManager);
            managerField.SetValueWithoutNotify(manager);
            SetPaths();
            managerField.RegisterValueChangedCallback(e =>
            {
                manager = e.newValue as MovesManager;
                LoadPaths();
                SetPaths();
                ValidateForm();
            });
            path.RegisterValueChangedCallback(_ => { selectedPath = path.index; ValidateForm(); });
            var toggle = root.Q<Toggle>("register");
            toggle.SetValueWithoutNotify(register);
            toggle.RegisterValueChangedCallback(e => { register = e.newValue; ValidateForm(); });

            if (!manual)
            {
                var settings = root.Q("settings");
                settings.Bind(data);
                settings.TrackSerializedObjectValue(data, _ =>
                {
                    if (draft.IsSmash != wasSmash) DrawPhases();
                    ValidateForm();
                });
                var exit = root.Q<DropdownField>("destination");
                exit.choices = new List<string> { "Idle", "Fall" };
                exit.SetValueWithoutNotify(ExitState);
                exit.RegisterValueChangedCallback(_ => { destination = exit.index; ValidateForm(); });
                root.Q<Button>("add-phase").clicked += () => { phases.Add(new Phase()); DrawPhases(); };
                DrawPhases();
            }

            root.Q<Button>("cancel").clicked += Close;
            var submit = root.Q<Button>("submit");
            submit.text = SubmitLabel;
            submit.clicked += () =>
            {
                error = null;
                Apply();
                if (this && draft) ValidateForm();
            };
            ValidateForm();
        }

        void Show(string id, bool visible) =>
            root.Q(id).style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        void SetPaths()
        {
            path.choices = paths.ToList();
            path.SetValueWithoutNotify(paths[selectedPath]);
        }

        void DrawPhases()
        {
            var rows = root.Q("sequence");
            rows.Clear();
            wasSmash = draft.IsSmash;
            for (int i = 0; i < phases.Count; i++) AddRow(rows, i, phases[i]);
            root.Q<Label>("sequence-info").text = wasSmash ?
                "The dive holds until ground contact. Set impact damage on the dive in the inspector." :
                "The opening plays by crossfade. Follow-ups play in order. Applying saves the attack and its generated Animator states.";
            ValidateForm();
        }

        void AddRow(VisualElement parent, int index, Phase phase)
        {
            var row = new VisualElement { name = "phase-" + index };
            row.AddToClassList("phase-row");
            row.Add(new Label(PhaseLabel(index)));
            var clip = new ObjectField { name = "motion", objectType = typeof(AnimationClip), allowSceneObjects = false };
            clip.SetValueWithoutNotify(phase.clip);
            clip.RegisterValueChangedCallback(e => { phase.clip = e.newValue as AnimationClip; ValidateForm(); });
            row.Add(clip);
            var speed = new FloatField { name = "speed", tooltip = "Playback speed multiplier" };
            speed.SetValueWithoutNotify(phase.speed);
            speed.RegisterValueChangedCallback(e => { phase.speed = e.newValue; ValidateForm(); });
            row.Add(speed);
            AddButton("Up", index > 1, () => Swap(index, index - 1));
            AddButton("Down", index > 0 && index < phases.Count - 1, () => Swap(index, index + 1));
            AddButton("Remove", index > 0, () => phases.RemoveAt(index));
            parent.Add(row);

            void AddButton(string label, bool enabled, Action action)
            {
                var button = new Button(() => { action(); DrawPhases(); }) { text = label, name = label.ToLowerInvariant() };
                button.SetEnabled(enabled);
                row.Add(button);
            }
        }

        void OnFocus()
        {
            if (root != null && draft) ValidateForm();
        }

        void ValidateForm()
        {
            Show("registration", register);
            root.Q<Label>("state-name").text = "Opening state   " + StateName;
            var problem = ValidateSetup();
            var help = root.Q<HelpBox>("problem");
            help.text = problem ?? error ?? "";
            Show("problem", !string.IsNullOrEmpty(help.text));
            root.Q<Button>("submit").SetEnabled(problem == null);
        }

        protected override void OnDestroy()
        {
            root?.Q("settings")?.Unbind();
            base.OnDestroy();
        }
    }
}

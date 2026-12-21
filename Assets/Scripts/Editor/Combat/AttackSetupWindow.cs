using Attack;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CombatAuthoring
{
    internal sealed class AttackSetupWindow : AttackSetupBase
    {
        Vector2 scroll;

        public static void Open(CombatEditorWindow editor, Animator rig, AttackSO source, bool create,
            AnimationClip audition, int phaseIndex)
        {
            Launch<AttackSetupWindow>(asset => { if (editor) editor.ShowAttack(asset); }, rig, source, create, audition, phaseIndex);
        }

        void OnGUI()
        {
            if (setup == null || !setup.Draft || setup.Data == null || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("Reopen attack setup in Edit Mode.", MessageType.Info);
                return;
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField(setup.Original ? setup.Original.Name : "New attack", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("Animator", setup.Controller, typeof(AnimatorController), false);

            if (setup.Manual)
                EditorGUILayout.HelpBox("This attack uses hand-authored states. Duplicate it to build a separate sequence. Registration leaves its Animator unchanged.", MessageType.Info);
            else
            {
                setup.Data.Update();
                EditorGUILayout.PropertyField(setup.Data.FindProperty("Name"));
                if (setup.Original && !string.IsNullOrEmpty(setup.Original.Anim))
                    EditorGUILayout.LabelField("Opening state", setup.Original.Anim);
                EditorGUILayout.PropertyField(setup.Data.FindProperty("priority"));
                EditorGUILayout.PropertyField(setup.Data.FindProperty("requiredInputs"), true);
                EditorGUILayout.PropertyField(setup.Data.FindProperty("groundSmash"));
                setup.Data.ApplyModifiedProperties();
                DrawSequence();
                setup.Destination = EditorGUILayout.Popup("Return to", setup.Destination, new[] { "Idle", "Fall" });
                EditorGUILayout.HelpBox("Apply writes the attack and its generated states. The opening plays by crossfade. Follow-up clips play in order.", MessageType.Info);
                setup.Register = EditorGUILayout.ToggleLeft("Register in moveset", setup.Register);
            }

            if (setup.Register)
            {
                var next = (MovesManager)EditorGUILayout.ObjectField("Scene moveset", setup.Manager, typeof(MovesManager), true);
                if (next != setup.Manager) setup.SetManager(next);
                setup.SelectedPath = EditorGUILayout.Popup("Combo path", setup.SelectedPath, setup.Paths);
                EditorGUILayout.HelpBox("Adds a new branch. Save the scene to keep the registration.", MessageType.Info);
            }
            string problem = setup.ValidateSetup();
            if (problem != null) EditorGUILayout.HelpBox(problem, MessageType.Warning);
            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Error);
            EditorGUILayout.EndScrollView();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Cancel")) { Close(); return; }
                using (new EditorGUI.DisabledScope(problem != null))
                    if (GUILayout.Button(SubmitLabel))
                        Apply();
            }
        }

        void DrawSequence()
        {
            GUILayout.Space(8);
            EditorGUILayout.LabelField("Phase sequence", "Clip                                         Speed", EditorStyles.boldLabel);
            for (int i = 0; i < setup.Phases.Count; i++)
            {
                var phase = setup.Phases[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(setup.PhaseLabel(i), GUILayout.Width(65));
                    phase.clip = (AnimationClip)EditorGUILayout.ObjectField(phase.clip, typeof(AnimationClip), false);
                    phase.speed = EditorGUILayout.FloatField(phase.speed, GUILayout.Width(45));
                    using (new EditorGUI.DisabledScope(i <= 1))
                        if (GUILayout.Button("Up", GUILayout.Width(36))) setup.Swap(i, i - 1);
                    using (new EditorGUI.DisabledScope(i == 0 || i == setup.Phases.Count - 1))
                        if (GUILayout.Button("Down", GUILayout.Width(48))) setup.Swap(i, i + 1);
                    using (new EditorGUI.DisabledScope(i == 0))
                        if (GUILayout.Button("-", GUILayout.Width(24))) setup.Phases.RemoveAt(i);
                }
            }
            if (GUILayout.Button("+ Add follow-up clip")) setup.Phases.Add(new AnimationPhase());
            if (setup.Draft.IsSmash) EditorGUILayout.HelpBox("The dive holds until ground contact. Enable Damage On Impact in the dive timing for an impact hit.", MessageType.Info);
        }

    }
}

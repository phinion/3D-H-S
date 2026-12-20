using Attack;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Phase = CombatAuthoring.AttackAnimatorBuilder.Phase;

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
            string problem = ValidateSetup();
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
            for (int i = 0; i < phases.Count; i++)
            {
                var phase = phases[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(PhaseLabel(i), GUILayout.Width(65));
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

    }
}

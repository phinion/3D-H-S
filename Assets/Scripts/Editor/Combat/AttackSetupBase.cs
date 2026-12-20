using System;
using Attack;
using UnityEditor;
using UnityEngine;

namespace CombatAuthoring
{
    internal abstract class AttackSetupBase : EditorWindow
    {
        Action<AttackSO> onSaved;
        protected AttackSetupSession setup;
        protected string error;
        protected string SubmitLabel => setup.Manual ? "Register branch" : setup.Original ? "Apply setup" : "Create attack...";

        protected static void Launch<T>(Action<AttackSO> onSaved, Animator rig, AttackSO source, bool create,
            AnimationClip audition = null, int phaseIndex = 0) where T : AttackSetupBase
        {
            var window = CreateInstance<T>();
            window.onSaved = onSaved;
            window.setup = new AttackSetupSession(rig, source, create, audition, phaseIndex);
            window.minSize = new Vector2(485, 430);
            window.titleContent = new GUIContent(create ? "Create attack" : "Attack setup");
            window.ShowUtility();
        }

        protected virtual void OnDestroy() => setup?.Dispose();

        protected void Apply()
        {
            if (setup.ValidateSetup() != null) return;
            string path = null;
            if (!setup.Original)
            {
                path = EditorUtility.SaveFilePanelInProject("Save new attack", setup.StateName, "asset",
                    "Choose a new asset path.", "Assets/Scripts/Moves/Attacks");
                if (string.IsNullOrEmpty(path)) return;
            }
            Save(path);
        }

        void Save(string path)
        {
            error = setup.Save(path, out var asset);
            if (error != null) return;
            onSaved?.Invoke(asset);
            Close();
        }
    }
}

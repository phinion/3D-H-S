using System;
using System.Linq;
using Attack;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.UIElements;

namespace CombatAuthoring
{
    // Bridge the existing preview and timing controls while the panels migrate independently.
    internal sealed class CombatWorkspace : IDisposable
    {
        readonly VisualElement root;
        readonly DropdownField phase;
        readonly IMGUIContainer canvas, tracks;
        readonly Button play;
        readonly Slider scrub;
        readonly Label frame;
        readonly AttackTimeline timeline = new AttackTimeline();
        SerializedObject data;
        Animator rig;
        AttackSO attack;
        CombatPreview preview;
        AnimatorState[] states = Array.Empty<AnimatorState>();
        AnimationClip clip;
        bool playing;
        float progress, speed;
        double lastTick;

        public CombatWorkspace(VisualElement root)
        {
            this.root = root;
            phase = root.Q<DropdownField>("phase");
            canvas = root.Q<IMGUIContainer>("preview");
            tracks = root.Q<IMGUIContainer>("timeline");
            play = root.Q<Button>("play");
            scrub = root.Q<Slider>("scrub");
            frame = root.Q<Label>("frame");
            canvas.onGUIHandler = DrawPreview;
            tracks.onGUIHandler = DrawTimeline;
            phase.RegisterValueChangedCallback(_ => SetPhase());
            play.clicked += () =>
            {
                playing = !playing;
                play.text = playing ? "Pause" : "Play";
                lastTick = EditorApplication.timeSinceStartup;
                if (playing && progress >= 1) Seek(0);
            };
            scrub.RegisterValueChangedCallback(e => { Pause(); Seek(e.newValue); });
        }

        public void Bind(AttackSO next, Animator animator)
        {
            var previousClip = attack == next ? clip : null;
            float previousProgress = progress;
            int index = attack == next ? Mathf.Max(0, phase.index) : 0;
            if (animator != rig || !animator || !next) Release();
            data?.Dispose();
            attack = next;
            rig = animator;
            data = attack ? new SerializedObject(attack) : null;
            root.Q<Label>("title").text = attack ? AttackBrowser.Title(attack) : "Select an attack";
            root.Q<Label>("asset").text = attack ? attack.name : "-";
            root.Q<Label>("asset").tooltip = attack ? AssetDatabase.GetAssetPath(attack) : "";
            root.Q<Label>("state").text = attack ? attack.Anim : "-";
            root.Q<Label>("priority").text = attack ? attack.priority.ToString() : "-";
            var inputs = data?.FindProperty("requiredInputs");
            root.Q<Label>("inputs").text = inputs == null || inputs.arraySize == 0 ? "-" :
                string.Join(", ", Enumerable.Range(0, inputs.arraySize)
                    .Select(i => inputs.GetArrayElementAtIndex(i).objectReferenceValue)
                    .Select(input => input ? input.name : "Missing"));

            var controller = rig ? rig.runtimeAnimatorController as AnimatorController : null;
            states = CombatEditorWindow.States(controller);
            int count = data?.FindProperty("additionalPhases").arraySize ?? 0;
            phase.choices = Enumerable.Range(0, count + 1).Select(i =>
                i == 0 ? "Opening" : attack.IsSmash && i == count ? "Landing" :
                attack.IsSmash && i == count - 1 ? "Dive" : $"Phase {i + 1}").ToList();
            phase.SetValueWithoutNotify(phase.choices[Mathf.Min(index, count)]);
            phase.SetEnabled(count > 0);
            SetPhase();
            if (clip && clip == previousClip && phase.index == index) Seek(previousProgress);
        }

        SerializedProperty CurrentPhase() => phase.index <= 0 ? data.FindProperty("timing") :
            data.FindProperty("additionalPhases").GetArrayElementAtIndex(phase.index - 1);

        void SetPhase()
        {
            Pause();
            string key = !attack ? "" : phase.index <= 0 ? attack.Anim :
                CurrentPhase().FindPropertyRelative("animatorTag").stringValue;
            var state = CombatEditorWindow.ResolveState(states, key, phase.index > 0);
            clip = state ? state.motion as AnimationClip : null;
            speed = state && state.speed > 0 ? state.speed : 1;
            bool valid = clip && !clip.legacy && clip.length > 0;
            if (!valid) clip = null;
            root.Q<Label>("clip").text = clip ? clip.name : "-";
            play.SetEnabled(valid);
            scrub.SetEnabled(valid);
            Seek(0);
        }

        void Seek(float t)
        {
            progress = t;
            scrub.SetValueWithoutNotify(t);
            float frames = clip ? clip.frameRate * clip.length : 0;
            frame.text = clip ? $"{Mathf.RoundToInt(t * frames)} / {Mathf.RoundToInt(frames)}" : "-";
            canvas.MarkDirtyRepaint();
            tracks.MarkDirtyRepaint();
        }

        public void Pause()
        {
            playing = false;
            play.text = "Play";
        }

        public void Tick()
        {
            if (!playing || !clip) return;
            double now = EditorApplication.timeSinceStartup;
            Seek((progress + (float)(now - lastTick) * speed / clip.length) % 1);
            lastTick = now;
        }

        void DrawPreview()
        {
            var rect = canvas.contentRect;
            if (rect.width < 1 || rect.height < 1) return;
            if (!rig || !clip || !attack)
            {
                GUI.Label(rect, !attack ? "Select an attack" : !rig ? "Assign a preview rig in the toolbar" :
                    "No compatible clip on this rig", EditorStyles.centeredGreyMiniLabel);
                return;
            }
            data.UpdateIfRequiredOrScript();
            preview ??= new CombatPreview(rig);
            preview.Draw(rect, clip, progress, (AttackTiming)CurrentPhase().boxedValue, true, false, false);
            if (GUI.changed) canvas.MarkDirtyRepaint();
        }

        void DrawTimeline()
        {
            if (!attack || tracks.contentRect.width < 280) return;
            data.UpdateIfRequiredOrScript();
            timeline.Draw(tracks.contentRect, CurrentPhase(), phase.index <= 0 ? data.FindProperty("commitTime") : null,
                progress, clip);
            if (data.ApplyModifiedProperties()) Seek(progress);
        }

        public void Release()
        {
            Pause();
            preview?.Dispose();
            preview = null;
        }

        public void Dispose()
        {
            Release();
            data?.Dispose();
        }
    }
}

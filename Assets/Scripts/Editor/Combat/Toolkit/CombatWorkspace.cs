using System;
using System.Linq;
using Attack;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace CombatAuthoring
{
    internal sealed class CombatWorkspace : IDisposable
    {
        readonly VisualElement root;
        readonly DropdownField phase, rate;
        readonly IMGUIContainer canvas, tracks;
        readonly Button play, restore;
        readonly Toggle loop;
        readonly Slider scrub;
        readonly Label frame;
        readonly ObjectField clipField;
        readonly AttackInspector inspector;
        readonly PreviewTools tools;
        readonly AttackTimeline timeline = new AttackTimeline();
        readonly Action renamed;
        static readonly float[] Rates = { 0.25f, 0.5f, 1, 2 };
        SerializedObject data;
        Animator rig;
        AttackSO attack;
        CombatPreview preview;
        AnimatorState[] states = Array.Empty<AnimatorState>();
        AnimationClip mapped, clip;
        bool playing;
        float progress, stateSpeed;
        double lastTick;
        public AnimationClip Audition => clip != mapped ? clip : null;
        public int PhaseIndex => Mathf.Max(0, phase.index);

        public CombatWorkspace(VisualElement root, Action renamed)
        {
            this.root = root;
            this.renamed = renamed;
            phase = root.Q<DropdownField>("phase");
            canvas = root.Q<IMGUIContainer>("preview");
            tracks = root.Q<IMGUIContainer>("timeline");
            play = root.Q<Button>("play");
            scrub = root.Q<Slider>("scrub");
            frame = root.Q<Label>("frame");
            loop = root.Q<Toggle>("loop");
            rate = root.Q<DropdownField>("rate");
            rate.choices = new() { "0.25x", "0.5x", "1x", "2x" };
            rate.SetValueWithoutNotify(rate.choices[2]);
            inspector = new AttackInspector(root, Changed);
            tools = new PreviewTools(root, CurrentPhase, canvas.MarkDirtyRepaint, MakeBox,
                () => { preview?.Hitboxes.ResetEnemy(); canvas.MarkDirtyRepaint(); });
            canvas.onGUIHandler = DrawPreview;
            tracks.onGUIHandler = DrawTimeline;
            phase.RegisterValueChangedCallback(_ => SetPhase(null));
            root.Q<Button>("reset-camera").clicked += () => { preview?.ResetCamera(); canvas.MarkDirtyRepaint(); };
            clipField = root.Q<ObjectField>("clip");
            clipField.objectType = typeof(AnimationClip);
            clipField.RegisterValueChangedCallback(e => SetClip(e.newValue as AnimationClip));
            restore = root.Q<Button>("restore");
            restore.clicked += () => SetClip(null);
            canvas.RegisterCallback<DragUpdatedEvent>(e =>
            {
                if (!attack || !(DragAndDrop.objectReferences.FirstOrDefault() is AnimationClip)) return;
                DragAndDrop.visualMode = DragAndDropVisualMode.Link;
                e.StopPropagation();
            });
            canvas.RegisterCallback<DragPerformEvent>(e =>
            {
                if (!attack || !(DragAndDrop.objectReferences.FirstOrDefault() is AnimationClip dropped)) return;
                DragAndDrop.AcceptDrag();
                SetClip(dropped);
                e.StopPropagation();
            });
            play.clicked += () =>
            {
                playing = !playing;
                play.text = playing ? "Pause" : "Play";
                lastTick = EditorApplication.timeSinceStartup;
                if (playing && progress >= 1) Seek(0);
            };
            root.Q<Button>("rewind").clicked += () => { Pause(); Seek(0); };
            root.Q<Button>("previous").clicked += () => Step(-1);
            root.Q<Button>("next").clicked += () => Step(1);
            scrub.RegisterValueChangedCallback(e => { Pause(); Seek(e.newValue); });
        }

        public void Bind(AttackSO next, Animator animator)
        {
            bool same = attack == next && animator == rig;
            int index = same ? PhaseIndex : 0;
            var previousClip = same ? clip : null;
            var audition = same ? Audition : null;
            float previousProgress = progress;
            if (animator != rig || !animator || !next) Release();
            inspector.Clear();
            data?.Dispose();
            attack = next;
            rig = animator;
            data = attack ? new SerializedObject(attack) : null;
            root.Q("stage").SetEnabled(attack);
            root.Q<Label>("title").text = attack ? AttackBrowser.Title(attack) : "Select an attack";
            root.Q<Label>("asset").text = attack ? attack.name : "-";
            root.Q<Label>("asset").tooltip = attack ? AssetDatabase.GetAssetPath(attack) : "";
            root.Q<Label>("state").text = attack ? attack.Anim : "-";
            var controller = rig ? rig.runtimeAnimatorController as AnimatorController : null;
            states = CombatEditorWindow.States(controller);
            UpdatePhases(index);
            SetPhase(audition);
            if (clip && clip == previousClip && PhaseIndex == index) Seek(previousProgress);
        }

        void UpdatePhases(int index)
        {
            int count = data?.FindProperty("additionalPhases").arraySize ?? 0;
            var names = Enumerable.Range(0, count + 1).Select(i =>
                i == 0 ? "Opening" : attack.IsSmash && i == count ? "Landing" :
                attack.IsSmash && i == count - 1 ? "Dive" : $"Phase {i + 1}").ToList();
            if (!phase.choices.SequenceEqual(names)) phase.choices = names;
            phase.SetValueWithoutNotify(names[Mathf.Min(index, count)]);
            phase.SetEnabled(count > 0);
        }

        SerializedProperty CurrentPhase() => PhaseIndex == 0 ? data.FindProperty("timing") :
            data.FindProperty("additionalPhases").GetArrayElementAtIndex(PhaseIndex - 1);

        void SetPhase(AnimationClip audition)
        {
            preview?.Hitboxes.ClearSelection();
            string key = !attack ? "" : PhaseIndex == 0 ? attack.Anim :
                CurrentPhase().FindPropertyRelative("animatorTag").stringValue;
            var state = CombatEditorWindow.ResolveState(states, key, PhaseIndex > 0);
            mapped = state ? state.motion as AnimationClip : null;
            stateSpeed = state && state.speed > 0 ? state.speed : 1;
            if (attack)
            {
                inspector.Bind(data, CurrentPhase(), PhaseIndex == 0);
                tools.Refresh(true);
            }
            SetClip(audition);
        }

        void SetClip(AnimationClip candidate)
        {
            Pause();
            clip = candidate ? candidate : mapped;
            clipField.SetValueWithoutNotify(clip);
            clipField.EnableInClassList("audition", Audition);
            restore.SetEnabled(Audition);
            root.Q<Label>("speed").text = Audition ? "Preview only" : clip ? $"State {stateSpeed:0.##}x" : "";
            bool valid = clip && !clip.legacy && clip.length > 0;
            foreach (var name in new[] { "rewind", "previous", "play", "next", "scrub", "loop", "rate" })
                root.Q(name).SetEnabled(valid);
            Seek(0);
        }

        void Step(int delta)
        {
            Pause();
            float frames = clip.length * clip.frameRate;
            if (frames > 0) Seek((Mathf.Round(progress * frames) + delta) / frames);
        }

        void Seek(float t)
        {
            progress = Mathf.Clamp01(t);
            scrub.SetValueWithoutNotify(progress);
            float frames = clip ? clip.frameRate * clip.length : 0;
            frame.text = clip ? $"{Mathf.RoundToInt(progress * frames)} / {Mathf.RoundToInt(frames)}    {progress * clip.length:0.000}s" : "-";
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
            float speed = Rates[rate.index] * (Audition ? 1 : stateSpeed);
            float t = progress + (float)(now - lastTick) * speed / clip.length;
            lastTick = now;
            if (t >= 1 && !loop.value) Pause();
            Seek(loop.value ? t % 1 : t);
        }

        void Changed()
        {
            if (!attack) return;
            var title = root.Q<Label>("title");
            if (title.text != AttackBrowser.Title(attack))
            {
                title.text = AttackBrowser.Title(attack);
                renamed();
            }
            UpdatePhases(PhaseIndex);
            tools.Refresh(false);
            canvas.MarkDirtyRepaint();
            tracks.MarkDirtyRepaint();
        }

        void MakeBox()
        {
            if (preview == null) return;
            data.UpdateIfRequiredOrScript();
            if (tools.MakeBox(preview.Hitboxes) && data.ApplyModifiedProperties()) Changed();
        }

        void DrawPreview()
        {
            var rect = canvas.contentRect;
            if (rect.width < 1 || rect.height < 1) return;
            if (!rig || !clip || !attack || clip.legacy || clip.length <= 0)
            {
                GUI.Label(rect, !attack ? "Select an attack" : !rig ? "Assign a preview rig in the toolbar" :
                    "Choose a non-legacy clip to preview", EditorStyles.centeredGreyMiniLabel);
                return;
            }
            data.UpdateIfRequiredOrScript();
            preview ??= new CombatPreview(rig);
            tools.Configure(preview.Hitboxes);
            preview.Draw(rect, clip, progress, (AttackTiming)CurrentPhase().boxedValue,
                tools.Visible, tools.Inactive, tools.Impact);
            if (preview.Hitboxes.Dragging) Pause();
            if (data.ApplyModifiedProperties() || GUI.changed) canvas.MarkDirtyRepaint();
        }

        void DrawTimeline()
        {
            if (!attack || tracks.contentRect.width < 280) return;
            data.UpdateIfRequiredOrScript();
            timeline.Draw(tracks.contentRect, CurrentPhase(), PhaseIndex == 0 ? data.FindProperty("commitTime") : null,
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
            inspector.Clear();
            data?.Dispose();
        }
    }
}

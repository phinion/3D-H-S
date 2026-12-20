using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace CombatAuthoring
{
    internal sealed class ToolkitTimeline
    {
        readonly VisualElement panel, ruler;
        readonly ScrollView rows;
        readonly Label zoomLabel;
        readonly Slider pan;
        readonly DropdownField units;
        readonly Button smaller, larger;
        readonly List<TimingTrack> tracks = new();
        readonly Action<float> scrub;
        readonly Action repaint;
        readonly Label[] ticks = new Label[6];
        readonly VisualElement marker;
        string phasePath, shapeSignature;
        UnityEngine.Object boundTarget;
        AnimationClip clip;

        public SerializedObject Data { get; private set; }
        public string DamagePath => phasePath + ".damage";
        public float Time { get; private set; }
        public float Zoom { get; private set; } = 1;
        public Action Pause { get; }
        float Offset => pan.value * (1 - 1 / Zoom);
        float Frames => clip ? clip.length * clip.frameRate : 0;

        public ToolkitTimeline(VisualElement root, Action pause, Action<float> scrub, Action repaint)
        {
            Pause = pause;
            this.scrub = scrub;
            this.repaint = repaint;
            panel = root.Q("timing");
            rows = panel.Q<ScrollView>("timeline");
            ruler = panel.Q("ruler");
            zoomLabel = panel.Q<Label>("zoom");
            smaller = panel.Q<Button>("zoom-out");
            larger = panel.Q<Button>("zoom-in");
            pan = panel.Q<Slider>("pan");
            units = panel.Q<DropdownField>("units");
            units.choices = new() { "Frames", "Seconds" };
            units.SetValueWithoutNotify(units.choices[0]);
            units.RegisterValueChangedCallback(_ => Refresh());
            smaller.clicked += () => SetZoom(Zoom / 2);
            larger.clicked += () => SetZoom(Zoom * 2);
            panel.Q<Button>("fit").clicked += () => SetZoom(1);
            pan.RegisterValueChangedCallback(_ => Refresh());
            for (int i = 0; i < ticks.Length; i++)
            {
                var tick = new Label { pickingMode = PickingMode.Ignore };
                tick.style.translate = new Translate(Length.Percent(-50), 0);
                ruler.Add(ticks[i] = tick);
            }
            marker = new VisualElement { name = "needle", pickingMode = PickingMode.Ignore };
            ruler.Add(marker);
            ruler.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                ruler.CapturePointer(e.pointerId);
                Scrub(e.localPosition.x);
            });
            ruler.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (ruler.HasPointerCapture(e.pointerId)) Scrub(e.localPosition.x);
            });
            ruler.RegisterCallback<PointerUpEvent>(e => ruler.ReleasePointer(e.pointerId));
        }

        void Scrub(float x)
        {
            Pause();
            scrub(Mathf.Clamp01(Snap(Offset + Mathf.Clamp01(x / ruler.contentRect.width) / Zoom)));
        }

        public float Position(float t) => (t - Offset) * Zoom;
        public float Snap(float t) => Frames <= 0 || t >= 1 ? t : Mathf.Round(t * Frames) / Frames;
        public string Format(float t) => !clip ? t.ToString("0.00") : units.index == 1 ?
            (t * clip.length).ToString(clip.length / Zoom < 0.05f ? "0.000" : "0.00") : Mathf.RoundToInt(t * Frames).ToString();

        void SetZoom(float zoom)
        {
            Zoom = Mathf.Clamp(zoom, 1, 16);
            smaller.SetEnabled(Zoom > 1);
            larger.SetEnabled(Zoom < 16);
            zoomLabel.text = Zoom + "x";
            pan.SetEnabled(Zoom > 1);
            pan.SetValueWithoutNotify(Zoom == 1 ? 0 : Mathf.Clamp01((Time - 0.5f / Zoom) / (1 - 1 / Zoom)));
            Refresh();
        }

        public void Bind(SerializedObject data, SerializedProperty phase, AnimationClip animation)
        {
            bool sameView = data != null && boundTarget == data.targetObject &&
                phasePath == phase?.propertyPath && clip == animation;
            boundTarget = data?.targetObject;
            Data = data;
            panel.SetEnabled(data != null);
            if (sameView)
            {
                Refresh();
                return;
            }
            rows.Clear();
            tracks.Clear();
            phasePath = phase?.propertyPath;
            shapeSignature = null;
            clip = animation;
            SetZoom(1);
        }

        public void Seek(float time)
        {
            Time = time;
            UpdateMarker();
            foreach (var track in tracks) track.Seek();
        }

        void UpdateMarker()
        {
            float x = Position(Time);
            marker.style.display = Data != null && x >= 0 && x <= 1 ? DisplayStyle.Flex : DisplayStyle.None;
            marker.style.left = Length.Percent(x * 100);
        }

        void UpdateRuler()
        {
            bool frames = units.index == 0 && Frames > 0;
            int lastFrame = -1;
            for (int i = 0; i < ticks.Length; i++)
            {
                float t = Offset + i / ((ticks.Length - 1) * Zoom);
                var tick = ticks[i];
                if (frames)
                {
                    int frame = Mathf.RoundToInt(t * Frames);
                    t = frame / Frames;
                    if (frame == lastFrame || Position(t) < 0 || Position(t) > 1)
                    {
                        tick.text = "";
                        continue;
                    }
                    lastFrame = frame;
                }
                tick.style.left = Length.Percent(Position(t) * 100);
                tick.text = Format(t);
            }
        }

        public void Apply()
        {
            if (!Data.ApplyModifiedProperties()) return;
            Refresh();
            repaint();
        }

        public void Refresh()
        {
            UpdateMarker();
            if (Data == null || !Data.targetObject)
            {
                foreach (var tick in ticks) tick.text = "";
                return;
            }
            Data.UpdateIfRequiredOrScript();
            var shapes = Data.FindProperty(phasePath + ".hitboxes");
            if (shapes == null) return;
            var labels = HitboxEditor.Labels(shapes, false);
            string signature = shapes.arraySize + string.Join("|", labels);
            if (signature != shapeSignature)
            {
                shapeSignature = signature;
                rows.Clear();
                tracks.Clear();
                void Add(string key, string title, string path = null, string link = null)
                {
                    var row = new TimingTrack(this, key, title, path ?? phasePath + "." + key, key == "commit", link);
                    rows.Add(row);
                    tracks.Add(row);
                }
                if (phasePath == "timing") Add("commit", "Commit", "commitTime");
                Add("damage", "Damage");
                for (int i = 0; i < shapes.arraySize; i++)
                {
                    var path = shapes.GetArrayElementAtIndex(i).propertyPath;
                    Add("shape-" + i, labels[i + 1], path + ".damageWindow", path + ".overrideDamageWindow");
                }
                Add("buffer", "Input buffer");
                Add("combo", "Combo");
                Add("dodgeCancel", "Dodge cancel");
                Add("movementCancel", "Move cancel");
            }
            UpdateRuler();
            foreach (var track in tracks) track.Refresh();
        }
    }
}

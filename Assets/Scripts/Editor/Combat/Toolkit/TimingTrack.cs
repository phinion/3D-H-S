using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace CombatAuthoring
{
    // A row owns pointer capture. Changes are measured from the original press, never the last paint.
    internal sealed class TimingTrack : VisualElement
    {
        enum Part { None, Start, End, Body, Closed }
        readonly VisualElement lane, bar, left, right, playhead;
        readonly Label value;
        readonly Button link;
        readonly ToolkitTimeline timeline;
        readonly string path, overridePath;
        readonly bool single;
        Part drag;
        float a, b, start, end, pressX;
        int undo;
        bool linked;

        public TimingTrack(ToolkitTimeline owner, string key, string title, string property,
            bool single = false, string overridePath = null)
        {
            name = "track-" + key;
            timeline = owner;
            path = property;
            this.single = single;
            this.overridePath = overridePath;
            AddToClassList("timing-row");
            AddToClassList(overridePath != null ? "shape-track" : key);
            var heading = new VisualElement();
            heading.AddToClassList("track-heading");
            heading.Add(new Label(title) { tooltip = title });
            if (overridePath != null)
            {
                link = new Button(ToggleLink) { tooltip = "Switch between phase damage and independent timing" };
                heading.Add(link);
            }
            Add(heading);
            lane = new VisualElement { name = "lane" };
            Add(lane);
            bar = Element("interval");
            left = Element("start");
            right = Element("end");
            playhead = Element("playhead");
            value = new Label();
            value.AddToClassList("track-value");
            Add(value);
            lane.RegisterCallback<PointerDownEvent>(Press);
            lane.RegisterCallback<PointerMoveEvent>(Move);
            lane.RegisterCallback<PointerUpEvent>(e => { if (e.button == 0) Finish(e.pointerId); });
            lane.RegisterCallback<PointerCancelEvent>(e => Finish(e.pointerId));
            lane.RegisterCallback<PointerCaptureOutEvent>(_ => drag = Part.None);
        }

        VisualElement Element(string id)
        {
            var child = new VisualElement { name = id, pickingMode = PickingMode.Ignore };
            lane.Add(child);
            return child;
        }

        void ToggleLink()
        {
            var data = timeline.Data;
            data.UpdateIfRequiredOrScript();
            var custom = data.FindProperty(overridePath);
            custom.boolValue = !custom.boolValue;
            var window = data.FindProperty(path);
            if (custom.boolValue && window.FindPropertyRelative("start").floatValue ==
                window.FindPropertyRelative("end").floatValue)
                window.boxedValue = data.FindProperty(timeline.DamagePath).boxedValue;
            timeline.Apply();
        }

        public void Refresh()
        {
            var data = timeline.Data;
            linked = overridePath != null && !data.FindProperty(overridePath).boolValue;
            if (link != null) link.text = linked ? "Linked" : "Custom";
            lane.EnableInClassList("linked", linked);
            var property = data.FindProperty(linked ? timeline.DamagePath : path);
            a = single ? 0 : property.FindPropertyRelative("start").floatValue;
            b = single ? property.floatValue : property.FindPropertyRelative("end").floatValue;
            value.text = single ? timeline.Format(b) : b <= a ? "Off" : timeline.Format(a) + " - " + timeline.Format(b);
            float x = timeline.Position(a), y = timeline.Position(b);
            bar.style.left = Length.Percent(100 * x);
            bar.style.width = Length.Percent(100 * Mathf.Max(0, y - x));
            left.style.display = single ? DisplayStyle.None : DisplayStyle.Flex;
            left.style.left = Length.Percent(100 * x);
            right.style.left = Length.Percent(100 * y);
            Seek();
        }

        public void Seek() => playhead.style.left = Length.Percent(timeline.Position(timeline.Time) * 100);

        void Press(PointerDownEvent e)
        {
            if (linked || e.button != 0 || drag != Part.None) return;
            float x = e.localPosition.x, w = lane.contentRect.width;
            float l = timeline.Position(a) * w, r = timeline.Position(b) * w;
            float grip = single ? 5 : Mathf.Min(4, Mathf.Max(0, r - l) * 0.25f);
            if (!single && x >= l - 5 && x <= l + grip) drag = Part.Start;
            else if (x >= r - grip && x <= r + 5) drag = Part.End;
            else if (!single && x > l && x < r && Mathf.Abs(e.localPosition.y - lane.contentRect.height / 2) <= 6)
                drag = Part.Body;
            else return;
            if (!single && a == b) drag = Part.Closed;
            pressX = e.position.x;
            start = a;
            end = b;
            timeline.Pause();
            Undo.IncrementCurrentGroup();
            undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Edit attack timing");
            lane.CapturePointer(e.pointerId);
            e.StopPropagation();
        }

        void Move(PointerMoveEvent e)
        {
            if (drag == Part.None || !lane.HasPointerCapture(e.pointerId)) return;
            float delta = (e.position.x - pressX) / (lane.contentRect.width * timeline.Zoom);
            if (drag == Part.Closed && delta != 0) drag = delta < 0 ? Part.Start : Part.End;
            var data = timeline.Data;
            data.UpdateIfRequiredOrScript();
            var p = data.FindProperty(path);
            if (drag == Part.Body)
            {
                if (delta > -start && delta < 1 - end) delta = timeline.Snap(delta);
                delta = Mathf.Clamp(delta, -start, 1 - end);
                p.FindPropertyRelative("start").floatValue = start + delta;
                p.FindPropertyRelative("end").floatValue = end + delta;
            }
            else if (drag == Part.Start)
                p.FindPropertyRelative("start").floatValue = delta == 0 ? start :
                    Mathf.Clamp(timeline.Snap(start + delta), 0, end);
            else if (drag == Part.End)
                (single ? p : p.FindPropertyRelative("end")).floatValue = delta == 0 ? end :
                    Mathf.Clamp(timeline.Snap(end + delta), start, 1);
            timeline.Apply();
            e.StopPropagation();
        }

        void Finish(int pointer)
        {
            if (drag == Part.None) return;
            drag = Part.None;
            Undo.CollapseUndoOperations(undo);
            lane.ReleasePointer(pointer);
        }
    }
}

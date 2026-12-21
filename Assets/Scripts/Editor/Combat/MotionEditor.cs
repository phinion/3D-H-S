using System;
using System.Linq;
using Attack;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace CombatAuthoring
{
    internal static class MotionEditor
    {
        // Dive is selected by the impact transition in Setup. Other phases can be changed freely.
        static readonly Type[] Types = { typeof(RootMotion), typeof(SuspendMotion), typeof(LaunchMotion), typeof(StationaryMotion), typeof(DashMotion), typeof(DiveMotion) };
        static readonly string[] Labels = { "Root motion", "Suspend", "Launch", "Stationary", "Dash", "Dive" };

        static int Index(SerializedProperty p) => Math.Max(0, Array.IndexOf(Types, p.managedReferenceValue?.GetType()));

        public static void Draw(SerializedProperty phase)
        {
            var p = phase.FindPropertyRelative("motion");
            int index = Index(p);
            if (Types[index] == typeof(DiveMotion)) EditorGUILayout.LabelField("Motion", "Dive");
            else
            {
                int next = EditorGUILayout.Popup("Motion", index, Labels.Take(Types.Length - 1).ToArray());
                if (next != index) p.managedReferenceValue = Activator.CreateInstance(Types[next]);
            }
            foreach (var path in Children(p)) EditorGUILayout.PropertyField(p.serializedObject.FindProperty(path));
        }

        static System.Collections.Generic.IEnumerable<string> Children(SerializedProperty p)
        {
            var it = p.Copy();
            int depth = it.depth;
            if (!it.NextVisible(true)) yield break;
            while (it.depth == depth + 1)
            {
                yield return it.propertyPath;
                if (!it.NextVisible(false)) break;
            }
        }

        public static void Build(VisualElement parent, SerializedProperty phase)
        {
            var data = phase.serializedObject;
            string path = phase.propertyPath + ".motion";
            var p = data.FindProperty(path);
            int index = Index(p);
            var options = Labels.Take(Types[index] == typeof(DiveMotion) ? Types.Length : Types.Length - 1).ToList();
            var popup = new DropdownField("Motion", options, index) { name = "phase-motion" };
            popup.SetEnabled(Types[index] != typeof(DiveMotion));
            parent.Add(popup);
            var settings = new VisualElement();
            parent.Add(settings);
            void Refresh()
            {
                settings.Unbind();
                settings.Clear();
                foreach (string child in Children(data.FindProperty(path)))
                    settings.Add(new PropertyField { bindingPath = child });
                settings.Bind(data);
            }
            popup.RegisterValueChangedCallback(_ =>
            {
                data.UpdateIfRequiredOrScript();
                data.FindProperty(path).managedReferenceValue = Activator.CreateInstance(Types[popup.index]);
                data.ApplyModifiedProperties();
                Refresh();
            });
            Refresh();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Attack;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace CombatAuthoring
{
    internal sealed class AttackBrowser
    {
        readonly ListView list;
        readonly Label count, empty;
        readonly ToolbarSearchField search;
        readonly Action<AttackSO> select;
        readonly List<AttackSO> results = new List<AttackSO>();
        AttackSO[] library = Array.Empty<AttackSO>();
        AttackSO current;

        public AttackBrowser(VisualElement root, string filter, Action<AttackSO> select)
        {
            this.select = select;
            count = root.Q<Label>("count");
            empty = root.Q<Label>("empty");
            search = root.Q<ToolbarSearchField>("search");
            search.SetValueWithoutNotify(filter);
            search.RegisterValueChangedCallback(_ => Filter());
            list = root.Q<ListView>("attacks");
            list.makeItem = MakeRow;
            list.bindItem = BindRow;
            list.itemsSource = results;
            list.selectionChanged += items =>
            {
                if (items.FirstOrDefault() is AttackSO attack && attack && attack != current)
                {
                    current = attack;
                    select(attack);
                }
            };
            root.RegisterCallback<KeyDownEvent>(e =>
            {
                if (!e.actionKey || e.keyCode != UnityEngine.KeyCode.F) return;
                search.Focus();
                e.StopPropagation();
            }, TrickleDown.TrickleDown);
        }

        public static string Title(AttackSO attack) => string.IsNullOrWhiteSpace(attack.Name) ? attack.name : attack.Name;

        public void Refresh(AttackSO preferred, bool clearFilter)
        {
            library = AssetDatabase.FindAssets("t:AttackSO")
                .Select(g => AssetDatabase.LoadAssetAtPath<AttackSO>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(a => a).OrderBy(Title, StringComparer.OrdinalIgnoreCase).ThenBy(a => a.name).ToArray();
            current = preferred && library.Contains(preferred) ? preferred : library.FirstOrDefault();
            if (clearFilter) search.SetValueWithoutNotify("");
            Filter();
            select(current);
        }

        public void UpdateTitles()
        {
            library = library.Where(a => a).OrderBy(Title, StringComparer.OrdinalIgnoreCase).ThenBy(a => a.name).ToArray();
            Filter();
        }

        void Filter()
        {
            string query = search.value?.Trim() ?? "";
            results.Clear();
            foreach (var a in library)
                if (a && $"{Title(a)} {a.name} {a.Anim}".IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    results.Add(a);

            count.text = results.Count == library.Length ? $"{library.Length}" : $"{results.Count} / {library.Length}";
            empty.text = library.Length == 0 ? "No attacks yet. Choose New to create one." : "No matching attacks.";
            empty.style.display = results.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            list.style.display = results.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            list.SetSelectionWithoutNotify(Array.Empty<int>());
            list.RefreshItems();
            int index = results.IndexOf(current);
            if (index < 0) return;
            list.SetSelectionWithoutNotify(new[] { index });
            list.ScrollToItem(index);
        }

        static VisualElement MakeRow()
        {
            var row = new VisualElement();
            row.AddToClassList("attack-row");
            row.Add(new Label());
            var file = new Label();
            file.AddToClassList("subtle");
            row.Add(file);
            return row;
        }

        void BindRow(VisualElement row, int index)
        {
            var a = results[index];
            if (!a) return;
            ((Label)row[0]).text = Title(a);
            ((Label)row[1]).text = a.name;
            row.tooltip = AssetDatabase.GetAssetPath(a);
        }
    }
}

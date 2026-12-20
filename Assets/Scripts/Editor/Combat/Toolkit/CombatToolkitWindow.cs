using System.IO;
using Attack;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace CombatAuthoring
{
    public sealed class CombatToolkitWindow : EditorWindow
    {
        [SerializeField] AttackSO selected;
        [SerializeField] Animator rig;
        [SerializeField] string filter = "";
        AttackBrowser browser;
        CombatWorkspace workspace;
        ObjectField rigField;
        Button save;

        [MenuItem("Tools/Combat Editor (UI Toolkit)")]
        public static void Open()
        {
            var window = GetWindow<CombatToolkitWindow>("Combat Toolkit");
            if (Selection.activeObject is AttackSO attack) window.ShowAttack(attack);
            window.Show();
        }

        void OnEnable()
        {
            minSize = new Vector2(1010, 620);
            Undo.undoRedoPerformed += Refresh;
            EditorApplication.playModeStateChanged += ModeChanged;
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= Refresh;
            EditorApplication.playModeStateChanged -= ModeChanged;
            workspace?.Dispose();
            workspace = null;
            browser = null;
        }

        public void CreateGUI()
        {
            workspace?.Dispose();
            workspace = null;
            browser = null;
            rootVisualElement.Clear();
            var script = AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this));
            var path = Path.GetDirectoryName(script)?.Replace('\\', '/') + "/CombatToolkit.uxml";
            var layout = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(path);
            if (!layout)
            {
                rootVisualElement.Add(new HelpBox("Missing editor layout at " + path, HelpBoxMessageType.Error));
                return;
            }
            layout.CloneTree(rootVisualElement);
            var root = rootVisualElement;
            root.Q("workspace").EnableInClassList("light-theme", !EditorGUIUtility.isProSkin);
            workspace = new CombatWorkspace(root, () => browser?.UpdateTitles());
            browser = new AttackBrowser(root.Q("workspace"), filter, SelectAttack);
            root.Q<ToolbarSearchField>("search").RegisterValueChangedCallback(e => filter = e.newValue);
            rigField = root.Q<ObjectField>("rig");
            rigField.objectType = typeof(Animator);
            rigField.RegisterValueChangedCallback(e =>
            {
                rig = e.newValue as Animator;
                workspace.Bind(selected, rig);
            });
            root.Q<Button>("refresh").clicked += Refresh;
            root.Q<Button>("create").clicked += () => Setup(null, true);
            root.Q<Button>("duplicate").clicked += () => Setup(selected, true);
            root.Q<Button>("setup").clicked += () => Setup(selected, false);
            root.Q<Button>("ping").clicked += () => EditorGUIUtility.PingObject(selected);
            root.Q<Button>("legacy").clicked += () =>
            {
                var original = GetWindow<CombatEditorWindow>("Combat Editor");
                workspace.OpenInOriginal(original);
                original.Focus();
            };
            save = root.Q<Button>("save");
            save.clicked += () =>
            {
                if (selected) AssetDatabase.SaveAssetIfDirty(selected);
                Refresh();
            };
            UpdateMode();
        }

        void Setup(AttackSO source, bool create)
        {
            workspace.Pause();
            ToolkitSetupWindow.Open(ShowAttack, rig, source, create, workspace.Audition,
                source ? workspace.PhaseIndex : 0);
        }

        void ShowAttack(AttackSO attack)
        {
            if (!this) return;
            selected = attack;
            filter = "";
            browser?.Refresh(attack, true);
        }

        void OnProjectChange() => Refresh();

        void Refresh()
        {
            if (browser == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!rig)
            {
                var player = FindAnyObjectByType<PlayerManager>();
                if (player) rig = player.anim ? player.anim : player.GetComponent<Animator>();
            }
            rigField.SetValueWithoutNotify(rig);
            browser.Refresh(selected, false);
        }

        void SelectAttack(AttackSO attack)
        {
            selected = attack;
            foreach (string name in new[] { "duplicate", "setup", "legacy", "ping", "save" })
                rootVisualElement.Q<Button>(name).SetEnabled(selected);
            workspace.Bind(selected, rig);
            UpdateSaveLabel();
        }

        void UpdateSaveLabel()
        {
            string label = selected && EditorUtility.IsDirty(selected) ? "Save attack *" : "Save attack";
            if (save.text != label) save.text = label;
        }

        void ModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) workspace?.Release();
            UpdateMode();
        }

        void UpdateMode()
        {
            if (workspace == null) return;
            bool editing = !EditorApplication.isPlayingOrWillChangePlaymode;
            rootVisualElement.Q("mode").style.display = editing ? DisplayStyle.None : DisplayStyle.Flex;
            rootVisualElement.Q("workspace").style.display = editing ? DisplayStyle.Flex : DisplayStyle.None;
            if (editing) Refresh();
        }

        void Update()
        {
            if (workspace == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            workspace.Tick();
            UpdateSaveLabel();
        }
    }
}

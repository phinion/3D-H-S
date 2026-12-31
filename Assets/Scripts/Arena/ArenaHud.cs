using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Health bars and a restart key for a test arena. It only reads the fighters in the scene; it changes nothing
// about them. Put it on any object.
public sealed class ArenaHud : MonoBehaviour
{
    [SerializeField, Tooltip("Keyboard key that restarts the scene. Select does the same on a gamepad.")]
    private Key resetKey = Key.R;
    [SerializeField, Min(0), Tooltip("Height above a fighter's feet where its bar is drawn.")]
    private float barHeight = 2.2f;
    [SerializeField] private Vector2 barSize = new Vector2(90, 8);
    [SerializeField] private Vector2 playerBarSize = new Vector2(320, 18);
    [SerializeField] private Color healthColor = new Color(0.85f, 0.2f, 0.2f);
    [SerializeField] private Color playerColor = new Color(0.3f, 0.8f, 0.35f);
    [SerializeField] private Color guardColor = new Color(0.35f, 0.6f, 0.95f);
    [SerializeField] private Color backColor = new Color(0, 0, 0, 0.6f);

    struct Fighter
    {
        public CharacterManager Character;
        public CharacterHealth Health;
    }

    readonly List<Fighter> enemies = new List<Fighter>();
    Fighter player;
    Camera view;
    GUIStyle label, banner;

    private void Start()
    {
        foreach (var character in FindObjectsByType<CharacterManager>(FindObjectsSortMode.None))
        {
            if (!character.TryGetComponent<CharacterHealth>(out var health)) continue;
            var fighter = new Fighter { Character = character, Health = health };
            if (character.Team == HurtboxType.Enemy) enemies.Add(fighter);
            else if (character.inputManager && character.inputManager.enabled) player = fighter;
        }
    }

    private void Update()
    {
        bool key = Keyboard.current != null && Keyboard.current[resetKey].wasPressedThisFrame;
        bool pad = Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame;
        if (key || pad) Restart();
    }

    public static void Restart()
    {
        Time.timeScale = 1f;
        var scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
        // Works for a scene that is not in the build list.
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path,
            new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(scene.buildIndex);
#endif
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        label ??= new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleLeft };
        banner ??= new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        if (!view) view = Camera.main;

        int standing = 0, total = 0;
        foreach (var enemy in enemies)
        {
            if (!enemy.Health || enemy.Health.Invincible) continue;
            total++;
            if (enemy.Health.Vitals.Defeated) continue;
            standing++;
            if (view) DrawOverhead(enemy);
        }

        float margin = 24, bottom = Screen.height - margin;
        if (player.Health)
        {
            var health = new Rect(margin, bottom - playerBarSize.y, playerBarSize.x, playerBarSize.y);
            Bar(health, player.Health.Vitals.Fraction, playerColor);
            var guard = new Rect(margin, health.y - 10, playerBarSize.x * 0.6f, 6);
            Bar(guard, player.Character.GuardMeter.Fraction, guardColor);
        }

        GUI.color = Color.white;
        GUI.Label(new Rect(margin, margin, 400, 24), $"Enemies {standing}/{total}     {resetKey} / Select: restart", label);
        bool lost = player.Health && player.Health.Vitals.Defeated;
        if (lost || (total > 0 && standing == 0))
            GUI.Label(new Rect(0, Screen.height * 0.3f, Screen.width, 50), lost ? "DEFEATED" : "ARENA CLEARED", banner);
    }

    void DrawOverhead(Fighter fighter)
    {
        var point = view.WorldToScreenPoint(fighter.Character.transform.position + Vector3.up * barHeight);
        if (point.z <= 0) return;
        var rect = new Rect(point.x - barSize.x * 0.5f, Screen.height - point.y - barSize.y, barSize.x, barSize.y);
        Bar(rect, fighter.Health.Vitals.Fraction, healthColor);
    }

    void Bar(Rect rect, float fraction, Color fill)
    {
        GUI.color = backColor;
        GUI.DrawTexture(new Rect(rect.x - 2, rect.y - 2, rect.width + 4, rect.height + 4), Texture2D.whiteTexture);
        GUI.color = fill;
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(fraction), rect.height), Texture2D.whiteTexture);
    }
}

using UnityEngine;

namespace Enemies
{
    // Readable attack phases without effects: amber windup, red damage window, blue recovery.
    // The colour follows EnemyAttackRunner.Stage, which comes from the attack's own damage window.
    public sealed class EnemyTelegraph : MonoBehaviour
    {
        [SerializeField] private EnemyController enemy;
        [SerializeField] private Renderer[] renderers = System.Array.Empty<Renderer>();

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int LegacyColor = Shader.PropertyToID("_Color");
        MaterialPropertyBlock block;
        Color shown = Color.clear;

        public static Color ColorFor(EnemyState state, AttackStage stage)
        {
            switch (state)
            {
                case EnemyState.Attack:
                    return stage switch
                    {
                        AttackStage.Windup => new Color(1f, 0.75f, 0.1f),
                        AttackStage.Active => new Color(1f, 0.1f, 0.1f),
                        _ => new Color(0.3f, 0.55f, 1f)
                    };
                case EnemyState.Recover: return new Color(0.3f, 0.55f, 1f);
                case EnemyState.Hurt: return Color.white;
                case EnemyState.Defeat: return new Color(0.2f, 0.2f, 0.2f);
                default: return new Color(0.7f, 0.7f, 0.7f);
            }
        }

        private void Update()
        {
            if (!enemy) return;
            var color = ColorFor(enemy.State, enemy.Stage);
            if (color == shown) return;
            shown = color;
            block ??= new MaterialPropertyBlock();
            foreach (var renderer in renderers)
            {
                if (!renderer) continue;
                renderer.GetPropertyBlock(block);
                block.SetColor(BaseColor, color);
                block.SetColor(LegacyColor, color);
                renderer.SetPropertyBlock(block);
            }
        }
    }
}

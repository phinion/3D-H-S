using UnityEngine;

namespace Enemies
{
    // Minimal readout for the demo arena: health bars and the reset hint.
    public sealed class EncounterHud : MonoBehaviour
    {
        [SerializeField] private EncounterController encounter;

        private void OnGUI()
        {
            if (!encounter) return;
            float y = 10;
            var player = encounter.Player;
            if (player && player.Health) Bar("Player", player.Health.Vitals, ref y, player.IsDefeated ? "DEFEATED" : null);
            foreach (var target in encounter.Targets)
            {
                if (!target) continue;
                var enemy = target.GetComponent<EnemyController>();
                string note = target.IsDefeated ? "DEFEATED" : enemy ? $"{enemy.State} {enemy.Stage}" : null;
                Bar(target.name, target.Vitals, ref y, note);
            }
            GUI.Label(new Rect(10, y, 360, 22), "R: reset fight   F2: release cursor");
        }

        static void Bar(string label, Attack.Vitals vitals, ref float y, string note)
        {
            GUI.Label(new Rect(10, y, 200, 20), $"{label} {(vitals.Unlimited ? "(practice)" : $"{vitals.Remaining}/{vitals.Max}")} {note}");
            if (!vitals.Unlimited) GUI.HorizontalScrollbar(new Rect(10, y + 18, 200, 12), 0, vitals.Fraction, 0, 1);
            y += 36;
        }
    }
}

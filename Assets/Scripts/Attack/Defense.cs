using UnityEngine;

namespace Attack
{
    // What a defender is doing at the moment a hit arrives. Built by the character, read by the resolver.
    public readonly struct DefenseState
    {
        public readonly bool Invulnerable;
        // Inside the tight part of a dodge. Only meaningful while Invulnerable.
        public readonly bool PerfectWindow;

        public DefenseState(bool invulnerable, bool perfectWindow)
        {
            Invulnerable = invulnerable;
            PerfectWindow = perfectWindow;
        }

        public static DefenseState None => default;
    }

    public interface IDefender
    {
        DefenseState Defense { get; }
        GuardState Guard => GuardState.None;
    }

    // Normalized time through a dodge, so authored windows work for any dodge length.
    public static class DodgeTimeline
    {
        public static float Progress(float elapsed, float duration) =>
            duration <= 0 ? 1f : Mathf.Clamp01(elapsed / duration);

        public static DefenseState At(float elapsed, float duration, AttackWindow invulnerable, AttackWindow perfect)
        {
            if (duration <= 0 || elapsed >= duration) return DefenseState.None;
            float progress = Progress(elapsed, duration);
            bool safe = invulnerable.Contains(progress);
            return new DefenseState(safe, safe && perfect.Contains(progress));
        }
    }

    // Turns a defender's state and an attack's properties into an outcome. No scene objects, so every rule is testable.
    public static class DefenseResolver
    {
        public static HitOutcome Resolve(DefenseState defense, DefenseBypass bypass)
        {
            if (defense.Invulnerable && (bypass & DefenseBypass.Invulnerability) == 0)
                return defense.PerfectWindow ? HitOutcome.PerfectEvade : HitOutcome.Evaded;
            return HitOutcome.Hit;
        }

        public static bool Avoided(HitOutcome outcome) =>
            outcome == HitOutcome.Evaded || outcome == HitOutcome.PerfectEvade;
    }
}

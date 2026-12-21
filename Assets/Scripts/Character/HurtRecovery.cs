namespace Enemies
{
    // Where a staggered character goes once the hit reaction lets go of its body. Pure, so the rule is testable.
    public enum HurtExit { Stay, Idle, Move, Fall }

    public static class HurtRecovery
    {
        // Long enough for the reaction clip to show the hit before the character is let go.
        public const float MinimumSeconds = 0.25f;

        // A held stick resumes walking at once, so recovering never feels like waiting for permission.
        public static HurtExit Decide(bool bodyDisabled, float elapsed, bool grounded, bool moveHeld)
        {
            if (bodyDisabled || elapsed < MinimumSeconds) return HurtExit.Stay;
            if (!grounded) return HurtExit.Fall;
            return moveHeld ? HurtExit.Move : HurtExit.Idle;
        }
    }
}

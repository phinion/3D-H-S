namespace Attack
{
    // What a hit turned into once the defender had a say. Every outcome has its own cue, so the player can
    // tell why a swing landed, missed or was stopped.
    public enum HitOutcome
    {
        Hit,
        // Missed because the defender was invulnerable, for example mid-dodge.
        Evaded,
        // Evaded inside the tight part of a dodge. Opens a counter window.
        PerfectEvade,
        Blocked,
        // The guard ran out. The defender is staggered and the hit does not land in full.
        GuardBroken,
        // Blocked right as guard went up. The attacker is staggered and a counter window opens.
        Parried
    }
}

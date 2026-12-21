namespace Attack
{
    // Anything that can be hurt and defeated. Players and enemies share it so health readouts, resets and
    // tests need no knowledge of which kind they hold.
    public interface IDamageable
    {
        Vitals Vitals { get; }
        event System.Action Defeated;
    }
}

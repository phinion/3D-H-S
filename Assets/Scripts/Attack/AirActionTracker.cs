// Per player. Landing restores both resources, takeoff opens a fresh attack chain only.
public sealed class AirActionTracker
{
    public bool CanDoubleJump { get; private set; } = true;
    public bool CanAirCombo { get; private set; } = true;

    public void Land() => CanDoubleJump = CanAirCombo = true;
    public void TakeOff() => CanAirCombo = true;
    public void StartAirCombo() => CanAirCombo = false;

    public bool TryDoubleJump()
    {
        if (!CanDoubleJump) return false;
        CanDoubleJump = false;
        return true;
    }
}

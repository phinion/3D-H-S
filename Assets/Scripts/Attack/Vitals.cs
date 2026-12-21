using UnityEngine;

namespace Attack
{
    // Health arithmetic shared by every combatant. A maximum of zero is an unlimited practice target.
    public sealed class Vitals
    {
        public int Max { get; }
        public int Taken { get; private set; }
        public bool Unlimited => Max <= 0;
        public bool Defeated => !Unlimited && Taken >= Max;
        public int Remaining => Unlimited ? 0 : Max - Taken;
        public float Fraction => Unlimited ? 1f : Mathf.Clamp01(Remaining / (float)Max);

        public Vitals(int max) => Max = Mathf.Max(0, max);

        // Returns true only for the hit that defeats the combatant.
        public bool Take(int damage)
        {
            if (Defeated) return false;
            Taken += Mathf.Max(0, damage);
            return Defeated;
        }

        public void Reset() => Taken = 0;
    }
}

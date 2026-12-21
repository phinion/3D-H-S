using Attack;
using UnityEngine;

// Receives hits for the player. It never inspects the current action, so a dodge gives no invulnerability.
public class CharacterHealth : MonoBehaviour, IHurtResponder, IDamageable
{
    [SerializeField, Min(1)] private int maxHealth = 100;

    Vitals vitals;
    public Vitals Vitals => vitals ??= new Vitals(maxHealth);
    public event System.Action Defeated;

    private void Awake()
    {
        foreach (var box in GetComponentsInChildren<Hurtbox>(true)) box.HurtResponder = this;
    }

    public bool CheckHit(HitData hit) => isActiveAndEnabled && !Vitals.Defeated;

    public void Response(HitData hit)
    {
        if (Vitals.Take(hit.damage)) Defeated?.Invoke();
    }

    public void ResetHealth() => Vitals.Reset();
}

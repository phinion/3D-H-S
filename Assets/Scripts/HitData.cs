using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HitData
{
    public int damage;
    public Transform attacker;
    public Attack.HitReaction reaction;
    public Vector3 DirectionFrom(Vector3 target)
    {
        var delta = attacker ? target - attacker.position : -hitNormal;
        delta.y = 0;
        if (delta.sqrMagnitude < 0.0001f && attacker) delta = Vector3.ProjectOnPlane(attacker.forward, Vector3.up);
        return delta.normalized;
    }
    public Vector3 hitPoint;
    public Vector3 hitNormal;
    public IHurtbox hurtbox;
    public IHitDetector hitDetector;

    public bool Validate()
    {
        if (hurtbox != null)
            if (hurtbox.CheckHit(this))
                if (hurtbox.HurtResponder == null || hurtbox.HurtResponder.CheckHit(this))
                    if (hitDetector.HitResponder == null || hitDetector.HitResponder.CheckHit(this))
                        return true;

        return false;
    }
}

public enum HurtboxType
{
    Player = 1 << 0,
    Enemy = 1 << 1,
    Ally = 1 << 2
}
[System.Flags]
public enum HurtboxMask
{
    None    = 0,          //0000b
    Player  = 1 << 0,     //0001b
    Enemy   = 1 << 1,     //0010b
    Ally =   1 << 2       //0100b
}

public interface IHitResponder
{
    Transform Attacker { get; }
    int Damage { get; }
    public bool CheckHit(HitData _data);

    public void Response(HitData _data);
}

public interface IHitDetector
{
    public IHitResponder HitResponder { get; set; }
    public void CheckHit();
}

public interface IHurtResponder
{
    public bool CheckHit(HitData _data);

    public void Response(HitData _data);
}

public interface ICombatTarget : IHurtResponder
{
    bool Juggled { get; }
    void Pause(float seconds);
}

public interface IHurtbox
{
    public bool Active { get; }
    public GameObject Owner { get; }
    public Transform Transform { get; }
    public HurtboxType Type { get; }
    public IHurtResponder HurtResponder { get; set; }

    public bool CheckHit(HitData _hitData);
}

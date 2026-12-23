using System;
using System.Collections.Generic;
using Moves;
using UnityEngine;

namespace Enemies
{
    // One thing an enemy may decide to do: which buttons it presses, from how far away and how often.
    // The buttons go through the character's own moves, so an enemy can use anything the player can.
    [Serializable]
    public sealed class EnemyAction
    {
        public enum Stick { Neutral, Forward, Back }

        public string name = "Light";

        [Header("Buttons")]
        public AttackType button;
        [Tooltip("Held while pressing, relative to where the character faces. Back and heavy is the launcher.")]
        public Stick stick;
        [Tooltip("Press as if running, which picks the dash attacks.")]
        public bool running;
        [Min(1), Tooltip("Fewest presses in a row.")] public int minHits = 1;
        [Min(1), Tooltip("Most presses in a row.")] public int maxHits = 1;

        [Header("When")]
        [Min(0), Tooltip("Not chosen when the target is closer than this. It also backs off to here during the windup.")] public float minRange;
        [Min(0.5f), Tooltip("It walks up until the target is this close, then attacks.")] public float maxRange = 1.6f;
        [Min(0), Tooltip("Chance compared with the other actions. Zero turns it off.")] public float weight = 1f;
        [Min(0), Tooltip("Seconds before it can be used again.")] public float cooldown;
        [Min(0), Tooltip("Seconds it stands still with a warning flash before attacking.")] public float windup;

        public Vector2 Direction => stick switch
        {
            Stick.Forward => Vector2.up,
            Stick.Back => Vector2.down,
            _ => Vector2.zero
        };
    }

    // Picks the next action by weight and remembers cooldowns. The caller supplies time and the dice roll,
    // so the choice can be tested.
    public sealed class ActionPlanner
    {
        readonly IReadOnlyList<EnemyAction> actions;
        readonly float[] readyAt;

        public ActionPlanner(IReadOnlyList<EnemyAction> actions)
        {
            this.actions = actions;
            readyAt = new float[actions.Count];
            for (int i = 0; i < readyAt.Length; i++) readyAt[i] = float.NegativeInfinity;
        }

        bool Available(int i, float distance, float now) =>
            actions[i].weight > 0 && distance >= actions[i].minRange && now >= readyAt[i];

        // roll is 0 to 1. Null when nothing is ready or everything needs more room.
        public EnemyAction Pick(float distance, float now, float roll)
        {
            float total = 0;
            for (int i = 0; i < actions.Count; i++)
                if (Available(i, distance, now)) total += actions[i].weight;
            float left = Mathf.Clamp01(roll) * total;
            EnemyAction last = null;
            for (int i = 0; i < actions.Count; i++)
            {
                if (!Available(i, distance, now)) continue;
                last = actions[i];
                left -= last.weight;
                if (left < 0) return last;
            }
            return last;
        }

        public void Used(EnemyAction action, float now)
        {
            for (int i = 0; i < actions.Count; i++)
                if (ReferenceEquals(actions[i], action)) readyAt[i] = now + action.cooldown;
        }
    }
}

using UnityEngine;
using UnityEngine.InputSystem;

namespace Enemies
{
    // Owns the fight's reset. Practice dummies stay in the list and are restored like any other target.
    public sealed class EncounterController : MonoBehaviour
    {
        [SerializeField] private PlayerManager player;
        [SerializeField] private EnemyDummy[] targets = System.Array.Empty<EnemyDummy>();
        [SerializeField] private Key resetKey = Key.R;
        [SerializeField, Min(0), Tooltip("Reset this long after the player is defeated. Zero waits for the key.")]
        private float autoResetSeconds = 3f;

        Spot playerStart;
        Spot[] targetStarts;
        float defeatedAt = -1;

        public PlayerManager Player => player;
        public EnemyDummy[] Targets => targets;

        private void Start()
        {
            if (player) playerStart = new Spot(player.transform.position, player.transform.rotation);
            targetStarts = new Spot[targets.Length];
            for (int i = 0; i < targets.Length; i++)
                if (targets[i]) targetStarts[i] = new Spot(targets[i].transform.position, targets[i].transform.rotation);
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current[resetKey].wasPressedThisFrame) ResetFight();
            if (!player || !player.IsDefeated || autoResetSeconds <= 0)
            {
                defeatedAt = -1;
                return;
            }
            if (defeatedAt < 0) defeatedAt = Time.time;
            else if (Time.time - defeatedAt >= autoResetSeconds) ResetFight();
        }

        public void ResetFight()
        {
            defeatedAt = -1;
            for (int i = 0; i < targets.Length; i++)
            {
                if (!targets[i]) continue;
                targets[i].transform.SetPositionAndRotation(targetStarts[i].position, targetStarts[i].rotation);
                targets[i].ResetTarget();
            }
            if (!player) return;
            player.transform.SetPositionAndRotation(playerStart.position, playerStart.rotation);
            if (player.playerLocamotion.rb) player.playerLocamotion.rb.linearVelocity = Vector3.zero;
            player.ResetPlayer();
            Physics.SyncTransforms();
        }

        readonly struct Spot
        {
            public readonly Vector3 position;
            public readonly Quaternion rotation;
            public Spot(Vector3 position, Quaternion rotation)
            {
                this.position = position;
                this.rotation = rotation;
            }
        }
    }
}

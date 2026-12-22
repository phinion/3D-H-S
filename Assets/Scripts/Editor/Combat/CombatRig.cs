using UnityEngine;

namespace CombatAuthoring
{
    // The only place that needs to know how the game arranges the player and Animator.
    internal static class CombatRig
    {
        public static Animator FindDefault()
        {
            // Enemies are characters too. The editor previews the one a person plays.
            CharacterManager player = null;
            foreach (var candidate in Object.FindObjectsByType<CharacterManager>(FindObjectsSortMode.None))
                if (!candidate.GetComponent<AiInput>()) { player = candidate; break; }
            if (!player) return null;
            return player.anim ? player.anim : player.GetComponent<Animator>();
        }

        public static MovesManager MovesFor(Animator source)
        {
            var owner = source ? source.GetComponentInParent<CharacterManager>() : null;
            return owner ? owner.movesManager : null;
        }

        public static Animator Clone(Animator source, GameObject holder, out Transform root, out Hitbox weapon)
        {
            // The player's scale lives above the Animator. Preserve that hierarchy for the blade.
            var owner = source.GetComponentInParent<CharacterManager>();
            bool useOwner = owner && owner.anim == source;
            var model = Object.Instantiate(useOwner ? owner.gameObject : source.gameObject, holder.transform, false);
            root = model.transform;
            root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var script in model.GetComponentsInChildren<MonoBehaviour>(true))
                if (script) script.enabled = false;
            foreach (var body in model.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            weapon = model.GetComponentInChildren<Hitbox>(true);
            var animator = useOwner ? model.GetComponent<CharacterManager>().anim : model.GetComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.fireEvents = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            model.SetActive(true);
            return animator;
        }
    }
}

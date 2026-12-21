using UnityEngine;

namespace Attack
{
    // Allocate once per player. No instantiated prefabs or per-hit material copies.
    internal sealed class CombatEffects
    {
        readonly Material material;
        readonly TrailRenderer trail;
        readonly ParticleSystem sparks;
        readonly LineRenderer ring;
        readonly Hitbox blade;
        Vector3 origin;
        float ringTime;
        Color accent;

        public CombatEffects(Transform player, Hitbox blade)
        {
            this.blade = blade;
            var shader = Resources.Load<Shader>("CombatAccent");
            if (!shader) return;
            material = new Material(shader);
            T Make<T>(string name) where T : Component
            {
                var obj = new GameObject(name);
                obj.transform.SetParent(player, false);
                return obj.AddComponent<T>();
            }

            trail = Make<TrailRenderer>("Blade trail");
            trail.sharedMaterial = material;
            trail.emitting = false;
            trail.minVertexDistance = 0.025f;
            trail.startWidth = 0.32f;
            trail.endWidth = 0;
            trail.numCapVertices = 3;

            sparks = Make<ParticleSystem>("Hit sparks");
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 96;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1.2f;
            var emission = sparks.emission;
            emission.enabled = false;
            var shape = sparks.shape;
            shape.enabled = false;
            var renderer = sparks.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.035f;
            renderer.lengthScale = 1.8f;

            ring = Make<LineRenderer>("Ground contact");
            ring.sharedMaterial = material;
            ring.enabled = false;
            ring.loop = true;
            ring.positionCount = 48;
            ring.useWorldSpace = true;
        }

        public void Trail(FeedbackSettings settings, bool active)
        {
            if (!trail) return;
            if (!active || settings == null || settings.trailTime <= 0)
            {
                trail.emitting = false;
                return;
            }
            trail.transform.position = blade.Tip;
            if (trail.emitting) return;
            trail.Clear();
            trail.time = settings.trailTime;
            trail.startColor = settings.accent;
            trail.endColor = Color.clear;
            trail.emitting = true;
        }

        public void Burst(Vector3 point, FeedbackSettings settings)
        {
            if (!sparks || settings.sparks <= 0) return;
            for (int i = 0; i < settings.sparks; i++)
            {
                float angle = i * 2.4f;
                Vector3 direction = new Vector3(Mathf.Cos(angle), 0.3f + i % 4 * 0.45f, Mathf.Sin(angle));
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = point, velocity = direction * (2 + i % 3),
                    startLifetime = 0.09f + 0.025f * (i % 4), startSize = 0.035f,
                    startColor = i % 2 == 0 ? settings.accent : new Color(1, 0.65f, 0.3f)
                }, 1);
            }
        }

        public void Impact(Vector3 point, Color color)
        {
            if (!ring) return;
            accent = color;
            origin = point + Vector3.up * 0.035f;
            ringTime = 0;
            ring.enabled = true;
        }

        public void Tick()
        {
            if (!ring || !ring.enabled) return;
            ringTime = Mathf.Min(1, ringTime + Time.deltaTime / 0.23f);
            ring.widthMultiplier = 0.12f * (1 - ringTime);
            ring.startColor = ring.endColor = Color.Lerp(accent, Color.clear, ringTime);
            float radius = 1.6f * (1 - Mathf.Pow(1 - ringTime, 3));
            for (int i = 0; i < ring.positionCount; i++)
            {
                float a = i * Mathf.PI * 2 / ring.positionCount;
                ring.SetPosition(i, origin + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius);
            }
            if (ringTime >= 1) ring.enabled = false;
        }

        public void Dispose()
        {
            if (material) Object.Destroy(material);
        }
    }
}

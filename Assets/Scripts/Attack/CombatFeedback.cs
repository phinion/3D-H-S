using UnityEngine;

namespace Attack
{
    [DefaultExecutionOrder(10000)]
    public sealed class CombatFeedback : MonoBehaviour
    {
        FeedbackSettings settings;
        AudioSource sound;
        AudioClip swish, strike, ground;
        Transform cameraRig;
        Vector3 kick, applied;
        float shakeTime;
        bool swung;
        CombatEffects effects;

        void Awake()
        {
            effects = new CombatEffects(transform, GetComponent<CharacterManager>().hitbox);
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0.55f;
            swish = Synthesize("Blade", 0.14f, 420, 0.15f);
            strike = Synthesize("Contact", 0.10f, 1700, 0.48f);
            ground = Synthesize("Impact", 0.23f, 115, 0.85f);
        }

        // Short original placeholders keep feedback audible until authored clips are assigned.
        static AudioClip Synthesize(string label, float length, float pitch, float tone)
        {
            const int rate = 24000;
            var samples = new float[Mathf.CeilToInt(length * rate)];
            var random = new System.Random(52);
            float phase = 0, noise = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / samples.Length;
                phase += 2 * Mathf.PI * pitch * (1 - 0.7f * t) / rate;
                noise = Mathf.Lerp(noise, (float)random.NextDouble() * 2 - 1, tone);
                float envelope = Mathf.Min(1, t * (label == "Blade" ? 4 : 70)) * (1 - t) * (1 - t);
                samples[i] = envelope * Mathf.Lerp(noise, Mathf.Sin(phase), tone);
            }
            var clip = AudioClip.Create(label, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public void Begin(FeedbackSettings next)
        {
            EndSwing();
            settings = next;
            swung = false;
        }

        public void EndSwing() => effects?.Trail(settings, false);

        public void Swing()
        {
            effects.Trail(settings, true);
            if (swung || settings == null) return;
            swung = true;
            sound.PlayOneShot(settings.swing ? settings.swing : swish, settings.volume);
        }

        public void Hit(Vector3 point)
        {
            if (settings == null) return;
            effects.Burst(point, settings);
            sound.PlayOneShot(settings.hit ? settings.hit : strike, settings.volume);
            Kick(settings.cameraKick);
        }

        public void Impact(Vector3 point)
        {
            if (settings == null) return;
            effects.Impact(point, settings.accent);
            sound.PlayOneShot(settings.impact ? settings.impact : ground, settings.volume);
            Kick(settings.cameraKick * 1.4f);
        }

        void Kick(float amount)
        {
            if (amount <= 0 || !Camera.main) return;
            cameraRig = Camera.main.transform;
            kick = (cameraRig.up - cameraRig.forward * 0.4f) * amount;
            shakeTime = 0.115f;
        }

        void LateUpdate()
        {
            effects.Tick();
            if (!cameraRig || shakeTime <= 0) return;
            applied = kick * (shakeTime / 0.115f * Mathf.Cos((0.115f - shakeTime) * 120));
            cameraRig.position += applied;
            shakeTime -= Time.unscaledDeltaTime;
        }

        // Remove only this frame's offset before Cinemachine computes the next pose.
        void Update() => RemoveKick();

        void RemoveKick()
        {
            if (cameraRig) cameraRig.position -= applied;
            applied = Vector3.zero;
        }

        void OnDisable()
        {
            RemoveKick();
            EndSwing();
            shakeTime = 0;
        }

        void OnDestroy()
        {
            effects?.Dispose();
            Destroy(swish);
            Destroy(strike);
            Destroy(ground);
        }
    }
}

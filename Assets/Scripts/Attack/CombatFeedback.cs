using UnityEngine;

namespace Attack
{
    [DefaultExecutionOrder(10000)]
    public sealed class CombatFeedback : MonoBehaviour
    {
        FeedbackSettings settings;
        AudioSource sound;
        AudioClip swish, strike, ground, evade, perfect, block, broken, parry, warning;
        string label;
        Color labelColor;
        float labelUntil, labelLength;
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
            evade = Synthesize("Blade", 0.16f, 760, 0.2f);
            perfect = Synthesize("Contact", 0.3f, 2300, 0.92f);
            block = Synthesize("Contact", 0.12f, 760, 0.35f);
            broken = Synthesize("Impact", 0.4f, 78, 0.9f);
            parry = Synthesize("Contact", 0.24f, 2900, 0.96f);
            warning = Synthesize("Contact", 0.3f, 980, 0.9f);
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

        // Each way a hit can end sounds, looks and reads differently, so the player knows what just happened.
        public void Outcome(HitOutcome outcome, Vector3 point, bool announce)
        {
            var (clip, color, text, kickAmount) = outcome switch
            {
                HitOutcome.Evaded => (evade, new Color(0.7f, 0.85f, 1f), "EVADED", 0f),
                HitOutcome.PerfectEvade => (perfect, new Color(1f, 0.85f, 0.25f), "PERFECT DODGE", 0.05f),
                HitOutcome.Blocked => (block, new Color(0.55f, 0.65f, 0.8f), "BLOCKED", 0.03f),
                HitOutcome.GuardBroken => (broken, new Color(1f, 0.3f, 0.25f), "GUARD BROKEN", 0.12f),
                HitOutcome.Parried => (parry, new Color(1f, 0.95f, 0.6f), "PARRY", 0.07f),
                _ => (null, Color.white, null, 0f)
            };
            if (!clip) return;
            effects.Impact(point, color);
            sound.PlayOneShot(clip, 0.9f);
            Kick(kickAmount);
            if (announce) Announce(text, color, 0.7f);
        }

        // Says that a big attack is about to come from here.
        public void Warn(Vector3 point)
        {
            effects.Impact(point, new Color(1f, 0.2f, 0.12f));
            sound.PlayOneShot(warning, 0.8f);
        }

        // Keeps the opening on screen for as long as it lasts.
        public void Counter(float seconds, bool announce)
        {
            if (announce) Announce("COUNTER!", new Color(1f, 0.85f, 0.25f), seconds);
        }

        void Announce(string text, Color color, float seconds)
        {
            label = text;
            labelColor = color;
            labelLength = seconds;
            labelUntil = Time.unscaledTime + seconds;
        }

        void OnGUI()
        {
            if (string.IsNullOrEmpty(label) || Time.unscaledTime >= labelUntil) return;
            float left = (labelUntil - Time.unscaledTime) / Mathf.Max(0.01f, labelLength);
            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(Screen.height * 0.045f),
                fontStyle = FontStyle.Bold
            };
            labelColor.a = Mathf.Clamp01(left * 3f);
            style.normal.textColor = labelColor;
            GUI.Label(new Rect(0, Screen.height * 0.18f, Screen.width, Screen.height * 0.08f), label, style);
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
            Destroy(evade);
            Destroy(perfect);
            Destroy(block);
            Destroy(broken);
            Destroy(parry);
            Destroy(warning);
        }
    }
}

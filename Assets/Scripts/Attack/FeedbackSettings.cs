using System;
using UnityEngine;

namespace Attack
{
    [Serializable]
    public sealed class FeedbackSettings
    {
        [Range(0, 0.12f)] public float hitStop = 0.045f;
        [Range(0, 0.2f)] public float cameraKick = 0.045f;
        [Range(0, 1)] public float volume = 0.24f;
        [Range(0, 0.3f)] public float trailTime = 0.09f;
        [Range(0, 30)] public int sparks = 8;
        public Color accent = new Color(0.42f, 0.95f, 0.85f);
        public AudioClip swing, hit, impact;
    }
}

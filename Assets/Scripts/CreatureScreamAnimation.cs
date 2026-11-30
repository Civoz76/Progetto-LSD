using UnityEngine;

namespace ProjectLSD
{
    public sealed class CreatureScreamAnimation : ScriptableObject
    {
        [Min(1)] public float framesPerSecond = 12;
        public Texture2D[] sightFrames;
        public Texture2D[] hearingFrames;
        public Texture2D[] smellFrames;

        public int FrameCount => Mathf.Min(sightFrames.Length, Mathf.Min(hearingFrames.Length, smellFrames.Length));
    }
}

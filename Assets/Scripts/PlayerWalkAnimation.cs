using UnityEngine;

namespace ProjectLSD
{
    [DisallowMultipleComponent]
    public sealed class PlayerWalkAnimation : MonoBehaviour
    {
        [SerializeField] PlayerController player;
        [SerializeField] Renderer visual;
        [SerializeField, Min(1)] float framesPerSecond = 8;
        [SerializeField] int[] footstepFrames = { 2, 6 };
        [SerializeField] Texture2D[] sightFrames;
        [SerializeField] Texture2D[] hearingFrames;
        [SerializeField] Texture2D[] smellFrames;

        static readonly int LightTexture = Shader.PropertyToID("_LightTex");
        static readonly int SoundTexture = Shader.PropertyToID("_SoundTex");
        static readonly int ScentTexture = Shader.PropertyToID("_ScentTex");
        MaterialPropertyBlock walkProperties;
        float walkTime;
        int displayedFrame = -1;
        bool hasFrames;

        void Awake()
        {
            walkProperties = new MaterialPropertyBlock();
            hasFrames = sightFrames.Length > 0 && hearingFrames.Length > 0 && smellFrames.Length > 0;
            if (hasFrames) ApplyFrame(0);
        }

        void LateUpdate()
        {
            if (!hasFrames || !player.session || !player.session.Playing || !player.IsWalking) return;

            walkTime += Time.deltaTime;
            int frame = Mathf.FloorToInt(walkTime * framesPerSecond);
            if (frame == displayedFrame) return;

            int previous = displayedFrame;
            ApplyFrame(frame);
            int cycleLength = sightFrames.Length;
            foreach (int contact in footstepFrames)
            {
                if (contact < 0 || contact >= cycleLength || frame < contact) continue;
                int latestContact = frame - (frame - contact) % cycleLength;
                if (latestContact <= previous) continue;
                if (player.senses) player.senses.PlayerFootstep(player.transform.position);
                break;
            }
        }

        void ApplyFrame(int frame)
        {
            visual.GetPropertyBlock(walkProperties);
            displayedFrame = frame;
            walkProperties.SetTexture(LightTexture, sightFrames[frame % sightFrames.Length]);
            walkProperties.SetTexture(SoundTexture, hearingFrames[frame % hearingFrames.Length]);
            walkProperties.SetTexture(ScentTexture, smellFrames[frame % smellFrames.Length]);
            visual.SetPropertyBlock(walkProperties);
        }
    }
}

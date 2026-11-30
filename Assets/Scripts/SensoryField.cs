using UnityEngine;

namespace ProjectLSD
{
    public sealed class SensoryField : MonoBehaviour
    {
        public PlayerController player;
        public SessionController session;
        public AudioSource impacts;
        public AudioClip impactClip;
        public AudioSource footsteps;
        public AudioSource playerFootsteps;
        public AudioClip footstepClip;
        public AudioClip playerStepClip;
        [Range(0, 1)] public float playerStepVolume = .15f;
        [Range(0, .3f)] public float playerStepPitchVariation = .08f;
        [Range(0, .5f)] public float playerStepVolumeVariation = .1f;
        public AudioClip screamClip;
        [Range(0, 2)] public float screamVolume = 1.4f;
        Vector4 lastScream = new Vector4(0, 0, -100, 0);
        static readonly int ScreamMark = Shader.PropertyToID("_LastScream");
        static readonly int ScreamRipples = Shader.PropertyToID("_ScreamRipples");
        static readonly int ScreamRippleSettings = Shader.PropertyToID("_ScreamRippleSettings");
        static readonly int ActiveScreamRipples = Shader.PropertyToID("_ActiveScreamRipples");
        [Header("Scream particles")]
        [Min(.05f)] public float screamRippleDuration = .65f;
        [Min(0)] public float screamRippleHoldSeconds = 3.5f;
        [Min(.1f)] public float screamRippleRadius = 1.92f;
        [Range(0, 1)] public float screamRippleIntensity = .8f;
        const int ScreamRippleCount = 32;
        readonly Vector4[] screamRipples = new Vector4[ScreamRippleCount];
        readonly Vector4[] visibleScreamRipples = new Vector4[ScreamRippleCount];
        int nextScreamRipple;
        [Header("Dust in light beams")]
        [Range(0, 1)] public float flashlightDustIntensity = .42f;
        [Range(0, 1)] public float windowDustIntensity = .5f;
        [Min(0)] public float dustDriftSpeed = .05f;
        static readonly int DustSettings = Shader.PropertyToID("_DustSettings");
        Vector4 lastFootstep = new Vector4(0, 0, -100, 0);
        static readonly int StepMark = Shader.PropertyToID("_LastFootstep");
        public LayerMask walls = 256;
        public float echoFadeSeconds = 3.6f;
        const int Count = 12, RayCount = 256;
        readonly Vector4[] echoes = new Vector4[Count];
        readonly Vector4[] creatureEchoes = new Vector4[Count];
        readonly Color[] rayPixels = new Color[RayCount];
        Texture2D sight;
        int cursor;
        float nextSight;
        static readonly int Echoes = Shader.PropertyToID("_Echoes");
        void Awake()
        {
            // Scent renderers live outside the creature object. Inactive creatures
            // never run Start, so their authored marks must also be cleared here.
            foreach (var agent in FindObjectsByType<CreatureController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                agent.ClearScent();
            sight = new Texture2D(RayCount, 1, TextureFormat.RGBA32, false, true);
            sight.wrapMode = TextureWrapMode.Repeat; sight.filterMode = FilterMode.Point;
            Shader.SetGlobalTexture("_SightMap", sight);
            if (impactClip) impactClip.LoadAudioData();
            if (screamClip) screamClip.LoadAudioData();
            if (footstepClip) footstepClip.LoadAudioData();
            if (playerStepClip) playerStepClip.LoadAudioData();
            for (int i = 0; i < Count; i++) echoes[i] = creatureEchoes[i] = new Vector4(0, 0, -100, 0);
        }
        public void Pulse(Vector2 position, float revealRadius, float audibleRadius, float volume, bool revealCreature = false)
        {
            echoes[cursor] = new Vector4(position.x, position.y, Time.time, revealRadius);
            creatureEchoes[cursor] = revealCreature ? echoes[cursor] : new Vector4(0, 0, -100, 0);
            cursor = (cursor + 1) % Count;
            if (audibleRadius > 0)
                foreach (var listener in CreatureController.Active) listener.Hear(position, audibleRadius);
            if (impactClip && impactClip.loadState == AudioDataLoadState.Loaded && volume > .2f)
            {
                impacts.panStereo = Mathf.Clamp((position.x - player.transform.position.x) / 12, -.8f, .8f);
                impacts.PlayOneShot(impactClip, volume * Mathf.Clamp01(1 - Vector2.Distance(position, player.transform.position) / 22));
            }
        }
        public void PlayerFootstep(Vector2 position)
        {
            Pulse(position, 1.8f, 2.2f, 0);
            if (playerFootsteps && playerStepClip && playerStepClip.loadState == AudioDataLoadState.Loaded)
            {
                playerFootsteps.pitch = 1 + Random.Range(-playerStepPitchVariation, playerStepPitchVariation);
                playerFootsteps.panStereo = 0;
                playerFootsteps.PlayOneShot(playerStepClip,
                    playerStepVolume * (1 + Random.Range(-playerStepVolumeVariation, playerStepVolumeVariation)));
            }
        }
        public bool Perceives(Vector2 position)
        {
            Vector2 delta = position - (Vector2)player.transform.position;
            float distance = delta.magnitude;
            if (player.Sense == 2 && distance < 10) return true;
            // Audible screams count in every sense, even when the creature is out of sight.
            if (Time.time - lastScream.z < .6f && lastScream.w > .05f &&
                Vector2.Distance(position, lastScream) < 2) return true;
            if (player.Sense == 1)
                foreach (var pulse in creatureEchoes)
                {
                    float age = Time.time - pulse.z;
                    float radius = Vector2.Distance(position, pulse);
                    if (age >= 0 && age < echoFadeSeconds && radius < pulse.w && radius <= age * 13) return true;
                }
            if (player.Sense != 0 && !SessionController.LayeredSenses) return false;
            if (player.LightOn && distance < player.lightRange &&
                Vector2.Dot(player.Aim, delta.normalized) > Mathf.Cos(player.lightHalfAngle * Mathf.Deg2Rad) &&
                !Physics2D.Linecast(player.transform.position, position, walls)) return true;
            return WindowLight.Illuminates(position);
        }
        public void CreatureFootstep(Vector2 position, float hearingRadius)
        {
            PlayCreatureSound(position, hearingRadius, footstepClip, ref lastFootstep);
        }
        public void CreatureScream(Vector2 position, float hearingRadius)
        {
            screamRipples[nextScreamRipple] = new Vector4(position.x, position.y, Time.time, 1);
            nextScreamRipple = (nextScreamRipple + 1) % ScreamRippleCount;
            if (Vector2.Distance(position, player.transform.position) < hearingRadius && session.cameraShake)
                session.cameraShake.PlayFirstScream();
            PlayCreatureSound(position, hearingRadius, screamClip, ref lastScream, screamVolume);
        }
        public void CreatureChaseVoice(Vector2 position, float hearingRadius, float revealRadius)
        {
            CreatureScream(position, hearingRadius);
            if (Vector2.Distance(position, player.transform.position) >= hearingRadius) return;
            // The creature's own voice reveals its surroundings without attracting itself.
            Pulse(position, revealRadius, 0, 0, true);
        }
        void PlayCreatureSound(Vector2 position, float hearingRadius, AudioClip clip, ref Vector4 marker, float volume = 1)
        {
            Vector2 offset = position - (Vector2)player.transform.position;
            float distance = offset.magnitude;
            if (distance >= hearingRadius) return;
            float strength = 1 - distance / hearingRadius;
            marker = new Vector4(position.x, position.y, Time.time, strength);
            if (footsteps && clip && clip.loadState == AudioDataLoadState.Loaded)
            {
                footsteps.panStereo = Mathf.Clamp(offset.x / hearingRadius, -.8f, .8f);
                footsteps.PlayOneShot(clip, Mathf.Sqrt(strength) * volume);
            }
        }
        public void PlayFallSound(Vector2 position, AudioClip clip)
        {
            if (!clip || clip.loadState != AudioDataLoadState.Loaded) return;
            impacts.panStereo = Mathf.Clamp((position.x - player.transform.position.x) / 12, -.8f, .8f);
            impacts.PlayOneShot(clip, .8f * Mathf.Clamp01(1 - Vector2.Distance(position, player.transform.position) / 22));
        }
        void LateUpdate()
        {
            WindowLight.UpdateShader();
            Shader.SetGlobalVector(ScreamMark, lastScream);
            UpdateScreamRipples();
            Shader.SetGlobalVector(DustSettings,
                new Vector4(flashlightDustIntensity, windowDustIntensity, dustDriftSpeed, 0));
            Shader.SetGlobalVector(StepMark, lastFootstep);
            Shader.SetGlobalFloat("_Running", 1);
            Shader.SetGlobalFloat("_LayeredSenses", SessionController.LayeredSenses ? 1 : 0);
            Shader.SetGlobalFloat("_Mode", player.Sense);
            Shader.SetGlobalFloat("_Clock", Time.time);
            Shader.SetGlobalFloat("_EchoFade", echoFadeSeconds);
            Shader.SetGlobalVector("_Observer", new Vector4(player.transform.position.x, player.transform.position.y, player.lightRange, player.LightOn ? 1 : 0));
            Shader.SetGlobalVector("_Aim", new Vector4(player.Aim.x, player.Aim.y, Mathf.Cos(player.lightHalfAngle * Mathf.Deg2Rad), 0));
            Shader.SetGlobalVectorArray(Echoes, echoes);
            Shader.SetGlobalVectorArray("_CreatureEchoes", creatureEchoes);
            if (Time.time < nextSight) return;
            nextSight = Time.time + .04f;
            for (int i = 0; i < RayCount; i++)
            {
                float angle = (i + .5f) / RayCount * Mathf.PI * 2;
                RaycastHit2D hit = Physics2D.Raycast(player.transform.position, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), 16, walls);
                float distance = hit.collider ? hit.distance : 16;
                int surfaceId = LitObstacleSurface.HitId(hit.collider);
                rayPixels[i] = new Color(distance / 16, (surfaceId >> 8) / 255f, (surfaceId & 255) / 255f, 1);
            }
            sight.SetPixels(rayPixels); sight.Apply(false, false);
        }
        void UpdateScreamRipples()
        {
            float lifetime = Mathf.Max(.05f, screamRippleDuration) + Mathf.Max(0, screamRippleHoldSeconds) + .2f;
            int count = 0;
            foreach (var ripple in screamRipples)
                if (ripple.w > 0 && Time.time - ripple.z < lifetime) visibleScreamRipples[count++] = ripple;

            Shader.SetGlobalInt(ActiveScreamRipples, count);
            if (count == 0) return;
            Shader.SetGlobalVectorArray(ScreamRipples, visibleScreamRipples);
            Shader.SetGlobalVector(ScreamRippleSettings,
                new Vector4(screamRippleDuration, screamRippleRadius, screamRippleIntensity, screamRippleHoldSeconds));
        }

        void OnDisable()
        {
            Shader.SetGlobalInt(ActiveScreamRipples, 0);
            WindowLight.ReleaseShader();
            Shader.SetGlobalFloat("_Running", 0);
            if (sight) Destroy(sight);
        }
    }
}

using UnityEngine;

namespace ProjectLSD
{
    public sealed class SensoryField : MonoBehaviour
    {
        public PlayerController player;
        public CreatureController creature;
        public SessionController session;
        public AudioSource impacts;
        public AudioClip impactClip;
        public AudioSource footsteps;
        public AudioClip footstepClip;
        public AudioClip screamClip;
        [Range(0, 2)] public float screamVolume = 1.4f;
        Vector4 lastScream = new Vector4(0, 0, -100, 0);
        static readonly int ScreamMark = Shader.PropertyToID("_LastScream");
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
            sight = new Texture2D(RayCount, 1, TextureFormat.RGBA32, false, true);
            sight.wrapMode = TextureWrapMode.Repeat; sight.filterMode = FilterMode.Point;
            Shader.SetGlobalTexture("_SightMap", sight);
            if (impactClip) impactClip.LoadAudioData();
            if (screamClip) screamClip.LoadAudioData();
            if (footstepClip) footstepClip.LoadAudioData();
            for (int i = 0; i < Count; i++) echoes[i] = creatureEchoes[i] = new Vector4(0, 0, -100, 0);
        }
        public void Pulse(Vector2 position, float revealRadius, float audibleRadius, float volume, bool revealCreature = false)
        {
            echoes[cursor] = new Vector4(position.x, position.y, Time.time, revealRadius);
            creatureEchoes[cursor] = revealCreature ? echoes[cursor] : new Vector4(0, 0, -100, 0);
            cursor = (cursor + 1) % Count;
            if (audibleRadius > 0) creature.Hear(position, audibleRadius);
            if (impactClip && impactClip.loadState == AudioDataLoadState.Loaded && volume > .2f)
            {
                impacts.panStereo = Mathf.Clamp((position.x - player.transform.position.x) / 12, -.8f, .8f);
                impacts.PlayOneShot(impactClip, volume * Mathf.Clamp01(1 - Vector2.Distance(position, player.transform.position) / 22));
            }
        }
        public void CreatureFootstep(Vector2 position, float hearingRadius)
        {
            PlayCreatureSound(position, hearingRadius, footstepClip, ref lastFootstep);
        }
        public void CreatureScream(Vector2 position, float hearingRadius)
        {
            PlayCreatureSound(position, hearingRadius, screamClip, ref lastScream, screamVolume);
        }
        public void CreatureChaseVoice(Vector2 position, float hearingRadius, float revealRadius)
        {
            if (Vector2.Distance(position, player.transform.position) >= hearingRadius) return;
            CreatureScream(position, hearingRadius);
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
            Shader.SetGlobalVector(ScreamMark, lastScream);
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
                rayPixels[i] = new Color(distance / 16, 0, 0, 1);
            }
            sight.SetPixels(rayPixels); sight.Apply(false, false);
        }
        void OnDisable()
        {
            Shader.SetGlobalFloat("_Running", 0);
            if (sight) Destroy(sight);
        }
    }
}

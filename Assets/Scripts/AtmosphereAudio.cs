using UnityEngine;

namespace ProjectLSD
{
    public sealed class AtmosphereAudio : MonoBehaviour
    {
        static AtmosphereAudio instance;
        public AudioSource music, heartbeat;
        public AudioClip[] beats;
        [Header("Game sound cues")]
        [SerializeField] AudioSource effects;
        [SerializeField] AudioClip flashlightClick, vialBreak, boltPickup, gameOver, victoryMusic;
        [SerializeField] AudioClip boltFall;
        AudioClip menuMusic;
        public AudioClip BoltFall => boltFall;

        public void PlayFlashlightClick() => PlayCue(flashlightClick, .65f);
        public void PlayVialBreak() => PlayCue(vialBreak, .6f);
        public void PlayBoltPickup() => PlayCue(boltPickup, .45f);
        public void PlayGameOver() => PlayCue(gameOver, .5f);

        void PlayCue(AudioClip clip, float volume)
        {
            if (effects && clip) effects.PlayOneShot(clip, volume);
        }

        public void PlayVictoryMusic()
        {
            if (!music || !victoryMusic || music.clip == victoryMusic) return;
            music.clip = victoryMusic;
            music.Play();
        }

        public void RestoreMenuMusic()
        {
            if (!music || !menuMusic || music.clip == menuMusic) return;
            music.clip = menuMusic;
            music.Play();
        }
        [Range(0, 1)] public float musicVolume = .3f, heartbeatVolume = .75f;
        [Min(.01f)] public float musicFadeOutSeconds = 2, musicFadeInSeconds = 1;
        [Min(1)] public float normalBpm = 60, awareBpm = 90, chasedBpm = 120;
        [Min(1)] public float heartbeatTransitionSeconds = 1.5f;
        [Min(0)] public float awarenessHoldSeconds = 2;
        SessionController session;
        float bpm, targetBpm, fromBpm, transitionAge, phase, awarenessUntil;
        int lastBeat = -1;
        void Awake()
        {
            if (instance && instance != this) { Destroy(gameObject); return; }
            instance = this;
            // Common stays loaded additively alongside the current floor.
            bpm = targetBpm = fromBpm = normalBpm;
            menuMusic = music.clip;
            music.volume = musicVolume;
            music.loop = true;
            music.Play();
            foreach (var clip in beats) if (clip) clip.LoadAudioData();
            phase = 1;
        }
        void Update()
        {
            if (instance != this) return;
            if (!session) { session = FindAnyObjectByType<SessionController>(); awarenessUntil = 0; }
            bool playing = session && session.Playing;
            float dt = Time.unscaledDeltaTime;
            float musicTarget = playing ? 0 : musicVolume;
            float fade = playing ? musicFadeOutSeconds : musicFadeInSeconds;
            music.volume = Mathf.MoveTowards(music.volume, musicTarget, musicVolume * dt / Mathf.Max(.01f, fade));
            float desired = normalBpm;
            if (playing)
            {
                bool chased = false;
                foreach (var creature in CreatureController.Active)
                {
                    if (creature.session != session) continue;
                    chased |= creature.IsChasing;
                    if (session.player.senses.Perceives(creature.transform.position))
                        awarenessUntil = Time.unscaledTime + awarenessHoldSeconds;
                }
                desired = chased ? chasedBpm : Time.unscaledTime < awarenessUntil ? awareBpm : normalBpm;
            }
            else awarenessUntil = 0;
            if (!Mathf.Approximately(desired, targetBpm))
            {
                fromBpm = bpm; targetBpm = desired; transitionAge = 0;
            }
            transitionAge += dt;
            bpm = Mathf.Lerp(fromBpm, targetBpm, Mathf.SmoothStep(0, 1, transitionAge / Mathf.Max(1, heartbeatTransitionSeconds)));
            phase += dt * Mathf.Max(1, bpm) / 60;
            if (phase >= 1 && beats.Length > 0)
            {
                phase %= 1;
                int index = beats.Length == 1 ? 0 : Random.Range(0, beats.Length - (lastBeat >= 0 ? 1 : 0));
                if (lastBeat >= 0 && beats.Length > 1 && index >= lastBeat) index++;
                lastBeat = index;
                if (beats[index]) heartbeat.PlayOneShot(beats[index], heartbeatVolume);
            }
        }
        void OnDestroy() { if (instance == this) instance = null; }
    }
}

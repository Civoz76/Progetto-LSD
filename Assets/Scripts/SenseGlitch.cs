using System;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLSD
{
    public sealed class SenseGlitch : MonoBehaviour
    {
        [Serializable]
        sealed class Settings
        {
            [Min(.01f)] public float duration = .22f;
            [Range(0, 1)] public float intensity = .55f;
            [Range(4, 128)] public int bands = 38;
            [Range(1, 60)] public float noiseFramesPerSecond = 26;
        }

        [SerializeField] SessionController session;
        [SerializeField] GameObject home;
        [SerializeField] RawImage homeArtwork, gameplayOverlay;
        [SerializeField] Material glitchMaterial;
        [SerializeField] Texture2D[] homeImages;
        [SerializeField, Min(.1f)] float homeImageInterval = 3;
        [SerializeField] Settings homeGlitch = new Settings();
        [SerializeField] Settings gameplayGlitch = new Settings();

        static readonly int Amount = Shader.PropertyToID("_Amount");
        static readonly int Bands = Shader.PropertyToID("_Bands");
        static readonly int Seed = Shader.PropertyToID("_Seed");
        static readonly int Overlay = Shader.PropertyToID("_Overlay");
        Material homeMaterial, gameplayMaterial;
        float nextHomeChange, homeStarted, gameplayStarted;
        int homeImage, lastSense = -1;
        bool homeWasVisible, homeChanging, homeSwapped, gameplayChanging;

        void Awake()
        {
            homeMaterial = new Material(glitchMaterial);
            gameplayMaterial = new Material(glitchMaterial);
            gameplayMaterial.SetFloat(Overlay, 1);
            homeArtwork.material = homeMaterial;
            gameplayOverlay.material = gameplayMaterial;
        }

        void LateUpdate()
        {
            float now = Time.unscaledTime;
            bool homeVisible = home.activeInHierarchy;
            if (homeVisible) UpdateHome(now);
            homeWasVisible = homeVisible;
            UpdateGameplay(now);
        }

        void UpdateHome(float now)
        {
            if (homeImages.Length == 0) return;
            if (!homeWasVisible)
            {
                homeImage = 0;
                homeArtwork.texture = homeImages[homeImage];
                homeChanging = false;
                homeMaterial.SetFloat(Amount, 0);
                nextHomeChange = now + homeImageInterval;
            }
            if (!homeChanging && homeImages.Length > 1 && now >= nextHomeChange)
            {
                homeStarted = now;
                nextHomeChange = now + homeImageInterval;
                homeChanging = true;
                homeSwapped = false;
            }
            if (!homeChanging) return;

            float elapsed = now - homeStarted;
            float progress = Mathf.Clamp01(elapsed / Mathf.Max(.01f, homeGlitch.duration));
            if (!homeSwapped && progress >= .5f)
            {
                homeSwapped = true;
                homeImage = (homeImage + 1) % homeImages.Length;
                homeArtwork.texture = homeImages[homeImage];
            }
            SetEffect(homeMaterial, homeGlitch, elapsed, progress);
            homeChanging = progress < 1;
        }

        void UpdateGameplay(float now)
        {
            if (!session.Playing || !session.player)
            {
                lastSense = -1;
                gameplayChanging = false;
                gameplayOverlay.enabled = false;
                return;
            }
            int sense = session.player.Sense;
            if (lastSense >= 0 && sense != lastSense)
            {
                gameplayStarted = now;
                gameplayChanging = gameplayGlitch.intensity > 0;
            }
            lastSense = sense;
            if (!gameplayChanging) return;

            float elapsed = now - gameplayStarted;
            float progress = Mathf.Clamp01(elapsed / Mathf.Max(.01f, gameplayGlitch.duration));
            gameplayChanging = progress < 1;
            gameplayOverlay.enabled = gameplayChanging;
            SetEffect(gameplayMaterial, gameplayGlitch, elapsed, progress);
        }

        static void SetEffect(Material material, Settings settings, float elapsed, float progress)
        {
            float pulse = 1 - Mathf.Abs(progress * 2 - 1);
            material.SetFloat(Amount, pulse * settings.intensity);
            material.SetFloat(Bands, settings.bands);
            material.SetFloat(Seed, Mathf.Floor(elapsed * settings.noiseFramesPerSecond));
        }

        void OnDestroy()
        {
            if (homeMaterial) Destroy(homeMaterial);
            if (gameplayMaterial) Destroy(gameplayMaterial);
        }
    }
}

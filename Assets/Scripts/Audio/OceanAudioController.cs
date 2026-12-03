using UnityEngine;
using EchoesOfTheDeep.Core;
using EchoesOfTheDeep.Controllers;
using EchoesOfTheDeep.Managers;

namespace EchoesOfTheDeep.Audio
{
    public class OceanAudioController : MonoBehaviour
    {
        public static OceanAudioController Instance { get; private set; }

        [Header("Audio Clips (Assign in Inspector)")]
        [SerializeField] private AudioClip _oceanAmbienceClip;
        [SerializeField] private AudioClip _boatCreakClip;
        [SerializeField] private AudioClip _watcherCueClip;
        [SerializeField] private AudioClip _watcherNoiseClip;
        [SerializeField] private AudioClip _earrapeClip;

        [Header("Audio Sources (Optional)")]
        [SerializeField] private AudioSource _ambientSource;
        [SerializeField] private AudioSource _boatCreakSource;
        [SerializeField] private AudioSource _watcherNoiseSource;
        [SerializeField] private AudioSource _scareSource;

        [Header("Base Volumes")]
        [Range(0f, 1f)]
        [SerializeField] private float _ambientBaseVolume = 0.7f;
        [Range(0f, 1f)]
        [SerializeField] private float _boatMaxVolume = 0.45f;
        [SerializeField] private float _boatMaxSpeedForAudio = 7f;
        [Range(0f, 1f)]
        [SerializeField] private float _watcherCueVolume = 0.75f;
        [Range(0f, 1f)]
        [SerializeField] private float _watcherNoiseMaxVolume = 0.65f;
        [Range(0.5f, 1.5f)]
        [SerializeField] private float _watcherNoiseMinPitch = 0.85f;
        [Range(0.5f, 1.5f)]
        [SerializeField] private float _watcherNoiseMaxPitch = 1.25f;
        [Range(0f, 1f)]
        [SerializeField] private float _earrapeVolume = 1f;

        [Header("Periodic Audio Dip (Dread Escalation)")]
        [SerializeField] private float _dipBaseInterval = 28f;
        [SerializeField] private float _dipMinInterval = 10f;
        [Range(0.05f, 1f)]
        [SerializeField] private float _dipBaseVolumeMultiplier = 0.35f;
        [Range(0.05f, 1f)]
        [SerializeField] private float _dipMinVolumeMultiplier = 0.05f;
        [SerializeField] private float _dipDuration = 2.8f;
        [SerializeField] private float _dipFadeSpeed = 4f;

        [Header("Optional References")]
        [SerializeField] private ShipController _shipController;

        private Rigidbody _shipRigidbody;
        private AudioClip _generatedWatcherNoiseClip;
        private float _dreadLevel;
        private float _nextDipTimer;
        private float _dipRemaining;
        private float _currentDipMultiplier = 1f;
        private bool _isScareLocked;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            EnsureSources();
        }

        private void OnEnable()
        {
            GameEvents.OnDreadChanged += HandleDreadChanged;
        }

        private void Start()
        {
            if (_shipController == null)
            {
                _shipController = FindAnyObjectByType<ShipController>();
            }
            if (_shipController != null)
            {
                _shipRigidbody = _shipController.GetComponent<Rigidbody>();
            }

            if (DreadManager.Instance != null)
            {
                _dreadLevel = DreadManager.Instance.DreadLevel;
            }

            ComputeDipSettings(
                _dreadLevel,
                _dipBaseInterval,
                _dipMinInterval,
                _dipBaseVolumeMultiplier,
                _dipMinVolumeMultiplier,
                out float initialInterval,
                out _);
            _nextDipTimer = initialInterval;

            StartLoopingSource(_ambientSource, _oceanAmbienceClip, _ambientBaseVolume);
            StartLoopingSource(_boatCreakSource, _boatCreakClip, 0f);
        }

        private void OnDisable()
        {
            GameEvents.OnDreadChanged -= HandleDreadChanged;
            _dipRemaining = 0f;
            _currentDipMultiplier = 1f;
            _isScareLocked = false;

            if (_ambientSource != null) _ambientSource.volume = _ambientBaseVolume;
            if (_boatCreakSource != null) _boatCreakSource.volume = 0f;
            StopWatcherNoise();
        }

        private void OnDestroy()
        {
            if (_generatedWatcherNoiseClip != null)
            {
                Destroy(_generatedWatcherNoiseClip);
                _generatedWatcherNoiseClip = null;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (_isScareLocked) return;

            ComputeDipSettings(
                _dreadLevel,
                _dipBaseInterval,
                _dipMinInterval,
                _dipBaseVolumeMultiplier,
                _dipMinVolumeMultiplier,
                out float interval,
                out float dipTargetVolume);

            _currentDipMultiplier = AdvanceDipCycle(
                Time.deltaTime,
                interval,
                _dipDuration,
                dipTargetVolume,
                _dipFadeSpeed,
                ref _nextDipTimer,
                ref _dipRemaining,
                _currentDipMultiplier);

            if (_ambientSource != null && _oceanAmbienceClip != null)
            {
                _ambientSource.volume = _ambientBaseVolume * _currentDipMultiplier;
            }

            if (_boatCreakSource != null && _boatCreakClip != null)
            {
                float speed = _shipRigidbody != null ? _shipRigidbody.linearVelocity.magnitude : 0f;
                float speedFactor = Mathf.Clamp01(speed / Mathf.Max(0.1f, _boatMaxSpeedForAudio));
                bool isSailing = GameModeManager.Instance == null || GameModeManager.Instance.CurrentMode == GameMode.Sailing;
                _boatCreakSource.volume = isSailing ? _boatMaxVolume * speedFactor * _currentDipMultiplier : 0f;
            }
        }

        public void PlayWatcherCue()
        {
            if (_isScareLocked || _scareSource == null || _watcherCueClip == null) return;
            _scareSource.PlayOneShot(_watcherCueClip, Mathf.Clamp01(_watcherCueVolume));
        }

        public void SetWatcherNoiseIntensity(float intensity01)
        {
            if (_isScareLocked || intensity01 <= 0.001f)
            {
                StopWatcherNoise();
                return;
            }

            if (_watcherNoiseSource == null) EnsureSources();
            if (_watcherNoiseSource == null) return;

            if (_watcherNoiseClip == null && _generatedWatcherNoiseClip == null)
            {
                _generatedWatcherNoiseClip = CreatePlaceholderWatcherNoiseClip();
            }

            AudioClip activeClip = _watcherNoiseClip != null ? _watcherNoiseClip : _generatedWatcherNoiseClip;
            if (activeClip == null) return;

            if (_watcherNoiseSource.clip != activeClip)
            {
                _watcherNoiseSource.clip = activeClip;
            }
            _watcherNoiseSource.loop = true;

            ComputeWatcherNoiseParameters(
                intensity01,
                _watcherNoiseMaxVolume,
                _watcherNoiseMinPitch,
                _watcherNoiseMaxPitch,
                out float volume,
                out float pitch);

            _watcherNoiseSource.volume = volume;
            _watcherNoiseSource.pitch = pitch;

            if (!_watcherNoiseSource.isPlaying && isActiveAndEnabled)
            {
                _watcherNoiseSource.Play();
            }
        }

        private void StopWatcherNoise()
        {
            if (_watcherNoiseSource == null) return;
            _watcherNoiseSource.volume = 0f;
            if (_watcherNoiseSource.isPlaying)
            {
                _watcherNoiseSource.Stop();
            }
        }

        public void PlayEarrape()
        {
            _isScareLocked = true;

            if (_ambientSource != null) _ambientSource.volume = 0f;
            if (_boatCreakSource != null) _boatCreakSource.volume = 0f;
            StopWatcherNoise();

            if (_scareSource != null && _earrapeClip != null)
            {
                _scareSource.PlayOneShot(_earrapeClip, Mathf.Clamp01(_earrapeVolume));
            }
            else
            {
                Debug.LogWarning("[OceanAudioController] _earrapeClip chưa được gắn trong Inspector!");
            }
        }

        private void HandleDreadChanged(float dreadLevel)
        {
            _dreadLevel = Mathf.Clamp01(dreadLevel);
        }

        private void EnsureSources()
        {
            if (_ambientSource == null) _ambientSource = CreateChildAudioSource("AmbientSource");
            if (_boatCreakSource == null) _boatCreakSource = CreateChildAudioSource("BoatCreakSource");
            if (_watcherNoiseSource == null) _watcherNoiseSource = CreateChildAudioSource("WatcherNoiseSource");
            if (_scareSource == null) _scareSource = CreateChildAudioSource("ScareSource");
        }

        private AudioSource CreateChildAudioSource(string sourceName)
        {
            var child = new GameObject(sourceName);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }

        private static void StartLoopingSource(AudioSource source, AudioClip clip, float initialVolume)
        {
            if (source == null || clip == null) return;
            source.clip = clip;
            source.loop = true;
            source.volume = initialVolume;
            if (!source.isPlaying)
            {
                source.Play();
            }
        }

        public static void ComputeDipSettings(
            float dreadLevel01,
            float baseInterval,
            float minInterval,
            float baseDipVolume,
            float minDipVolume,
            out float interval,
            out float dipVolume)
        {
            float t = Mathf.Clamp01(dreadLevel01);
            float safeMinInterval = Mathf.Max(1f, minInterval);
            float safeBaseInterval = Mathf.Max(safeMinInterval, baseInterval);
            float safeMinDip = Mathf.Clamp(minDipVolume, 0.05f, 1f);
            float safeBaseDip = Mathf.Clamp(baseDipVolume, safeMinDip, 1f);

            interval = Mathf.Lerp(safeBaseInterval, safeMinInterval, t);
            dipVolume = Mathf.Lerp(safeBaseDip, safeMinDip, t);
        }

        public static float AdvanceDipCycle(
            float deltaTime,
            float interval,
            float dipDuration,
            float dipTargetVolume,
            float fadeSpeed,
            ref float nextDipTimer,
            ref float dipRemaining,
            float currentMultiplier)
        {
            float dt = Mathf.Max(0f, deltaTime);

            if (dipRemaining > 0f)
            {
                dipRemaining = Mathf.Max(0f, dipRemaining - dt);
            }
            else
            {
                nextDipTimer -= dt;
                if (nextDipTimer <= 0f)
                {
                    dipRemaining = Mathf.Max(0.1f, dipDuration);
                    nextDipTimer = Mathf.Max(1f, interval);
                }
            }

            float target = dipRemaining > 0f ? Mathf.Clamp(dipTargetVolume, 0.05f, 1f) : 1f;
            return Mathf.MoveTowards(currentMultiplier, target, Mathf.Max(0.1f, fadeSpeed) * dt);
        }

        public static void ComputeWatcherNoiseParameters(
            float intensity01,
            float maxVolume,
            float minPitch,
            float maxPitch,
            out float volume,
            out float pitch)
        {
            float t = Mathf.Clamp01(intensity01);
            float safeMaxVol = Mathf.Clamp01(maxVolume);
            float safeMinPitch = Mathf.Clamp(minPitch, 0.5f, 1.5f);
            float safeMaxPitch = Mathf.Clamp(maxPitch, safeMinPitch, 1.5f);

            // Start smoothly from 0 and build gradually as Watcher stays on screen
            volume = t <= 0.001f ? 0f : safeMaxVol * Mathf.Pow(t, 1.25f);
            pitch = Mathf.Lerp(safeMinPitch, safeMaxPitch, t);
        }

        public static AudioClip CreatePlaceholderWatcherNoiseClip(float durationSeconds = 1.5f, int sampleRate = 22050)
        {
            int safeRate = Mathf.Max(8000, sampleRate);
            int sampleCount = Mathf.Max(1024, Mathf.RoundToInt(durationSeconds * safeRate));
            float[] samples = new float[sampleCount];

            // 15ms fade at boundaries prevents loop clicks.
            int fadeSamples = Mathf.Max(1, Mathf.RoundToInt(0.015f * safeRate));
            uint rngState = 0x9E3779B9u;
            float lowPass = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                // Deterministic Xorshift PRNG so static generation is reproducible in tests
                rngState ^= rngState << 13;
                rngState ^= rngState >> 17;
                rngState ^= rngState << 5;
                float white = (rngState / (float)uint.MaxValue) * 2f - 1f;

                lowPass = Mathf.Lerp(lowPass, white, 0.35f);
                float t = (float)i / safeRate;
                float buzz = Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.14f;

                float edgeFade = 1f;
                if (i < fadeSamples)
                {
                    edgeFade = (float)i / fadeSamples;
                }
                else if (i > sampleCount - fadeSamples)
                {
                    edgeFade = (float)(sampleCount - 1 - i) / fadeSamples;
                }

                samples[i] = Mathf.Clamp((white * 0.45f + lowPass * 0.40f + buzz) * 0.38f * edgeFade, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("TempWatcherStatic_Procedural", sampleCount, 1, safeRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}

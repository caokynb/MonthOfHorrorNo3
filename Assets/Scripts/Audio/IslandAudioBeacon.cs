using UnityEngine;
using EchoesOfTheDeep.Core;
using EchoesOfTheDeep.Managers;

namespace EchoesOfTheDeep.Audio
{
    [RequireComponent(typeof(AudioSource))]
    public class IslandAudioBeacon : MonoBehaviour
    {
        [Header("Beacon Sound")]
        [Tooltip("Để trống để dùng âm thanh tạm tổng hợp tự động; sau này chỉ cần kéo file .wav/.mp3 thật vào đây.")]
        [SerializeField] private AudioClip _beaconClip;
        [Range(0f, 1f)]
        [SerializeField] private float _baseVolume = 0.7f;
        [SerializeField] private bool _muteWhileOnFoot = true;

        [Header("3D Spatial Range")]
        [SerializeField] private float _minDistance = 12f;
        [SerializeField] private float _maxDistance = 320f;
        [Range(0f, 0.25f)]
        [SerializeField] private float _farAudibleFloor = 0.07f;

        [Header("Dread Pitch Escalation")]
        [Range(0.5f, 1f)]
        [SerializeField] private float _minCreepyPitch = 0.78f;

        private AudioSource _audioSource;
        private AudioClip _generatedClip;
        private int _stageIndex = 1;
        private float _dreadLevel;

        private void Awake()
        {
            _audioSource = GetComponent<AudioSource>();
            EnsureClipAndConfigureSource();
        }

        private void OnEnable()
        {
            GameEvents.OnGameModeChanged += HandleGameModeChanged;
            GameEvents.OnDreadChanged += HandleDreadChanged;

            if (DreadManager.Instance != null)
            {
                _dreadLevel = DreadManager.Instance.DreadLevel;
            }

            RefreshPlaybackState();
        }

        private void OnDisable()
        {
            GameEvents.OnGameModeChanged -= HandleGameModeChanged;
            GameEvents.OnDreadChanged -= HandleDreadChanged;

            if (_audioSource != null && _audioSource.isPlaying)
            {
                _audioSource.Stop();
            }
        }

        private void OnDestroy()
        {
            if (_generatedClip != null)
            {
                Destroy(_generatedClip);
                _generatedClip = null;
            }
        }

        public void ConfigureForStage(int islandIndex, float dreadLevel, AudioClip overrideClip = null)
        {
            _stageIndex = Mathf.Max(1, islandIndex);
            _dreadLevel = Mathf.Clamp01(dreadLevel);

            if (overrideClip != null && _beaconClip != overrideClip)
            {
                _beaconClip = overrideClip;
                if (_generatedClip != null)
                {
                    Destroy(_generatedClip);
                    _generatedClip = null;
                }
            }

            EnsureClipAndConfigureSource();
            ApplyPitch();
            RefreshPlaybackState();
        }

        private void HandleGameModeChanged(GameMode mode)
        {
            RefreshPlaybackState(mode);
        }

        private void HandleDreadChanged(float dreadLevel)
        {
            _dreadLevel = Mathf.Clamp01(dreadLevel);
            ApplyPitch();
        }

        private void RefreshPlaybackState()
        {
            GameMode mode = GameModeManager.Instance != null ? GameModeManager.Instance.CurrentMode : GameMode.Sailing;
            RefreshPlaybackState(mode);
        }

        private void RefreshPlaybackState(GameMode mode)
        {
            if (_audioSource == null) return;

            bool shouldPlay = !_muteWhileOnFoot || mode == GameMode.Sailing;
            if (shouldPlay && _audioSource.clip != null && gameObject.activeInHierarchy)
            {
                if (!_audioSource.isPlaying)
                {
                    _audioSource.Play();
                }
            }
            else if (!shouldPlay && _audioSource.isPlaying)
            {
                _audioSource.Pause();
            }
        }

        private void EnsureClipAndConfigureSource()
        {
            if (_audioSource == null) _audioSource = GetComponent<AudioSource>();

            if (_beaconClip == null && _generatedClip == null)
            {
                _generatedClip = CreatePlaceholderBeaconClip();
            }

            _audioSource.clip = _beaconClip != null ? _beaconClip : _generatedClip;
            _audioSource.loop = true;
            _audioSource.playOnAwake = false;
            _audioSource.volume = _baseVolume;
            _audioSource.spatialBlend = 1f;
            _audioSource.spread = 0f;
            _audioSource.dopplerLevel = 0f;
            _audioSource.minDistance = Mathf.Max(1f, _minDistance);
            _audioSource.maxDistance = Mathf.Max(_audioSource.minDistance + 10f, _maxDistance);
            _audioSource.rolloffMode = AudioRolloffMode.Custom;
            _audioSource.SetCustomCurve(
                AudioSourceCurveType.CustomRolloff,
                BuildSpatialRolloffCurve(_farAudibleFloor));

            ApplyPitch();
        }

        private void ApplyPitch()
        {
            if (_audioSource != null)
            {
                _audioSource.pitch = ComputeStagePitch(_stageIndex, _dreadLevel, _minCreepyPitch);
            }
        }

        public static float ComputeStagePitch(int islandIndex, float dreadLevel, float minPitch = 0.78f)
        {
            float safeMin = Mathf.Clamp(minPitch, 0.5f, 1f);
            float stageT = Mathf.Clamp01((Mathf.Max(1, islandIndex) - 1) / 6f);
            float factor = Mathf.Max(stageT, Mathf.Clamp01(dreadLevel));
            return Mathf.Lerp(1f, safeMin, factor);
        }

        public static AnimationCurve BuildSpatialRolloffCurve(float farAudibleFloor = 0.07f)
        {
            float floor = Mathf.Clamp(farAudibleFloor, 0f, 0.25f);
            var curve = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.05f, 1f),
                new Keyframe(0.25f, 0.45f),
                new Keyframe(0.60f, 0.16f),
                new Keyframe(1f, floor)
            );
            return curve;
        }

        public static AudioClip CreatePlaceholderBeaconClip(float durationSeconds = 2.6f, int sampleRate = 22050)
        {
            int safeRate = Mathf.Max(8000, sampleRate);
            int sampleCount = Mathf.Max(1024, Mathf.RoundToInt(durationSeconds * safeRate));
            float[] samples = new float[sampleCount];

            // Minimum 15ms boundary fade so loop edges never click.
            int fadeSamples = Mathf.Max(1, Mathf.RoundToInt(0.015f * safeRate));

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / safeRate;

                // Hollow dissonant maritime chime pulsing once per loop cycle
                float pulseEnv = Mathf.Exp(-t * 2.1f) * Mathf.Clamp01(t / 0.015f);
                float bell =
                    Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.55f +
                    Mathf.Sin(2f * Mathf.PI * 233.08f * t) * 0.30f +
                    Mathf.Sin(2f * Mathf.PI * 329.63f * t) * 0.15f;

                // Subtle deep hum beneath the chime so direction stays readable between pulses
                float drone = Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.08f;

                float edgeFade = 1f;
                if (i < fadeSamples)
                {
                    edgeFade = (float)i / fadeSamples;
                }
                else if (i > sampleCount - fadeSamples)
                {
                    edgeFade = (float)(sampleCount - 1 - i) / fadeSamples;
                }

                samples[i] = Mathf.Clamp((bell * pulseEnv + drone) * 0.45f * edgeFade, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("TempIslandBeacon_Procedural", sampleCount, 1, safeRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}

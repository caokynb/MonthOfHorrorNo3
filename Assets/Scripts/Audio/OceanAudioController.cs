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
        [SerializeField] private AudioClip _earrapeClip;

        [Header("Audio Sources (Optional)")]
        [SerializeField] private AudioSource _ambientSource;
        [SerializeField] private AudioSource _boatCreakSource;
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
        }

        private void OnDestroy()
        {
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

        public void PlayEarrape()
        {
            _isScareLocked = true;

            if (_ambientSource != null) _ambientSource.volume = 0f;
            if (_boatCreakSource != null) _boatCreakSource.volume = 0f;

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
    }
}

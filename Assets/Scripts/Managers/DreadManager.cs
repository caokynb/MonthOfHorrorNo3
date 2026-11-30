using UnityEngine;
using EchoesOfTheDeep.Core;
using EchoesOfTheDeep.Controllers;

namespace EchoesOfTheDeep.Managers
{
    public class DreadManager : MonoBehaviour
    {
        public static DreadManager Instance { get; private set; }

        [Header("References")]
        [SerializeField] private ShipController _shipController;

        [Header("Dread Progression")]
        [Range(0f, 1f)]
        [SerializeField] private float _initialDread = 0f;
        [Range(0.2f, 1f)]
        [SerializeField] private float _minHandlingMultiplier = 0.35f;

        [Header("Accuracy Tier Dread Deltas (0-25%, 25-60%, 60-90%, 90-100%)")]
        [SerializeField] private float _veryLowAccuracyDreadDelta = 0.40f;
        [SerializeField] private float _lowAccuracyDreadDelta = 0.25f;
        [SerializeField] private float _mediumAccuracyDreadDelta = 0.12f;
        [SerializeField] private float _highAccuracyDreadDelta = 0.00f;

        private float _dreadLevel;

        public float DreadLevel => _dreadLevel;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _dreadLevel = Mathf.Clamp01(_initialDread);
        }

        private void OnEnable()
        {
            GameEvents.OnPaperAssembled += HandlePaperAssembled;
        }

        private void Start()
        {
            if (_shipController == null)
            {
                _shipController = FindAnyObjectByType<ShipController>();
            }

            ApplyDreadEffects();
        }

        private void OnDisable()
        {
            GameEvents.OnPaperAssembled -= HandlePaperAssembled;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void HandlePaperAssembled(float accuracy)
        {
            _dreadLevel = AccumulateDreadForAccuracy(
                _dreadLevel,
                accuracy,
                _veryLowAccuracyDreadDelta,
                _lowAccuracyDreadDelta,
                _mediumAccuracyDreadDelta,
                _highAccuracyDreadDelta);

            ApplyDreadEffects();
        }

        private void ApplyDreadEffects()
        {
            if (_shipController != null)
            {
                _shipController.SetHandlingMultiplier(ComputeHandlingForDread(_dreadLevel, _minHandlingMultiplier));
                _shipController.SetDriftIntensity(_dreadLevel);
            }

            GameEvents.TriggerDreadChanged(_dreadLevel);
        }

        public static float CalculateDreadDelta(
            float accuracy,
            float veryLowDelta,
            float lowDelta,
            float mediumDelta,
            float highDelta)
        {
            float clamped = Mathf.Clamp01(accuracy);
            if (clamped < 0.25f) return Mathf.Max(0f, veryLowDelta);
            if (clamped < 0.60f) return Mathf.Max(0f, lowDelta);
            if (clamped < 0.90f) return Mathf.Max(0f, mediumDelta);
            return Mathf.Max(0f, highDelta);
        }

        public static float AccumulateDreadForAccuracy(
            float currentDread,
            float accuracy,
            float veryLowDelta,
            float lowDelta,
            float mediumDelta,
            float highDelta)
        {
            float delta = CalculateDreadDelta(accuracy, veryLowDelta, lowDelta, mediumDelta, highDelta);
            return Mathf.Clamp01(currentDread + delta);
        }

        public static float ComputeHandlingForDread(float dreadLevel, float minHandlingMultiplier)
        {
            float floor = Mathf.Clamp(minHandlingMultiplier, 0.2f, 1f);
            return Mathf.Lerp(1f, floor, Mathf.Clamp01(dreadLevel));
        }
    }
}

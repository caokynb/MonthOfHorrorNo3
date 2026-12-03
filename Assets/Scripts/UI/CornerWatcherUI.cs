using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using EchoesOfTheDeep.Audio;
using EchoesOfTheDeep.Controllers;
using EchoesOfTheDeep.Core;
using EchoesOfTheDeep.Interaction;
using EchoesOfTheDeep.Managers;

namespace EchoesOfTheDeep.UI
{
    public class CornerWatcherUI : MonoBehaviour
    {
        public const float DefaultBaseEscapeSeconds = 8.5f;
        public const float DefaultMinEscapeSeconds = 6.0f;
        public const float DefaultPeekInsetPixels = 110f;
        public const float DefaultMaxInwardInsetPixels = 175f;
        public const float DefaultOffscreenPushMargin = 140f;
        public const float DefaultEscapeSlideSpeed = 160f;
        public const float DefaultPullBackSpeed = 20f;
        public const float DefaultMinMoveThreshold = 0.35f;

        public enum WatcherState
        {
            Hidden,
            Peeking,
            ScareQuitting
        }

        private static readonly Vector2[] CornerAnchors =
        {
            new Vector2(0f, 1f), // Top-Left
            new Vector2(1f, 1f), // Top-Right
            new Vector2(0f, 0f), // Bottom-Left
            new Vector2(1f, 0f)  // Bottom-Right
        };

        private static readonly Vector2[] CornerDirections =
        {
            new Vector2(-1f, 1f).normalized,
            new Vector2(1f, 1f).normalized,
            new Vector2(-1f, -1f).normalized,
            new Vector2(1f, -1f).normalized
        };

        [Header("UI Target")]
        [Tooltip("Image UI nằm trên Canvas dùng để hiện sprite kinh dị ở góc màn hình.")]
        [SerializeField] private Image _watcherImage;

        [Header("Scene References (Optional)")]
        [SerializeField] private ShipController _shipController;
        [SerializeField] private OceanAudioController _audioController;

        [Header("Spawn Rules (Sailing Only)")]
        [SerializeField] private float _checkInterval = 4f;
        [SerializeField] private float _postEscapeCooldown = 12f;
        [Range(0f, 1f)]
        [SerializeField] private float _baseSpawnChance = 0.04f;
        [Range(0f, 1f)]
        [SerializeField] private float _maxSpawnChance = 0.30f;

        [Header("Escape & Timeout")]
        [SerializeField] private float _baseEscapeSeconds = DefaultBaseEscapeSeconds;
        [SerializeField] private float _minEscapeSeconds = DefaultMinEscapeSeconds;
        [SerializeField] private float _peekInsetPixels = DefaultPeekInsetPixels;
        [SerializeField] private float _maxInwardInsetPixels = DefaultMaxInwardInsetPixels;
        [SerializeField] private float _offscreenPushMargin = DefaultOffscreenPushMargin;
        [SerializeField] private float _escapeSlideSpeed = DefaultEscapeSlideSpeed;
        [SerializeField] private float _pullBackSpeed = DefaultPullBackSpeed;
        [SerializeField] private float _minMoveThreshold = DefaultMinMoveThreshold;

        [Header("Earrape & Game Quit")]
        [SerializeField] private float _quitDelaySeconds = 1.6f;
        [SerializeField] private float _scareShakeMagnitude = 28f;
        [SerializeField] private Vector2 _scareFullSize = new Vector2(900f, 900f);

        [Header("Screen Noise & Audio Escalation")]
        [Tooltip("Tùy chọn: UI Image toàn màn hình hiện filter nhiễu hạt ảnh (tự tạo nếu để trống).")]
        [SerializeField] private Image _noiseOverlayImage;
        [SerializeField] private Material _noiseOverlayMaterial;
        [SerializeField] private Volume _postProcessVolume;
        [Range(0f, 1f)]
        [SerializeField] private float _initialVisualNoiseFloor = 0f;
        [Range(0f, 1f)]
        [SerializeField] private float _maxOverlayAlpha = 0.55f;
        [Range(0.5f, 3f)]
        [SerializeField] private float _noiseRampPower = 1.5f;

        private RectTransform _watcherRect;
        private Vector2 _defaultSizeDelta = new Vector2(220f, 220f);
        private Rigidbody _shipRigidbody;
        private Camera _mainCamera;

        private WatcherState _state = WatcherState.Hidden;
        private float _dreadLevel;
        private float _checkTimer;
        private float _cooldownTimer;
        private float _escapeTimer;
        private float _peekTotalDuration = DefaultBaseEscapeSeconds;
        private float _peekElapsedSeconds;
        private int _currentCornerIndex;
        private Vector2 _offsetFromCorner;
        private Coroutine _scareCoroutine;

        private FilmGrain _filmGrain;
        private float _baselineFilmGrainIntensity;
        private bool _baselineFilmGrainOverride;
        private bool _hasCapturedFilmGrainBaseline;
        private Material _runtimeNoiseMaterial;
        private bool _createdNoiseOverlayObject;

        public WatcherState CurrentState => _state;

        private void Awake()
        {
            if (_watcherImage == null && ShouldAutoResolveImageOnSelf(GetComponent<Canvas>() != null))
            {
                _watcherImage = GetComponent<Image>();
            }

            if (_watcherImage != null)
            {
                _watcherImage.raycastTarget = false;
                _watcherRect = _watcherImage.rectTransform;
                if (_watcherRect.sizeDelta.sqrMagnitude > 1f)
                {
                    _defaultSizeDelta = _watcherRect.sizeDelta;
                }
            }
            else
            {
                Debug.LogWarning("[CornerWatcherUI] _watcherImage chưa được gán trong Inspector.");
            }
        }

        private void OnEnable()
        {
            GameEvents.OnDreadChanged += HandleDreadChanged;
            GameEvents.OnGameModeChanged += HandleGameModeChanged;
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
            if (_audioController == null)
            {
                _audioController = OceanAudioController.Instance != null
                    ? OceanAudioController.Instance
                    : FindAnyObjectByType<OceanAudioController>();
            }
            if (DreadManager.Instance != null)
            {
                _dreadLevel = DreadManager.Instance.DreadLevel;
            }

            _mainCamera = Camera.main;
            _checkTimer = Mathf.Max(0.5f, _checkInterval);
            EnsureNoiseTargets();
            ResetToHidden(startCooldown: false);
        }

        private void OnDisable()
        {
            GameEvents.OnDreadChanged -= HandleDreadChanged;
            GameEvents.OnGameModeChanged -= HandleGameModeChanged;

            if (_scareCoroutine != null)
            {
                StopCoroutine(_scareCoroutine);
                _scareCoroutine = null;
            }

            ResetToHidden(startCooldown: false);
        }

        private void OnDestroy()
        {
            if (_runtimeNoiseMaterial != null)
            {
                Destroy(_runtimeNoiseMaterial);
                _runtimeNoiseMaterial = null;
            }

            if (_createdNoiseOverlayObject && _noiseOverlayImage != null)
            {
                Destroy(_noiseOverlayImage.gameObject);
                _noiseOverlayImage = null;
            }
        }

        private void Update()
        {
            if (_state == WatcherState.ScareQuitting) return;

            bool isPuzzleOpen = PaperAssemblyController.Instance != null && PaperAssemblyController.Instance.IsOpen;
            GameMode mode = GameModeManager.Instance != null ? GameModeManager.Instance.CurrentMode : GameMode.Sailing;

            if (!ShouldRemainActive(mode, isPuzzleOpen))
            {
                if (_state == WatcherState.Peeking)
                {
                    ResetToHidden(startCooldown: false);
                }
                return;
            }

            if (_state == WatcherState.Hidden)
            {
                TickSpawnCheck(Time.deltaTime);
            }
            else if (_state == WatcherState.Peeking)
            {
                TickPeeking(Time.deltaTime);
            }
        }

        private void TickSpawnCheck(float deltaTime)
        {
            if (_watcherRect == null || _shipRigidbody == null) return;

            if (_cooldownTimer > 0f)
            {
                _cooldownTimer = Mathf.Max(0f, _cooldownTimer - deltaTime);
                return;
            }

            _checkTimer -= deltaTime;
            if (_checkTimer > 0f) return;

            _checkTimer = Mathf.Max(0.5f, _checkInterval);
            ComputeSpawnAndTimeout(
                _dreadLevel,
                _baseSpawnChance,
                _maxSpawnChance,
                _baseEscapeSeconds,
                _minEscapeSeconds,
                out float spawnChance,
                out float escapeSeconds);

            if (Random.value <= spawnChance)
            {
                BeginPeek(Random.Range(0, CornerDirections.Length), escapeSeconds);
            }
        }

        private void BeginPeek(int cornerIndex, float escapeSeconds)
        {
            _currentCornerIndex = Mathf.Clamp(cornerIndex, 0, CornerDirections.Length - 1);
            _state = WatcherState.Peeking;
            _peekTotalDuration = Mathf.Max(0.5f, escapeSeconds);
            _peekElapsedSeconds = 0f;
            _escapeTimer = _peekTotalDuration;

            Vector2 anchor = CornerAnchors[_currentCornerIndex];
            Vector2 cornerDir = CornerDirections[_currentCornerIndex];
            _offsetFromCorner = -cornerDir * _peekInsetPixels;

            if (_watcherRect != null)
            {
                if (_watcherImage.gameObject != gameObject && !_watcherImage.gameObject.activeSelf)
                {
                    _watcherImage.gameObject.SetActive(true);
                }
                _watcherRect.anchorMin = anchor;
                _watcherRect.anchorMax = anchor;
                _watcherRect.pivot = new Vector2(0.5f, 0.5f);
                _watcherRect.sizeDelta = _defaultSizeDelta;
                _watcherRect.anchoredPosition = _offsetFromCorner;
                _watcherImage.enabled = true;
            }

            EnsureNoiseTargets();
            float initialNoise = ComputePresenceNoiseIntensity(0f, _peekTotalDuration, _initialVisualNoiseFloor, _noiseRampPower);
            ApplyWatcherNoise(initialNoise, updateAudio: true);

            (_audioController != null ? _audioController : OceanAudioController.Instance)?.PlayWatcherCue();
        }

        private void TickPeeking(float deltaTime)
        {
            if (_watcherRect == null)
            {
                ResetToHidden(startCooldown: false);
                return;
            }

            if (_mainCamera == null) _mainCamera = Camera.main;

            Vector3 camRight = _mainCamera != null ? _mainCamera.transform.right : Vector3.right;
            Vector3 camForward = _mainCamera != null ? _mainCamera.transform.forward : Vector3.down;
            Vector3 camUp = _mainCamera != null ? _mainCamera.transform.up : Vector3.forward;

            Vector3 shipVelocity = _shipRigidbody != null ? _shipRigidbody.linearVelocity : Vector3.zero;
            Vector2 screenVelocity = ProjectWorldVelocityToScreen(shipVelocity, camRight, camForward, camUp);
            Vector2 cornerDir = CornerDirections[_currentCornerIndex];

            _offsetFromCorner = ComputeCornerStep(
                _offsetFromCorner,
                screenVelocity,
                cornerDir,
                _escapeSlideSpeed,
                _pullBackSpeed,
                _maxInwardInsetPixels,
                _minMoveThreshold,
                deltaTime);

            _watcherRect.anchoredPosition = _offsetFromCorner;

            if (IsPushedOffscreen(_offsetFromCorner, cornerDir, _offscreenPushMargin))
            {
                ResetToHidden(startCooldown: true);
                return;
            }

            _peekElapsedSeconds += deltaTime;
            float noiseIntensity = ComputePresenceNoiseIntensity(
                _peekElapsedSeconds,
                _peekTotalDuration,
                _initialVisualNoiseFloor,
                _noiseRampPower);
            ApplyWatcherNoise(noiseIntensity, updateAudio: true);

            _escapeTimer -= deltaTime;
            if (_escapeTimer <= 0f)
            {
                TriggerEarrapeAndQuit();
            }
        }

        private void TriggerEarrapeAndQuit()
        {
            if (_state == WatcherState.ScareQuitting) return;
            _state = WatcherState.ScareQuitting;
            ApplyWatcherNoise(1f, updateAudio: false);

            if (_shipController != null)
            {
                _shipController.SetControl(false);
            }

            var detectors = FindObjectsByType<InteractionDetector>();
            for (int i = 0; i < detectors.Length; i++)
            {
                if (detectors[i] != null) detectors[i].enabled = false;
            }

            (_audioController != null ? _audioController : OceanAudioController.Instance)?.PlayEarrape();
            _scareCoroutine = StartCoroutine(ScareAndQuitRoutine());
        }

        private IEnumerator ScareAndQuitRoutine()
        {
            if (_watcherRect != null)
            {
                if (_watcherImage.gameObject != gameObject && !_watcherImage.gameObject.activeSelf)
                {
                    _watcherImage.gameObject.SetActive(true);
                }
                _watcherRect.anchorMin = new Vector2(0.5f, 0.5f);
                _watcherRect.anchorMax = new Vector2(0.5f, 0.5f);
                _watcherRect.pivot = new Vector2(0.5f, 0.5f);
                _watcherRect.sizeDelta = _scareFullSize;
                _watcherRect.anchoredPosition = Vector2.zero;
                _watcherImage.enabled = true;
            }

            float waitDuration = Mathf.Max(0.25f, _quitDelaySeconds);
            float elapsed = 0f;
            while (elapsed < waitDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                if (_watcherRect != null)
                {
                    _watcherRect.anchoredPosition = Random.insideUnitCircle * _scareShakeMagnitude;
                }
                yield return null;
            }

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void ResetToHidden(bool startCooldown)
        {
            _state = WatcherState.Hidden;
            _escapeTimer = 0f;
            _peekElapsedSeconds = 0f;
            _cooldownTimer = startCooldown ? Mathf.Max(0f, _postEscapeCooldown) : 0f;

            if (_watcherImage != null)
            {
                _watcherImage.rectTransform.sizeDelta = _defaultSizeDelta;
                _watcherImage.enabled = false;
            }

            ApplyWatcherNoise(0f, updateAudio: true);
        }

        private void EnsureNoiseTargets()
        {
            if (_postProcessVolume == null)
            {
                _postProcessVolume = FindAnyObjectByType<Volume>();
            }

            if (_postProcessVolume != null && !_hasCapturedFilmGrainBaseline)
            {
                if (_postProcessVolume.profile != null && _postProcessVolume.profile.TryGet(out _filmGrain))
                {
                    _baselineFilmGrainIntensity = _filmGrain.intensity.value;
                    _baselineFilmGrainOverride = _filmGrain.intensity.overrideState;
                    _hasCapturedFilmGrainBaseline = true;
                }
            }

            if (_noiseOverlayImage == null)
            {
                Canvas parentCanvas = GetComponentInParent<Canvas>();
                if (parentCanvas != null)
                {
                    var overlayGo = new GameObject("WatcherStaticOverlay", typeof(RectTransform), typeof(Image));
                    overlayGo.transform.SetParent(parentCanvas.transform, false);

                    if (_watcherRect != null && _watcherRect.parent == parentCanvas.transform)
                    {
                        overlayGo.transform.SetSiblingIndex(_watcherRect.GetSiblingIndex());
                    }

                    RectTransform rect = overlayGo.GetComponent<RectTransform>();
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = Vector2.zero;
                    rect.offsetMax = Vector2.zero;

                    _noiseOverlayImage = overlayGo.GetComponent<Image>();
                    _noiseOverlayImage.raycastTarget = false;
                    _createdNoiseOverlayObject = true;
                }
            }

            if (_noiseOverlayImage != null)
            {
                _noiseOverlayImage.raycastTarget = false;
                if (_noiseOverlayMaterial == null)
                {
#if UNITY_EDITOR
                    _noiseOverlayMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/WatcherStaticOverlay.mat");
#endif
                    if (_noiseOverlayMaterial == null)
                    {
                        Shader noiseShader = Shader.Find("Custom/WatcherStaticNoise");
                        if (noiseShader != null)
                        {
                            _runtimeNoiseMaterial = new Material(noiseShader);
                            _noiseOverlayMaterial = _runtimeNoiseMaterial;
                        }
                    }
                }

                if (_noiseOverlayMaterial != null)
                {
                    _noiseOverlayImage.material = _noiseOverlayMaterial;
                }
            }
        }

        private void ApplyWatcherNoise(float intensity01, bool updateAudio)
        {
            float clamped = Mathf.Clamp01(intensity01);

            if (_noiseOverlayImage != null)
            {
                if (clamped > 0.001f)
                {
                    if (!_noiseOverlayImage.enabled) _noiseOverlayImage.enabled = true;
                    _noiseOverlayImage.color = new Color(1f, 1f, 1f, clamped * _maxOverlayAlpha);
                }
                else
                {
                    _noiseOverlayImage.color = new Color(1f, 1f, 1f, 0f);
                    if (_noiseOverlayImage.enabled) _noiseOverlayImage.enabled = false;
                }
            }

            if (_filmGrain != null && _hasCapturedFilmGrainBaseline)
            {
                if (clamped > 0.001f)
                {
                    _filmGrain.intensity.overrideState = true;
                    _filmGrain.intensity.value = Mathf.Lerp(_baselineFilmGrainIntensity, 1f, clamped);
                }
                else
                {
                    _filmGrain.intensity.overrideState = _baselineFilmGrainOverride;
                    _filmGrain.intensity.value = _baselineFilmGrainIntensity;
                }
            }

            if (updateAudio)
            {
                OceanAudioController audio = _audioController != null ? _audioController : OceanAudioController.Instance;
                audio?.SetWatcherNoiseIntensity(clamped);
            }
        }

        public static float ComputePresenceNoiseIntensity(
            float elapsedSeconds,
            float totalEscapeSeconds,
            float initialFloor01,
            float rampPower)
        {
            float safeDuration = Mathf.Max(0.1f, totalEscapeSeconds);
            float progress = Mathf.Clamp01(Mathf.Max(0f, elapsedSeconds) / safeDuration);
            float curved = Mathf.Pow(progress, Mathf.Max(0.25f, rampPower));
            float floor = Mathf.Clamp01(initialFloor01);
            return Mathf.Lerp(floor, 1f, curved);
        }

        public static bool ShouldAutoResolveImageOnSelf(bool hasCanvasComponent)
        {
            return !hasCanvasComponent;
        }

        private void HandleDreadChanged(float dreadLevel)
        {
            _dreadLevel = Mathf.Clamp01(dreadLevel);
        }

        private void HandleGameModeChanged(GameMode newMode)
        {
            if (_state == WatcherState.Peeking && newMode != GameMode.Sailing)
            {
                ResetToHidden(startCooldown: false);
            }
        }

        public static bool ShouldRemainActive(GameMode currentMode, bool isPuzzleOpen)
        {
            return currentMode == GameMode.Sailing && !isPuzzleOpen;
        }

        /// <summary>Projects boat XZ velocity to screen axes, falling back from forward to up on straight-down top-down cameras.</summary>
        public static Vector2 ProjectWorldVelocityToScreen(
            Vector3 worldVelocity,
            Vector3 camRight,
            Vector3 camForward,
            Vector3 camUp)
        {
            Vector2 rightXZ = new Vector2(camRight.x, camRight.z);
            rightXZ = rightXZ.sqrMagnitude > 0.001f ? rightXZ.normalized : Vector2.right;

            Vector2 upXZ = new Vector2(camForward.x, camForward.z);
            if (upXZ.sqrMagnitude < 0.01f)
            {
                upXZ = new Vector2(camUp.x, camUp.z);
            }
            upXZ = upXZ.sqrMagnitude > 0.001f ? upXZ.normalized : Vector2.up;

            Vector2 velXZ = new Vector2(worldVelocity.x, worldVelocity.z);
            return new Vector2(Vector2.Dot(velXZ, rightXZ), Vector2.Dot(velXZ, upXZ));
        }

        public static Vector2 ComputeCornerStep(
            Vector2 currentOffsetFromCorner,
            Vector2 screenVelocity,
            Vector2 cornerDirection,
            float escapeSlideSpeed,
            float pullBackSpeed,
            float maxInwardInset,
            float minMoveThreshold,
            float deltaTime)
        {
            Vector2 cornerDir = cornerDirection.sqrMagnitude > 0.001f ? cornerDirection.normalized : Vector2.one.normalized;
            Vector2 awayDir = -cornerDir;
            float escapeAlignment = Vector2.Dot(screenVelocity, awayDir);

            float deltaAlongCorner = 0f;
            if (escapeAlignment > minMoveThreshold)
            {
                deltaAlongCorner = escapeAlignment * Mathf.Max(0f, escapeSlideSpeed) * Mathf.Max(0f, deltaTime);
            }
            else if (escapeAlignment < -minMoveThreshold)
            {
                deltaAlongCorner = escapeAlignment * Mathf.Max(0f, pullBackSpeed) * Mathf.Max(0f, deltaTime);
            }

            float currentProj = Vector2.Dot(currentOffsetFromCorner, cornerDir);
            float nextProj = Mathf.Max(-Mathf.Max(0f, maxInwardInset), currentProj + deltaAlongCorner);
            return cornerDir * nextProj;
        }

        public static bool IsPushedOffscreen(Vector2 currentOffsetFromCorner, Vector2 cornerDirection, float offscreenDistance)
        {
            Vector2 cornerDir = cornerDirection.sqrMagnitude > 0.001f ? cornerDirection.normalized : Vector2.one.normalized;
            return Vector2.Dot(currentOffsetFromCorner, cornerDir) >= offscreenDistance;
        }

        public static void ComputeSpawnAndTimeout(
            float dreadLevel01,
            float baseChance,
            float maxChance,
            float baseEscapeSeconds,
            float minEscapeSeconds,
            out float spawnChance,
            out float escapeSeconds)
        {
            float t = Mathf.Clamp01(dreadLevel01);
            float lowChance = Mathf.Clamp01(baseChance);
            float highChance = Mathf.Clamp(maxChance, lowChance, 1f);
            float minTime = Mathf.Max(1f, minEscapeSeconds);
            float maxTime = Mathf.Max(minTime, baseEscapeSeconds);

            spawnChance = Mathf.Lerp(lowChance, highChance, t);
            escapeSeconds = Mathf.Lerp(maxTime, minTime, t);
        }
    }
}

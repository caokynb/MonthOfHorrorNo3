using System;
using UnityEngine;
using EchoesOfTheDeep.Audio;
using EchoesOfTheDeep.Core;
using EchoesOfTheDeep.Controllers;
using EchoesOfTheDeep.Interaction;
using EchoesOfTheDeep.Managers;

namespace EchoesOfTheDeep.Environment
{
    public class SequentialIslandSpawner : MonoBehaviour
    {
        [Serializable]
        public struct StageConfig
        {
            [SerializeField] private DockableIsland _islandPrefabOverride;
            [SerializeField] private GameObject _sheetPrefabOverride;
            [SerializeField] private bool _overrideNarrative;
            [SerializeField] private bool _showNarrativeOnDock;
            [TextArea(2, 4)]
            [SerializeField] private string _narrativeText;

            public DockableIsland IslandPrefabOverride => _islandPrefabOverride;
            public GameObject SheetPrefabOverride => _sheetPrefabOverride;
            public bool OverrideNarrative => _overrideNarrative;
            public bool ShowNarrativeOnDock => _showNarrativeOnDock;
            public string NarrativeText => _narrativeText;
        }

        [Header("References")]
        [SerializeField] private Transform _ship;
        [SerializeField] private EndlessOceanGrid _oceanGrid;
        [SerializeField] private DockableIsland _defaultIslandPrefab;
        [Tooltip("Tùy chọn: Đảo đặt sẵn trong Scene (ví dụ Island1) dùng làm Đảo #1 và tự gắn vào ô EndlessOceanGrid.")]
        [SerializeField] private DockableIsland _initialSceneIsland;

        [Header("Scene UI Popups")]
        [SerializeField] private GameObject _dockPopupObject;
        [SerializeField] private GameObject _embarkPopupObject;
        [SerializeField] private GameObject _interactPopupObject;

        [Header("Stage Progression")]
        [SerializeField] private bool _requirePuzzleCompletionIfPresent = true;
        [SerializeField] private AudioClip _defaultBeaconClip;
        [SerializeField] private StageConfig[] _stages;

        [Header("Distance & Placement Scaling")]
        [SerializeField] private float _baseMinDistance = 50f;
        [SerializeField] private float _baseMaxDistance = 75f;
        [SerializeField] private float _distanceGrowthPerIsland = 25f;
        [SerializeField] private float _dreadBonusDistance = 30f;
        [SerializeField] private float _maxDistanceCap = 260f;
        [SerializeField] private float _minSafeClearance = 25f;
        [SerializeField] private float _islandSpawnY = 0f;

        private DockableIsland _currentIsland;
        private int _currentIslandIndex;
        private bool _hasDockedCurrentIsland;
        private bool _hasCompletedCurrentIsland;
        private bool _currentIslandHasPuzzle;

        private void OnValidate()
        {
            _minSafeClearance = Mathf.Max(0f, _minSafeClearance);
            _maxDistanceCap = Mathf.Max(_minSafeClearance, _maxDistanceCap);
            _baseMinDistance = Mathf.Max(0f, _baseMinDistance);
            _baseMaxDistance = Mathf.Max(_baseMinDistance, _baseMaxDistance);
            _distanceGrowthPerIsland = Mathf.Max(0f, _distanceGrowthPerIsland);
            _dreadBonusDistance = Mathf.Max(0f, _dreadBonusDistance);
        }

        private void OnEnable()
        {
            GameEvents.OnGameModeChanged += HandleGameModeChanged;
            GameEvents.OnPaperAssembled += HandlePaperAssembled;
        }

        private void OnDisable()
        {
            GameEvents.OnGameModeChanged -= HandleGameModeChanged;
            GameEvents.OnPaperAssembled -= HandlePaperAssembled;
        }

        private void Start()
        {
            if (_ship == null)
            {
                var shipController = FindAnyObjectByType<ShipController>();
                if (shipController != null) _ship = shipController.transform;
            }
            if (_oceanGrid == null)
            {
                _oceanGrid = FindAnyObjectByType<EndlessOceanGrid>();
            }

            DisableConflictingRelocatingWorldManagers();

            if (_initialSceneIsland != null)
            {
                AttachIslandToOceanTile(_initialSceneIsland.transform);
                AdoptIsland(_initialSceneIsland, 1);
            }
            else
            {
                SpawnIslandForIndex(1, 0);
            }
        }

        private void HandleGameModeChanged(GameMode mode)
        {
            if (mode == GameMode.OnFoot)
            {
                if (_currentIsland != null)
                {
                    _hasDockedCurrentIsland = true;
                }
                return;
            }

            if (mode == GameMode.Sailing)
            {
                if (ShouldAdvanceOnSailing(
                    _currentIsland != null,
                    _hasDockedCurrentIsland,
                    _hasCompletedCurrentIsland,
                    _requirePuzzleCompletionIfPresent,
                    _currentIslandHasPuzzle))
                {
                    AdvanceToNextIsland();
                }
            }
        }

        private void HandlePaperAssembled(float accuracy)
        {
            if (_currentIsland != null && _hasDockedCurrentIsland)
            {
                _hasCompletedCurrentIsland = true;
            }
        }

        private void AdvanceToNextIsland()
        {
            if (_currentIsland != null)
            {
                // Deactivate synchronously so Ship's InteractionDetector cannot hit old colliders on the same frame.
                GameObject oldIslandGo = _currentIsland.gameObject;
                _currentIsland = null;
                oldIslandGo.SetActive(false);
                Destroy(oldIslandGo);
            }

            GameEvents.TriggerInteractionPromptCleared();

            int nextIslandIndex = _currentIslandIndex + 1;
            int nextStepIndex = Mathf.Max(0, nextIslandIndex - 1);
            SpawnIslandForIndex(nextIslandIndex, nextStepIndex);
        }

        private void SpawnIslandForIndex(int islandIndex, int stepIndex)
        {
            bool hasStage = ResolveStageConfig(islandIndex, out StageConfig stage);
            DockableIsland prefab = hasStage && stage.IslandPrefabOverride != null
                ? stage.IslandPrefabOverride
                : _defaultIslandPrefab;

            if (prefab == null)
            {
                Debug.LogWarning("[SequentialIslandSpawner] Missing island prefab to spawn.");
                _currentIsland = null;
                _currentIslandHasPuzzle = false;
                return;
            }

            Vector3 origin = _ship != null ? _ship.position : transform.position;
            float dread = DreadManager.Instance != null ? DreadManager.Instance.DreadLevel : 0f;

            float distance = ComputeSpawnDistance(
                stepIndex,
                _baseMinDistance,
                _baseMaxDistance,
                _distanceGrowthPerIsland,
                _maxDistanceCap,
                dread,
                _dreadBonusDistance,
                _minSafeClearance,
                UnityEngine.Random.value);

            Vector3 spawnPos = ComputeSpawnPosition(origin, _islandSpawnY, distance, UnityEngine.Random.value);

            // Attach spawned island to its containing EndlessOceanGrid tile so it loops every 3*tileSize (900m).
            DockableIsland instance = Instantiate(prefab, spawnPos, Quaternion.identity, null);
            instance.name = $"Island_{islandIndex}";
            AttachIslandToOceanTile(instance.transform);
            AdoptIsland(instance, islandIndex);
        }

        private void AttachIslandToOceanTile(Transform islandTransform)
        {
            if (islandTransform == null || _oceanGrid == null) return;
            _oceanGrid.AttachToContainingTile(islandTransform);
        }

        private void AdoptIsland(DockableIsland island, int islandIndex)
        {
            _currentIsland = island;
            _currentIslandIndex = islandIndex;
            _hasDockedCurrentIsland = false;
            _hasCompletedCurrentIsland = false;

            bool hasStage = ResolveStageConfig(islandIndex, out StageConfig stage);
            island.BindSceneReferences(
                _dockPopupObject,
                _embarkPopupObject,
                islandIndex,
                hasStage && stage.OverrideNarrative,
                hasStage && stage.ShowNarrativeOnDock,
                hasStage ? stage.NarrativeText : null);

            PaperPuzzleInteractable[] puzzles = island.GetComponentsInChildren<PaperPuzzleInteractable>(true);
            GameObject sheetOverride = hasStage ? stage.SheetPrefabOverride : null;
            for (int i = 0; i < puzzles.Length; i++)
            {
                if (puzzles[i] != null)
                {
                    puzzles[i].BindSceneReferences(_interactPopupObject, sheetOverride);
                }
            }

            _currentIslandHasPuzzle = puzzles.Length > 0;

            float dread = DreadManager.Instance != null ? DreadManager.Instance.DreadLevel : 0f;
            if (!island.TryGetComponent<IslandAudioBeacon>(out var beacon))
            {
                beacon = island.gameObject.AddComponent<IslandAudioBeacon>();
            }
            beacon.ConfigureForStage(islandIndex, dread, _defaultBeaconClip);
        }

        private bool ResolveStageConfig(int islandIndex, out StageConfig config)
        {
            int stageIdx = islandIndex - 1;
            if (_stages != null && stageIdx >= 0 && stageIdx < _stages.Length)
            {
                config = _stages[stageIdx];
                return true;
            }

            config = default;
            return false;
        }

        private static void DisableConflictingRelocatingWorldManagers()
        {
            RelocatingWorldManager[] relocators = FindObjectsByType<RelocatingWorldManager>();
            for (int i = 0; i < relocators.Length; i++)
            {
                if (relocators[i] != null && relocators[i].enabled)
                {
                    relocators[i].enabled = false;
                    Debug.LogWarning($"[SequentialIslandSpawner] Disabled conflicting RelocatingWorldManager on '{relocators[i].name}'.");
                }
            }
        }

        public static void ComputeDistanceBounds(
            int stepIndex,
            float baseMinDistance,
            float baseMaxDistance,
            float distanceGrowthPerIsland,
            float maxDistanceCap,
            float dreadLevel,
            float dreadBonusDistance,
            float minSafeClearance,
            out float minDistance,
            out float maxDistance)
        {
            int safeStep = Mathf.Max(0, stepIndex);
            float safeClearance = Mathf.Max(0f, minSafeClearance);
            float safeCap = Mathf.Max(safeClearance, maxDistanceCap);
            float safeBaseMin = Mathf.Max(0f, baseMinDistance);
            float safeBaseMax = Mathf.Max(safeBaseMin, baseMaxDistance);
            float safeGrowth = Mathf.Max(0f, distanceGrowthPerIsland);
            float safeDreadBonus = Mathf.Max(0f, dreadBonusDistance) * Mathf.Clamp01(dreadLevel);

            float stepOffset = safeStep * safeGrowth + safeDreadBonus;
            minDistance = Mathf.Clamp(safeBaseMin + stepOffset, safeClearance, safeCap);
            maxDistance = Mathf.Clamp(safeBaseMax + stepOffset, minDistance, safeCap);
        }

        public static float ComputeSpawnDistance(
            int stepIndex,
            float baseMinDistance,
            float baseMaxDistance,
            float distanceGrowthPerIsland,
            float maxDistanceCap,
            float dreadLevel,
            float dreadBonusDistance,
            float minSafeClearance,
            float distanceRoll01)
        {
            ComputeDistanceBounds(
                stepIndex,
                baseMinDistance,
                baseMaxDistance,
                distanceGrowthPerIsland,
                maxDistanceCap,
                dreadLevel,
                dreadBonusDistance,
                minSafeClearance,
                out float minDistance,
                out float maxDistance);

            return Mathf.Lerp(minDistance, maxDistance, Mathf.Clamp01(distanceRoll01));
        }

        public static Vector3 ComputeSpawnPosition(
            Vector3 originPosition,
            float spawnY,
            float distance,
            float angleRoll01)
        {
            float safeDistance = Mathf.Max(0f, distance);
            float angleRadians = Mathf.Clamp01(angleRoll01) * Mathf.PI * 2f;
            float offsetX = Mathf.Cos(angleRadians) * safeDistance;
            float offsetZ = Mathf.Sin(angleRadians) * safeDistance;
            return new Vector3(originPosition.x + offsetX, spawnY, originPosition.z + offsetZ);
        }

        public static bool ShouldAdvanceOnSailing(
            bool hasCurrentIsland,
            bool hasDockedCurrentIsland,
            bool hasCompletedCurrentIsland,
            bool requirePuzzleCompletion,
            bool currentIslandHasPuzzle)
        {
            if (!hasCurrentIsland || !hasDockedCurrentIsland)
            {
                return false;
            }

            if (requirePuzzleCompletion && currentIslandHasPuzzle && !hasCompletedCurrentIsland)
            {
                return false;
            }

            return true;
        }
    }
}

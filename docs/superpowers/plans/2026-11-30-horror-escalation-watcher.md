# Horror Escalation, Ocean Audio & Corner Watcher Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implement accuracy-driven Dread escalation (`0–25%`, `25–60%`, `60–90%`, `90–100%`), boat handling degradation & veering, ocean audio with periodic dips, and a Canvas corner Watcher that must be steered away from before triggering an earrape scare and quitting the game.

**Architecture:** `PaperAssemblyController` emits assembly accuracy via `GameEvents.OnPaperAssembled`; `DreadManager` accumulates Dread inversely with accuracy and updates `ShipController` (handling multiplier + Perlin yaw drift) and `GameEvents.TriggerDreadChanged`. `OceanAudioController` and `CornerWatcherUI` subscribe to Dread/mode state, handling periodic ambient dips, Sailing-only corner spawns, camera-projected steer-away dismissal, and earrape-then-quit on timeout.

**Tech Stack:** Unity 6 (`6000.5.8f1`), URP (`17.5.0`), New Input System (`1.20.0`), uGUI / TextMeshPro, NUnit (`com.unity.test-framework` `1.7.0`), `unity.exe` (`unity test`), `dotnet build Assembly-CSharp.csproj`.

**Spec:** [2026-11-29-horror-escalation-watcher-design.md](file:///c:/Users/Admin/OneDrive/Documents/GitHub/MonthOfHorrorNo3/docs/superpowers/specs/2026-11-29-horror-escalation-watcher-design.md)

## Global Constraints
- Unity 6 C# conventions (`WORKFLOW.md` / `AGENTS.md`): `[SerializeField] private` fields, `PascalCase` public members, `_camelCase` private fields, namespaces under `EchoesOfTheDeep.*`, zero unrequested abstractions.
- Clean lifecycle safety: subscribe in `OnEnable`, unsubscribe and reset transient timers/coroutines in `OnDisable`; handle missing `AudioClip`/`Sprite`/scene references with null guards (never throw NREs).
- **Liveness:** Even at max Dread (`1f`), net boat steering authority remains strictly greater than drift torque, and `CornerWatcherUI` cancels cleanly whenever leaving `GameMode.Sailing` or opening `PaperAssemblyController`.
- **Verification:** Run `unity test . --mode EditMode -- -nographics` and `dotnet build Assembly-CSharp.csproj --no-restore`. Per `WORKFLOW.md`, AI Agent must NOT run `git commit` or `git push`.

## Review Focus
- **Accuracy tier boundaries & out-of-range inputs:** Exact cutoffs at `0.25f`, `0.60f`, `0.90f` and clamping inputs `< 0f` or `> 1f` in `PaperAssemblyController.GetAccuracyPhrase` and `DreadManager.CalculateDreadDelta` (Tasks 1 & 3).
- **Dread overload steering lock-out:** Repeated `0%` puzzle completions clamp `DreadLevel` to `[0f, 1f]` and `ShipController` drift yaw never overpowers player turn torque at `DreadLevel == 1f` (Tasks 2 & 3).
- **Straight-down top-down camera (`(90, 0, 0)`) projection:** `CornerWatcherUI` screen-axis mapping falls back from camera `forward` to camera `up` on XZ so `±Z` boat movement steers Top/Bottom corner Watchers off-screen (Task 5).
- **Opposite vs toward-corner movement & quadrant bounds:** Steering opposite a corner advances the sprite past `IsOffscreen`, while steering toward it clamps inward movement inside the quadrant without crossing screen center (Task 5).
- **Audio dip bounds & mode-switch cancellation:** `OceanAudioController` dip multipliers/intervals remain bounded `[0.05f, 1f]` across `dread = 0..1` and never error with null clips; `CornerWatcherUI` cancels `Peeking` immediately on `OnFoot` or `PuzzleOpen` (Tasks 4 & 5).

---

### Task 1: `GameEvents` Dread Event & `PaperAssemblyController` 4-Tier Accuracy Ranges

**Files:**
- Modify: `Assets/Scripts/Core/GameEvents.cs:8-49`
- Modify: `Assets/Scripts/UI/PaperAssemblyController.cs:195-201`
- Test: `Assets/Tests/Editor/HorrorEscalationTests.cs` (create)

**Interfaces:**
- Produces: `GameEvents.OnDreadChanged` (`event Action<float>`), `GameEvents.TriggerDreadChanged(float dreadLevel)`
- Produces: `PaperAssemblyController.GetAccuracyPhrase(float accuracy)` with intervals `[0, 0.25)`, `[0.25, 0.60)`, `[0.60, 0.90)`, `[0.90, 1.00]` (and `GetAccuracyPhraseForThresholds` or instance test via `GameObject.AddComponent<PaperAssemblyController>()`)

- [ ] **Step 1: Write the failing EditMode tests for accuracy tier boundaries**

Create `Assets/Tests/Editor/HorrorEscalationTests.cs`:
```csharp
using NUnit.Framework;
using UnityEngine;
using EchoesOfTheDeep.UI;

namespace EchoesOfTheDeep.Tests
{
    public class HorrorEscalationTests
    {
        [TestCase(-0.1f, "Don't care")]
        [TestCase(0.00f, "Don't care")]
        [TestCase(0.249f, "Don't care")]
        [TestCase(0.25f, "Okay.")]
        [TestCase(0.599f, "Okay.")]
        [TestCase(0.60f, "Please don't.")]
        [TestCase(0.899f, "Please don't.")]
        [TestCase(0.90f, "Stay..")]
        [TestCase(1.00f, "Stay..")]
        [TestCase(1.20f, "Stay..")]
        public void PaperAssembly_GetAccuracyPhrase_MatchesUpdatedRanges(float accuracy, string expected)
        {
            var go = new GameObject("TestPaperAssembly");
            try
            {
                var controller = go.AddComponent<PaperAssemblyController>();
                Assert.AreEqual(expected, controller.GetAccuracyPhrase(accuracy));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
```

- [ ] **Step 2: Run EditMode tests to verify the new boundaries fail**

Run: `unity test . --mode EditMode --filter "EchoesOfTheDeep.Tests.HorrorEscalationTests" -- -nographics`
Expected: FAIL on `0.599f`, `0.60f`, `0.899f` (old thresholds `0.50f` and `0.75f` return wrong tier messages).

- [ ] **Step 3: Add `OnDreadChanged` to `GameEvents.cs` and update `GetAccuracyPhrase` in `PaperAssemblyController.cs`**

In `Assets/Scripts/Core/GameEvents.cs`:
- Add `public static event Action<float> OnDreadChanged;`
- Add `public static void TriggerDreadChanged(float dreadLevel) => OnDreadChanged?.Invoke(Mathf.Clamp01(dreadLevel));`

In `Assets/Scripts/UI/PaperAssemblyController.cs`:
- Clamp `accuracy = Mathf.Clamp01(accuracy);` and check `< 0.25f`, `< 0.60f`, `< 0.90f`, else `_tierHighMessage`.

- [ ] **Step 4: Run EditMode tests to verify Task 1 passes**

Run: `unity test . --mode EditMode --filter "EchoesOfTheDeep.Tests.HorrorEscalationTests" -- -nographics`
Expected: PASS (10/10 cases).

---

### Task 2: `ShipController` Dread Veering

**Files:**
- Modify: `Assets/Scripts/Controllers/ShipController.cs:16-123`
- Test: `Assets/Tests/Editor/HorrorEscalationTests.cs`

**Interfaces:**
- Produces: `ShipController.SetDriftIntensity(float intensity01)`
- Produces: `ShipController.DriftIntensity` (`float`, `0..1`)
- Produces: `public static float ComputeDriftTurnDegrees(float noiseSample01, float driftIntensity01, float maxDriftTorque, float deltaTime)`
- Produces: `public static float ComputeEffectiveHandlingMultiplier(float dreadLevel01, float minHandlingMultiplier)`

- [ ] **Step 1: Write the failing EditMode tests for drift math and steering dominance**

Add to `Assets/Tests/Editor/HorrorEscalationTests.cs`:
```csharp
using EchoesOfTheDeep.Controllers;

[Test]
public void ShipController_ComputeDriftTurnDegrees_CenteredAndBoundedBelowTurnAuthority()
{
    Assert.AreEqual(0f, ShipController.ComputeDriftTurnDegrees(0.5f, 1f, 25f, 0.02f), 0.0001f);
    Assert.AreEqual(0f, ShipController.ComputeDriftTurnDegrees(1.0f, 0f, 25f, 0.02f), 0.0001f);

    float maxDriftTurn = ShipController.ComputeDriftTurnDegrees(1.0f, 1f, 25f, 0.02f);
    float minEffectiveTurnTorque = 90f * 0.35f; // _turnTorque * _minHandlingMultiplier
    float playerTurnStep = minEffectiveTurnTorque * 0.02f;
    Assert.Less(Mathf.Abs(maxDriftTurn), playerTurnStep);
    Assert.AreEqual(-maxDriftTurn, ShipController.ComputeDriftTurnDegrees(0.0f, 1f, 25f, 0.02f), 0.0001f);
}
```

- [ ] **Step 2: Run EditMode tests to verify failure**

Run: `unity test . --mode EditMode --filter "EchoesOfTheDeep.Tests.HorrorEscalationTests" -- -nographics`
Expected: FAIL with compile error (`ComputeDriftTurnDegrees` does not exist).

- [ ] **Step 3: Implement Dread veering in `Assets/Scripts/Controllers/ShipController.cs`**

- Add `[Header("Dread Veering")]` serialized fields:
  - `_maxDriftTorque = 24f` (clamped at runtime to at most `0.65f * _turnTorque * _handlingMultiplier` when combining turn so player steering always wins)
  - `_driftFrequency = 0.45f`
  - `_minSpeedForDrift = 0.25f`
- Track private `_driftIntensity` (`0..1`) and `_driftSeed` (randomized in `Awake`).
- Add `public float DriftIntensity => _driftIntensity;` and `public void SetDriftIntensity(float intensity)` (`Mathf.Clamp01`).
- Add `public static float ComputeDriftTurnDegrees(float noiseSample01, float driftIntensity01, float maxDriftTorque, float deltaTime)` returning `((Mathf.Clamp01(noiseSample01) * 2f) - 1f) * Mathf.Max(0f, maxDriftTorque) * Mathf.Clamp01(driftIntensity01) * deltaTime`.
- In `ApplyPhysics()`, combine `steeringTurn` and `driftTurn` (only apply drift when `_driftIntensity > 0.001f` and horizontal speed `>= _minSpeedForDrift` or active throttle, capped below `0.65f * _turnTorque * _handlingMultiplier`) into a **single** `_rigidbody.MoveRotation(_rigidbody.rotation * Quaternion.Euler(0f, totalTurnDegrees, 0f))` call.

- [ ] **Step 4: Run EditMode tests to verify Task 2 passes**

Run: `unity test . --mode EditMode --filter "EchoesOfTheDeep.Tests.HorrorEscalationTests" -- -nographics`
Expected: PASS.

---

### Task 3: `DreadManager` (Accuracy-to-Dread Accumulation & System Coordination)

**Files:**
- Create: `Assets/Scripts/Managers/DreadManager.cs`
- Test: `Assets/Tests/Editor/HorrorEscalationTests.cs`

**Interfaces:**
- Consumes: `GameEvents.OnPaperAssembled`, `GameEvents.TriggerDreadChanged`, `ShipController.SetHandlingMultiplier`, `ShipController.SetDriftIntensity`
- Produces: `EchoesOfTheDeep.Managers.DreadManager` with `public static DreadManager Instance { get; private set; }`, `public float DreadLevel { get; }`, `public static float CalculateDreadDelta(float accuracy, float veryLowDelta, float lowDelta, float mediumDelta, float highDelta)`, `public static float ComputeHandlingForDread(float dreadLevel, float minHandlingMultiplier)`

- [ ] **Step 1: Write the failing EditMode tests for Dread tier mapping and clamping**

Add to `Assets/Tests/Editor/HorrorEscalationTests.cs`:
```csharp
using EchoesOfTheDeep.Core;
using EchoesOfTheDeep.Managers;

[Test]
public void DreadManager_CalculateDreadDelta_MatchesAccuracyTiersAndClamps()
{
    Assert.AreEqual(0.40f, DreadManager.CalculateDreadDelta(-0.5f, 0.40f, 0.25f, 0.12f, 0f), 0.0001f);
    Assert.AreEqual(0.40f, DreadManager.CalculateDreadDelta(0.249f, 0.40f, 0.25f, 0.12f, 0f), 0.0001f);
    Assert.AreEqual(0.25f, DreadManager.CalculateDreadDelta(0.25f, 0.40f, 0.25f, 0.12f, 0f), 0.0001f);
    Assert.AreEqual(0.12f, DreadManager.CalculateDreadDelta(0.60f, 0.40f, 0.25f, 0.12f, 0f), 0.0001f);
    Assert.AreEqual(0.00f, DreadManager.CalculateDreadDelta(0.90f, 0.40f, 0.25f, 0.12f, 0f), 0.0001f);
    Assert.AreEqual(0.00f, DreadManager.CalculateDreadDelta(1.50f, 0.40f, 0.25f, 0.12f, 0f), 0.0001f);
}

[Test]
public void DreadManager_OnPaperAssembled_AccumulatesAndClampsToOne()
{
    var go = new GameObject("TestDreadManager");
    try
    {
        var manager = go.AddComponent<DreadManager>();
        float lastEventValue = -1f;
        void Handler(float d) => lastEventValue = d;
        GameEvents.OnDreadChanged += Handler;
        try
        {
            GameEvents.TriggerPaperAssembled(0.10f); // +0.40 -> 0.40
            GameEvents.TriggerPaperAssembled(0.10f); // +0.40 -> 0.80
            GameEvents.TriggerPaperAssembled(0.10f); // +0.40 -> clamped 1.00
            Assert.AreEqual(1.0f, manager.DreadLevel, 0.0001f);
            Assert.AreEqual(1.0f, lastEventValue, 0.0001f);
        }
        finally
        {
            GameEvents.OnDreadChanged -= Handler;
        }
    }
    finally
    {
        Object.DestroyImmediate(go);
    }
}
```

- [ ] **Step 2: Run EditMode tests to verify failure**

Run: `unity test . --mode EditMode --filter "EchoesOfTheDeep.Tests.HorrorEscalationTests" -- -nographics`
Expected: FAIL with compile error (`DreadManager` not found).

- [ ] **Step 3: Implement `Assets/Scripts/Managers/DreadManager.cs`**

- Singleton `Instance` pattern matching `GameModeManager` (plus cleanup `if (Instance == this) Instance = null;` in `OnDestroy`).
- Serialized fields: `_shipController`, `_initialDread = 0f`, `_minHandlingMultiplier = 0.35f`, `_veryLowAccuracyDreadDelta = 0.40f`, `_lowAccuracyDreadDelta = 0.25f`, `_mediumAccuracyDreadDelta = 0.12f`, `_highAccuracyDreadDelta = 0.00f`.
- Subscribe to `GameEvents.OnPaperAssembled` in `OnEnable` (and call `ApplyDreadEffects()` in `Start` after resolving `_shipController` via `FindAnyObjectByType` fallback); unsubscribe in `OnDisable`.
- `CalculateDreadDelta` uses exact cutoffs `< 0.25f`, `< 0.60f`, `< 0.90f`, else `highDelta` after `Mathf.Clamp01(accuracy)`.
- `ComputeHandlingForDread` returns `Mathf.Lerp(1f, Mathf.Clamp(_minHandlingMultiplier, 0.2f, 1f), Mathf.Clamp01(dreadLevel))`.
- Apply both `_shipController.SetHandlingMultiplier(...)` and `_shipController.SetDriftIntensity(_dreadLevel)`, then call `GameEvents.TriggerDreadChanged(_dreadLevel)`.

- [ ] **Step 4: Run EditMode tests to verify Task 3 passes**

Run: `unity test . --mode EditMode --filter "EchoesOfTheDeep.Tests.HorrorEscalationTests" -- -nographics`
Expected: PASS.

---

### Task 4: `OceanAudioController` (Sea/Boat Loops, Dread-Scaled Periodic Dips, Peek Cue & Earrape)

**Files:**
- Create: `Assets/Scripts/Audio/OceanAudioController.cs`
- Test: `Assets/Tests/Editor/HorrorEscalationTests.cs`

**Interfaces:**
- Consumes: `GameEvents.OnDreadChanged`, `DreadManager.Instance?.DreadLevel`, optional `ShipController` velocity
- Produces: `EchoesOfTheDeep.Audio.OceanAudioController` with `public static OceanAudioController Instance { get; private set; }`, `public void PlayWatcherCue()`, `public void PlayEarrape()`, `public static void ComputeDipSettings(float dreadLevel01, float baseInterval, float minInterval, float baseDipVolume, float minDipVolume, out float interval, out float dipVolume)`

- [ ] **Step 1: Write the failing EditMode tests for dip math and null-clip safety**

Add to `Assets/Tests/Editor/HorrorEscalationTests.cs`:
```csharp
using EchoesOfTheDeep.Audio;

[Test]
public void OceanAudioController_ComputeDipSettings_ScalesAndClampsSafely()
{
    OceanAudioController.ComputeDipSettings(0f, 28f, 10f, 0.35f, 0.05f, out float iv0, out float vol0);
    OceanAudioController.ComputeDipSettings(1f, 28f, 10f, 0.35f, 0.05f, out float iv1, out float vol1);
    OceanAudioController.ComputeDipSettings(2f, 28f, 10f, 0.35f, 0.05f, out float ivOver, out float volOver);

    Assert.AreEqual(28f, iv0, 0.001f);
    Assert.AreEqual(0.35f, vol0, 0.001f);
    Assert.AreEqual(10f, iv1, 0.001f);
    Assert.AreEqual(0.05f, vol1, 0.001f);
    Assert.AreEqual(iv1, ivOver, 0.001f);
    Assert.AreEqual(vol1, volOver, 0.001f);
}

[Test]
public void OceanAudioController_PlayCueAndEarrape_DoNotThrowWithoutClips()
{
    var go = new GameObject("TestAudio");
    try
    {
        var audio = go.AddComponent<OceanAudioController>();
        Assert.DoesNotThrow(() => audio.PlayWatcherCue());
        Assert.DoesNotThrow(() => audio.PlayEarrape());
    }
    finally
    {
        Object.DestroyImmediate(go);
    }
}
```

- [ ] **Step 2: Run EditMode tests to verify failure**

Run: `unity test . --mode EditMode --filter "EchoesOfTheDeep.Tests.HorrorEscalationTests" -- -nographics`
Expected: FAIL with compile error (`OceanAudioController` not found).

- [ ] **Step 3: Implement `Assets/Scripts/Audio/OceanAudioController.cs`**

- Serialized `[Header("Audio Clips")]`: `_oceanAmbienceClip`, `_boatCreakClip`, `_watcherCueClip`, `_earrapeClip`.
- Serialized `[Header("Audio Sources (Optional)")]`: `_ambientSource`, `_boatCreakSource`, `_scareSource` (auto-created as child `AudioSource`s on `Awake` if null, with `spatialBlend = 0f`, `playOnAwake = false`).
- Serialized `[Header("Volume & Periodic Dip")]`: `_ambientBaseVolume = 0.7f`, `_boatMaxVolume = 0.5f`, `_dipBaseInterval = 28f`, `_dipMinInterval = 10f`, `_dipBaseVolumeMultiplier = 0.35f`, `_dipMinVolumeMultiplier = 0.05f`, `_dipDuration = 2.8f`, `_dipFadeSpeed = 4f`, `_earrapeVolume = 1f`.
- Subscribe to `GameEvents.OnDreadChanged` in `OnEnable`; unsubscribe and reset active dip state/volumes in `OnDisable`.
- In `Update()`, update ambient dip state machine (`dipTimer`, `dipRemaining`, `currentDipMultiplier` smoothly moved toward target) and modulate `_boatCreakSource.volume` by ship speed if `_boatCreakClip != null`.
- `PlayWatcherCue()`: plays `_watcherCueClip` via `_scareSource.PlayOneShot` if non-null.
- `PlayEarrape()`: immediately stops/mutes `_ambientSource` and `_boatCreakSource` and locks out dips (`_isScareLocked = true`), plays `_earrapeClip` via `_scareSource.PlayOneShot(_earrapeClip, Mathf.Clamp01(_earrapeVolume))` if non-null (logs warning if clip missing so testing stays clear).

- [ ] **Step 4: Run EditMode tests to verify Task 4 passes**

Run: `unity test . --mode EditMode --filter "EchoesOfTheDeep.Tests.HorrorEscalationTests" -- -nographics`
Expected: PASS.

---

### Task 5: `CornerWatcherUI` (Canvas Corner Peek, Opposite-Direction Escape & Earrape-Quit)

**Files:**
- Create: `Assets/Scripts/UI/CornerWatcherUI.cs`
- Test: `Assets/Tests/Editor/HorrorEscalationTests.cs`

**Interfaces:**
- Consumes: `GameEvents.OnDreadChanged`, `GameEvents.OnGameModeChanged`, `GameModeManager.Instance`, `PaperAssemblyController.Instance`, `ShipController.SetControl`, `OceanAudioController.PlayWatcherCue` / `PlayEarrape`
- Produces: `EchoesOfTheDeep.UI.CornerWatcherUI` with:
  - `public enum WatcherState { Hidden, Peeking, ScareQuitting }`
  - `public WatcherState CurrentState { get; }`
  - `public static Vector2 ProjectWorldVelocityToScreen(Vector3 worldVelocity, Vector3 camRight, Vector3 camForward, Vector3 camUp)`
  - `public static Vector2 ComputeCornerStep(Vector2 currentOffsetFromCorner, Vector2 screenVelocity, Vector2 cornerDirection, float escapeSlideSpeed, float pullBackSpeed, float maxInwardInset, float deltaTime)`
  - `public static bool IsPushedOffscreen(Vector2 currentOffsetFromCorner, Vector2 cornerDirection, float offscreenDistance)`
  - `public static void ComputeSpawnAndTimeout(float dreadLevel01, float baseChance, float maxChance, float baseEscapeSeconds, float minEscapeSeconds, out float spawnChance, out float escapeSeconds)`

- [ ] **Step 1: Write the failing EditMode tests for top-down projection, opposite escape vs toward pull-in, off-screen bounds, and mode safety**

Add to `Assets/Tests/Editor/HorrorEscalationTests.cs`:
```csharp
using EchoesOfTheDeep.Core;

[Test]
public void CornerWatcherUI_TopDownCameraProjection_FallsBackToCamUpOnXZ()
{
    // Mirrors test.unity Main Camera rotation Euler(90, 0, 0): right=(1,0,0), forward=(0,-1,0), up=(0,0,1)
    Vector2 screenVel = CornerWatcherUI.ProjectWorldVelocityToScreen(
        new Vector3(-3f, 0f, -5f),
        Vector3.right,
        Vector3.down,
        Vector3.forward);

    Assert.AreEqual(-3f, screenVel.x, 0.001f);
    Assert.AreEqual(-5f, screenVel.y, 0.001f);
}

[Test]
public void CornerWatcherUI_SteerOppositePushesOffscreen_SteerTowardClampsInward()
{
    Vector2 topRight = new Vector2(1f, 1f).normalized;
    Vector2 offset = new Vector2(-120f, -120f); // tucked inside top-right corner

    // Steer opposite (down-left) moves offset outward toward/past (0,0) -> positive along cornerDir
    for (int i = 0; i < 40; i++)
    {
        offset = CornerWatcherUI.ComputeCornerStep(offset, new Vector2(-6f, -6f), topRight, 60f, 30f, 180f, 0.05f);
    }
    Assert.IsTrue(CornerWatcherUI.IsPushedOffscreen(offset, topRight, 40f));

    // Steer toward (up-right) pulls inward but clamps within maxInwardInset (never crosses screen center)
    Vector2 inward = new Vector2(-120f, -120f);
    for (int i = 0; i < 60; i++)
    {
        inward = CornerWatcherUI.ComputeCornerStep(inward, new Vector2(6f, 6f), topRight, 60f, 30f, 180f, 0.05f);
    }
    Assert.IsFalse(CornerWatcherUI.IsPushedOffscreen(inward, topRight, 40f));
    Assert.LessOrEqual(inward.magnitude, 180.01f);
}

[Test]
public void CornerWatcherUI_LeavingSailingMode_CancelsPeekingImmediately()
{
    var go = new GameObject("TestCornerWatcher");
    try
    {
        var watcher = go.AddComponent<CornerWatcherUI>();
        watcher.ForcePeekForTest(0);
        Assert.AreEqual(CornerWatcherUI.WatcherState.Peeking, watcher.CurrentState);

        GameEvents.TriggerGameModeChanged(GameMode.OnFoot);
        Assert.AreEqual(CornerWatcherUI.WatcherState.Hidden, watcher.CurrentState);
    }
    finally
    {
        Object.DestroyImmediate(go);
    }
}
```

- [ ] **Step 2: Run EditMode tests to verify failure**

Run: `unity test . --mode EditMode --filter "EchoesOfTheDeep.Tests.HorrorEscalationTests" -- -nographics`
Expected: FAIL with compile error (`CornerWatcherUI` not found).

- [ ] **Step 3: Implement `Assets/Scripts/UI/CornerWatcherUI.cs`**

- Serialized references: `_watcherImage` (`UnityEngine.UI.Image`), `_shipController`, `_audioController`, `_canvasRect` (falls back to parent `Canvas` `RectTransform`). Ensure `_watcherImage.raycastTarget = false` on init so it never intercepts puzzle or pointer clicks.
- Serialized tuning:
  - Spawn check: `_checkInterval = 4f`, `_postEscapeCooldown = 12f`, `_baseSpawnChance = 0.04f`, `_maxSpawnChance = 0.30f`
  - Escape & Timeout: `_baseEscapeSeconds = 7.5f`, `_minEscapeSeconds = 4.5f`, `_peekInsetPixels = 110f`, `_maxInwardInsetPixels = 175f`, `_offscreenPushMargin = 90f`, `_escapeSlideSpeed = 55f`, `_pullBackSpeed = 25f`, `_minMoveThreshold = 0.4f`
  - Scare & Quit: `_quitDelaySeconds = 1.6f`, `_scareShakeMagnitude = 28f`, `_scareFullSize = new Vector2(900f, 900f)`
- Corner anchoring: store `_currentCornerIndex` (`0..3`), set `RectTransform` anchor/pivot cleanly to that corner (`(0,1)`, `(1,1)`, `(0,0)`, `(1,0)`), track `_offsetFromCorner` (`Vector2`) starting at `-cornerDir * _peekInsetPixels` and move via `ComputeCornerStep` along `cornerDir` (so projection `dot(offset, cornerDir)` cleanly measures inward `< 0` vs off-screen `>= offscreenDistance`).
- Project `shipRigidbody.linearVelocity` onto `(camRight, camForward/Up fallback on XZ)`.
- Gate `Peeking` & spawn checks strictly on `GameMode.Sailing` AND `PaperAssemblyController.Instance?.IsOpen != true`. If `GameEvents.OnGameModeChanged` fires with non-`Sailing` or `PaperAssemblyController.IsOpen` becomes true while `Peeking`, immediately call `ResetToHidden(startCooldown: false)`.
- `OnDisable()` stops active quit coroutine and calls `ResetToHidden(false)`.
- When countdown hits `0`: transition to `ScareQuitting`, lock `ShipController.SetControl(false)` + disable all active `InteractionDetector`s, center & enlarge/shake `_watcherImage` if present, call `_audioController?.PlayEarrape()`, wait `_quitDelaySeconds` via `WaitForSecondsRealtime`, then execute `#if UNITY_EDITOR UnityEditor.EditorApplication.isPlaying = false; #else Application.Quit(); #endif`.
- Expose `internal void ForcePeekForTest(int cornerIndex)` (or `#if UNITY_EDITOR` / `public` test helper cleanly marked) for deterministic EditMode mode-transition testing.

- [ ] **Step 4: Run full EditMode test suite and `dotnet build`**

Run:
1. `unity test . --mode EditMode --filter "EchoesOfTheDeep.Tests.HorrorEscalationTests" -- -nographics`
2. `dotnet build Assembly-CSharp.csproj --no-restore`
Expected: All tests in `HorrorEscalationTests` PASS, and `dotnet build Assembly-CSharp.csproj --no-restore` succeeds with 0 errors and 0 warnings (after `unity test` regenerates `.csproj` with the new `.cs` files).

---

## Self-Review Results (Checked Inline)
- **Spec Coverage:** Covers updated `PaperAssemblyController` ranges (`0-25%`, `25-60%`, `60-90%`, `90-100%`), `DreadManager` escalation (`1 - accuracy` tier mapping), `ShipController` handling + single-`MoveRotation` Perlin drift, `OceanAudioController` sea/boat loops + Dread-scaled periodic dips + peek cue + earrape, `CornerWatcherUI` Canvas corner spawn + opposite-direction steer dismissal + mode safety + earrape-then-quit.
- **Type & Signature Consistency:** `GameEvents.OnDreadChanged` / `TriggerDreadChanged`, `ShipController.SetDriftIntensity`, `DreadManager.CalculateDreadDelta`, `OceanAudioController.PlayWatcherCue` / `PlayEarrape`, and `CornerWatcherUI.WatcherState` match across all tasks.
- **Review Focus Coverage:** All 5 failure modes have explicit unit tests in `Assets/Tests/Editor/HorrorEscalationTests.cs`.

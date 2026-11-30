# Design Spec: Audio, Accuracy-Driven Dread Escalation & Corner Watcher

**Date:** 2026-11-29  
**Project:** *Echoes of the Endless Deep* (Unity 6 `6000.5.8f1`, URP, New Input System)  
**Target Scene:** `Assets/Scenes/test.unity`

---

## 1. Intent & Why
Make the sailing loop feel tense and psychological rather than safe and silent:
- Add spatial/ambient sound with unnerving periodic volume dips so the ocean feels suffocating and unstable.
- Connect puzzle performance directly to horror escalation (**Direction A**: lower assembly accuracy increases Dread), making the boat harder to control and more prone to drifting off course.
- Introduce a rare "Someone Is Watching" threat at the corner of the screen during sailing that forces the player to steer away before a short fuse triggers an earrape scare and quits the game.

## 2. Goals, Non-Goals & Anti-Goals

### Goals
1. **Updated Accuracy Tiers in `PaperAssemblyController`:**
   - Update `GetAccuracyPhrase(float accuracy)` intervals to:
     - `0% – 25%` (`accuracy < 0.25f`) -> `_tierVeryLowMessage`
     - `25% – 60%` (`accuracy < 0.60f`) -> `_tierLowMessage`
     - `60% – 90%` (`accuracy < 0.90f`) -> `_tierMediumMessage`
     - `90% – 100%` (`accuracy >= 0.90f`) -> `_tierHighMessage`
2. **Dread Escalation (`DreadManager`) Driven by Accuracy:**
   - Listen to `GameEvents.OnPaperAssembled(float accuracy)` and increase persistent `_dreadLevel` in `[0f, 1f]` inversely with accuracy (lower accuracy tier = larger Dread increase; `90–100%` adds minimal/zero penalty).
   - Drive three concrete consequences from `_dreadLevel`:
     1. **Ship handling & veering (`ShipController`):** Reduce `_handlingMultiplier` (within a survivable floor) and apply smooth pseudo-random yaw drift (`PerlinNoise`) so the boat periodically pulls off course.
     2. **Periodic audio dips (`OceanAudioController`):** Periodically duck ambient ocean/boat audio volume down briefly and recover; higher Dread makes dips more frequent and deeper.
     3. **Corner Watcher pressure (`CornerWatcherUI`):** Higher Dread increases spawn chance at screen corners and shortens the escape timer.
3. **Audio System (`OceanAudioController`):**
   - Manage looping ocean ambience, optional boat movement/creak audio, periodic audio dips, subtle Watcher peek cue, and the full-scale earrape scare clip.
4. **Corner Watcher & Crash-Out (`CornerWatcherUI` - Approach 1: Canvas UI Overlay):**
   - Low base chance while `GameMode == GameMode.Sailing` to peek in from one of the 4 screen corners as a UI `Image` (`raycastTarget = false`).
   - Player dismisses it by steering the boat in the **opposite world direction** of that corner until the sprite slides off-screen.
   - If it remains on screen when its timer hits zero: trigger earrape audio + brief scare jitter/flash, lock controls, wait for the scare beat to finish, then close the application (`Application.Quit()`, or stop Play Mode in Unity Editor).

### Non-Goals
- Generating `.wav`/`.mp3` audio clips or drawing the Watcher sprite (user will supply/assign clips and sprite in Inspector; scripts must handle empty clip/sprite slots safely without errors).
- `AudioMixer` asset creation or 3D world-space Watcher pathing/island avoidance (explicitly deferred in favor of Approach 1).
- Non-Euclidean doorways, lantern fuel/sanity meters, or full 7-island progression content.

### Anti-Goals
- **Unfair/un-escapable deaths:** Never allow `_handlingMultiplier` + drift torque to overpower player steering, and never make the escape timer shorter than the boat needs to reverse/turn and slide the sprite off-screen.
- **Unrecoverable state across modes:** Never keep the Watcher countdown ticking while `GameMode == GameMode.OnFoot` or while `PaperAssemblyController.IsOpen` is true.
- **Hardware-unsafe audio clipping:** Keep scare `AudioSource` within Unity's valid `[0, 1]` gain ceiling (relying on clip mastering/distortion + preceding ambient dip for shock rather than out-of-range gain).

---

## 3. Constraints (Grounded in Existing Codebase)
- `GameEvents.cs` already defines `OnPaperAssembled(float accuracy)` and `OnGameModeChanged(GameMode mode)`.
- `PaperAssemblyController.ConfirmAssembly()` closes the puzzle and invokes `GameEvents.TriggerPaperAssembled(accuracy)`.
- `ShipController` already implements `_handlingMultiplier` (`[0.2f, 1f]`) inside `ApplyPhysics()` (`FixedUpdate`), with `SetHandlingMultiplier(float)`.
- `test.unity` has `Directional Light` intensity `0.02`, linear fog, and an existing `Canvas` (`PaperBoardPanel` sibling). Rendering the Watcher as a UI `Image` on `Canvas` keeps it visible regardless of world lighting/fog.
- `Assets/` currently contains zero audio files and no Watcher sprite asset.
- Unity 6 verification rules (`AGENTS.md` / `WORKFLOW.md`) apply: `[SerializeField] private` fields, `OnDisable` cleanup, `dotnet build Assembly-CSharp.csproj`, and unit/assertion checks for non-trivial math/state logic.

---

## 4. Approaches Considered & Chosen Approach
- **Approach 1 (Chosen): Canvas UI Corner Watcher + Direct `AudioSource` Control + Central `DreadManager`.**
  - *Why chosen:* Immune to dark scene lighting (`0.02`) and fog; escape speed is directly tunable against sluggish boat handling so Liveness holds at max Dread; minimal Unity Editor setup without requiring an `AudioMixer` asset or Unlit 3D material setup.
- **Approach 2 (Rejected): World-Space 3D Sprite anchored at camera viewport corner + `AudioMixer`.**
  - *Trade-off:* True 3D camera parallax, but risks overlapping islands/lighting/fog issues and requires tighter coupling between boat reverse acceleration and viewport edge distance.

---

## 5. Architecture & Behavior Details

### 5.1 `PaperAssemblyController` (`Assets/Scripts/UI/PaperAssemblyController.cs`)
- Update `GetAccuracyPhrase(float accuracy)` boundaries to exact `[0, 0.25)`, `[0.25, 0.60)`, `[0.60, 0.90)`, `[0.90, 1.00]` (`< 0.25f`, `< 0.60f`, `< 0.90f`, else `_tierHighMessage`).
- Update/keep Inspector feedback defaults appropriate for the 4 tiers (existing fields remain `[SerializeField]`).

### 5.2 `DreadManager` (`Assets/Scripts/Managers/DreadManager.cs`)
- Holds `_dreadLevel` (`[0f, 1f]`), starting at `_initialDread` (default `0f`).
- Subscribes to `GameEvents.OnPaperAssembled` in `OnEnable`, unsubscribes in `OnDisable`.
- Maps incoming `accuracy` through the 4 user-defined ranges to Dread delta (serialized fields, e.g., `90–100%`: `0f`, `60–90%`: `0.12f`, `25–60%`: `0.25f`, `0–25%`: `0.40f`), clamped to `[0f, 1f]`.
- Exposes read-only `DreadLevel` and fires `GameEvents.TriggerDreadChanged(_dreadLevel)` (or pushes directly to serialized/found `ShipController`, `OceanAudioController`, `CornerWatcherUI` references).
- Configures `ShipController` handling (`Lerp(1f, _minHandlingMultiplier, _dreadLevel)`, with `_minHandlingMultiplier` e.g. `0.35f`) and drift intensity (`_dreadLevel`).

### 5.3 `ShipController` (`Assets/Scripts/Controllers/ShipController.cs`)
- Add `[Header("Dread Veering")]` serialized tuning: `_maxDriftTorque` (must remain strictly weaker than `_turnTorque * _minHandlingMultiplier` so the player always maintains net steering authority), `_driftFrequency`, and `_minSpeedForDrift` (optional small ambient drift even at low speed vs scaling when moving).
- Add `SetDriftIntensity(float intensity01)` (clamped `[0f, 1f]`).
- In `ApplyPhysics()`, when `_isControlled` and `_driftIntensity > 0.001f`, compute smooth signed drift using `(Mathf.PerlinNoise(Time.time * _driftFrequency, _driftSeed) * 2f - 1f)` and combine it with player steering into a single `_rigidbody.MoveRotation(...)` call around `Y` (so steering and drift never overwrite each other in the same `FixedUpdate`).

### 5.4 `OceanAudioController` (`Assets/Scripts/Managers/OceanAudioController.cs`)
- Owns serialized `AudioSource` references (or auto-creates child `AudioSource`s cleanly if unassigned) for:
  - `_ambientSource` (looping ocean/wind, 2D)
  - `_boatCreakSource` (optional looping movement/creak, volume modulated by boat speed)
  - `_scareSource` (one-shot Watcher peek cue & earrape clip, immune to ambient dips)
- **Periodic Audio Dip:**
  - Timer checks in `Update` when active; interval shrinks and dip depth increases as `DreadLevel` grows (e.g., interval `28s -> 10s`, dipped ambient multiplier `0.35 -> 0.05` for `2s–4s`, smooth lerp down and back up).
  - Never triggers dip during earrape/quit sequence; resets cleanly in `OnDisable()`.
- **Earrape:**
  - Plays `_earrapeClip` (if assigned) at `_earrapeVolume` (`1f`) and optionally mutes `_ambientSource` right before/during the hit for maximum contrast.

### 5.5 `CornerWatcherUI` (`Assets/Scripts/UI/CornerWatcherUI.cs`)
- Lives on `Canvas` with a child/target `RectTransform` + `Image` (`raycastTarget = false`), hidden by default.
- **State Machine:** `Hidden` -> `Peeking` -> `ScareQuitting`.
- **Spawn Rules (`Hidden` state):**
  - Only evaluates spawn checks when `GameModeManager.Instance.CurrentMode == GameMode.Sailing` and `PaperAssemblyController.Instance?.IsOpen != true` and `_shipRigidbody != null`.
  - Enforces a post-escape cooldown (e.g., `10s–15s`) so it cannot chain-spawn immediately.
  - Every check tick (e.g., every `4s`), rolls probability `Lerp(_baseSpawnChance, _maxSpawnChance, dreadLevel)` (e.g., `0.04` at low dread up to `0.30` at max dread).
  - Picks one of the 4 screen corners (`(-1,+1)`, `(+1,+1)`, `(-1,-1)`, `(+1,-1)`), places sprite tucked neatly inside that corner (visible portion inside screen), starts countdown `Lerp(_baseEscapeTime, _minEscapeTime, dreadLevel)` (e.g., `7.5s -> 4.5s`), and plays subtle `_watcherCueClip`.
- **Steer-Away Resolution (`Peeking` state):**
  - Each frame: read boat horizontal velocity `velXZ` and project onto camera screen axes (`Camera.main.transform.right` on XZ for horizontal, and `Camera.main.transform.up` on XZ — falling back to `forward` if pitched shallow — for vertical, since `test.unity`'s camera is straight top-down at `(90, 0, 0)`).
  - `awayDir = -cornerDir.normalized` (moving opposite to the corner).
  - `escapeAlignment = Vector2.Dot(screenVel, awayDir)`:
    - When `escapeAlignment > _minMoveSpeed`, slide the sprite **toward/past the corner edge** (`cornerDir * escapeAlignment * _slideSpeedMultiplier * Time.deltaTime`), pushing it off-screen!
    - When steering *toward* the corner (`escapeAlignment < 0`), gently pull it slightly inward (clamped to an inner peek limit so it stays in that corner quadrant and doesn't cover the center boat).
  - When sprite center/rect moves past the corner's off-screen threshold (`offscreenMargin`), return to `Hidden` and enter cooldown.
  - **Mode Interrupt Safety:** If `GameMode` switches to `OnFoot` or `PaperAssemblyController.IsOpen` becomes true while `Peeking`, immediately reset to `Hidden` (no earrape penalty when off the boat).
- **Timeout & Quit (`ScareQuitting` state):**
  - When countdown hits `0`:
    1. Lock `ShipController.SetControl(false)` and disable `InteractionDetector`s.
    2. Expand/shake Watcher sprite violently across screen center (if sprite assigned) + trigger `OceanAudioController.PlayEarrape()`.
    3. Wait `_quitDelaySeconds` (e.g., `1.6s` realtime) in coroutine.
    4. Quit game (`Application.Quit()`, `#if UNITY_EDITOR` stops Play Mode).

---

## 6. What's Left to the Builder (Implementation & Editor Handover Scope)
- Exact serialized default numbers (`_driftFrequency`, `_baseSpawnChance`, `_slideSpeedMultiplier`, `_quitDelaySeconds`) tuned cleanly for `test.unity` camera/boat speeds.
- EditMode unit tests (or lightweight test assembly) verifying:
  - `PaperAssemblyController.GetAccuracyPhrase` exact boundaries (`0.249f`, `0.25f`, `0.599f`, `0.60f`, `0.899f`, `0.90f`).
  - `DreadManager` tier accumulation & clamping (`[0, 1]`).
  - `CornerWatcherUI` pure screen-escape direction / off-screen threshold math.
- Unity Editor handover checklist for attaching `DreadManager`, `OceanAudioController`, `CornerWatcherUI` on `Canvas`, assigning `AudioClip`s and the Watcher `Sprite` once the user creates/imports them, and configuring `EditorBuildSettings` if needed.

# Unity 6 & Ponytail Development Guidelines

## 1. Ponytail Mode (`full`, Default)

Solve the whole problem with the least new code. Keep edits minimal and complete; never sacrifice correctness, edge cases, lifecycle safety, or Unity verification.

### Before Writing Code
1. **Intent Gate (Discuss Before Coding):** Treat brainstorming, architectural questions, or *"tôi nghĩ là..."* as design discussion only — analyze trade-offs and propose options with **zero code** until the user explicitly confirms implementation.
2. **Read & Scope First:** Read the task and every file it touches. Grep callers and listeners (`GameEvents`, `IInteractable`, shared managers) and check `.unity`, `.meta`, and `ProjectSettings` directly before editing seams.

### Smallest Complete Change
Stop at the first option that fully works:
1. **Does it need to exist?** Skip unrequested features, options, and "for later" flexibility.
2. **Already in `Assets/Scripts/`?** Reuse existing components, events, and patterns.
3. **Unity / C# / installed packages?** Use Unity 6, C# stdlib, or installed UPM packages (`URP`, `InputSystem`, `Cinemachine`, `AI Navigation`, `uGUI`, `Test Framework`) before writing custom scaffolding or adding dependencies.
4. **Minimal clear code:** Prefer deleting dead code over adding wrappers. Keep existing structure (`Assets/Scripts/*`, `[SerializeField] private`, `GameEvents`, `IInteractable`); do not create interfaces, wrappers, factories, or ScriptableObjects for a single implementation.
5. **Comments & Debt:** Comment only the non-obvious *why* in one line. Mark deliberate simplifications with a known limit as `// shortcut: <ceiling>, <when to upgrade>` (harvestable via `/ponytail-debt`).
6. **Never Cut:** Input/trust-boundary validation, null/lifecycle guards, security, accessibility, user-requested behavior, or the Unity 6 verification gates below.

---

## 2. Unity Skills & CLI Workflow

All official Unity skills from `https://github.com/Unity-Technologies/skills` are installed in `.agents/skills/`.

1. **Check skills first:** Before any Unity domain task, find the matching skill in `.agents/skills/`.
2. **Read on demand:** Read its `SKILL.md` (and needed `references/` files) and follow its instructions and checks.
3. **Use Unity CLI:** When a Unity Editor is open or CLI inspection helps, use `unity.exe` (`unity status`, `unity command`, etc.) instead of blind edits.

### Available Skills Index
- **Physics:** `fix-3d-physics-collisions`, `create-2d-physics`
- **AI & Navigation:** `initialize-ai-navigation`
- **Rendering & Shaders:** `urp-postprocessing`, `migrate-birp-to-urp`, `shader-graph-create-custom-node`, `validate-urp-render-graph-renderer-feature`
- **2D & Sprites:** `create-tile-palette-or-rule-tiles`, `configure-2d-pixel-perfect`, `manage-sprite-atlas`, `sprite-editor`, `sprite-segment-3x3grid`
- **UI:** `create-ui`
- **Audio:** `optimize-audio`, `route-audio-to-mixer-groups`
- **Game Loop & Polish:** `craft-game-floors`
- **Optimization & Diagnostics:** `project-auditor-fixes`, `optimize-text-mesh-pro`, `optimize-web`
- **Editor & Packages:** `unity-cli`, `unity-pipeline`, `unity-package-management`, `generate-editor-search-query`, `build-gtk`
- **Multiplayer, LiveOps & Telemetry:** `build-multiplayer-game`, `setup-vivox-voice-chat`, `build-live-game`, `implement-in-app-purchases`, `levelplay-unity-integration`, `instrument-game-telemetry`
- **Assets, Build & XR:** `localize-unity-project`, `import-and-optimize-cad-models`, `manage-cloud-build`, `create-xr`, `new-unity-project`

---

## 3. Unity 6 Formal Verification Rule

### Six Verification Properties (Stateful Systems & Interactions)
Before writing or editing gameplay state machines, controllers, UI puzzles, or interaction scripts (`GameModeManager`, `InteractionDetector`, `DockableIsland`, `PaperAssemblyController`, etc.), verify:
1. **State:** Exact active states and coexisting components per state (controllers, colliders, UI panels, detectors in `Sailing` vs `OnFoot` vs `PuzzleOpen`).
2. **Transitions:** Every enter/exit trigger and what must turn **off** in the same frame when another turns **on** (e.g., disable inactive detectors immediately to prevent same-frame double-toggles; reset transient state in `OnDisable`).
3. **Preconditions:** Guard actions before execution (e.g., `texture.isReadable` before `alphaHitTestMinimumThreshold`; active mode check before `Interact()`; `Canvas.ForceUpdateCanvases()` before reading `RectTransform.rect`).
4. **Postconditions:** Cleanup and restoration immediately after completion (e.g., clear/hide `_feedbackText` on `ClosePuzzle()`; re-enable player colliders/controls after `DetachFromBoat()`).
5. **Invariants:** Properties that must hold in all reachable states:
   - *Single Active Target:* Input actions affect at most one target at a time, with key conflicts (`E` interact vs `Q`/`E` rotate) explicitly locked out.
   - *Transform & Physics Isolation:* Never parent clean UI/character sprites under non-uniformly scaled parents (`worldPositionStays = true`) causing shear; disable all `Collider` components (`GetComponents<Collider>()`) when attaching non-parented characters to a dynamic `Rigidbody`.
   - *Unity 6 URP / Input Invariants:* Check `activeInputHandler` (`InputSystemUIInputModule` when Input System only); custom URP lit shaders must support Forward+ (`_CLUSTER_LIGHT_LOOP` + `LIGHT_LOOP_BEGIN`), and stylized surfaces must avoid high-frequency world-space quantization (`floor`) that aliases into pixel static.
6. **Liveness:** Confirm the player can never get soft-locked (e.g., overlapping draggable UI pieces stay reachable via Right-Click send-to-back and spaced scatter; no dead-end state transitions).

### Seams & Build Verification Gate
- **Check Seams:** Trace caller and callee order-of-execution in the same frame whenever editing `GameEvents`, `IInteractable`, or shared managers.
- **Verify & Report:** Run `dotnet build Assembly-CSharp.csproj` after the final C# edit (note if new `.cs` files await Unity Editor `.csproj` regeneration) and leave a small test or `Debug.Assert`/self-check for new non-trivial logic where practical. End replies concisely with what was skipped or not checked (e.g., Play Mode), any risk the user must know, and the `WORKFLOW.md` Handover Checklist when Editor steps are needed.

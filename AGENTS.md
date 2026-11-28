# Unity Skills & Development Guidelines

## Unity Skills Rule
All official Unity skills from `https://github.com/Unity-Technologies/skills` are installed in `.agents/skills/`.

### Mandatory Workflow
1. **Search for relevant skills first**: Whenever assigned any game development task (physics, AI/navigation, rendering/URP, UI, audio, optimization, build, editor tooling, etc.), ALWAYS check `.agents/skills/` for a relevant skill matching the task.
2. **Read and apply on demand**: Read the skill's `SKILL.md` (and any related `references/` files) and follow its instructions, recipes, and verification steps.
3. **Use the Unity CLI**: The Unity CLI (`unity.exe`) is available. Use `unity command`, `unity status`, etc., to drive the open Unity Editor, run tests, or inspect scene objects when applicable instead of blind edits.

### Available Skills Index
- **Physics**:
  - `fix-3d-physics-collisions`: 3D PhysX collisions, triggers, raycasts, MeshCollider.
  - `create-2d-physics`: 2D Physics Core & Rigidbody2D.
- **AI & Navigation**:
  - `initialize-ai-navigation`: NavMesh surfaces, agents, obstacles, patrol routes, links.
- **Rendering & Graphics**:
  - `urp-postprocessing`: Volume framework, bloom, tonemapping, color grading, DoF.
  - `migrate-birp-to-urp`: Transitioning Built-in RP assets/materials to URP.
  - `shader-graph-create-custom-node`: HLSL custom nodes in Shader Graph via reflection.
  - `validate-urp-render-graph-renderer-feature`: Unity 6 Render Graph ScriptableRendererFeature review.
- **2D & Sprites**:
  - `create-tile-palette-or-rule-tiles`: Tile palettes, Rule Tiles, connected tiles.
  - `configure-2d-pixel-perfect`: Retro / pixel art camera alignment in URP/Built-in.
  - `manage-sprite-atlas`: SpriteAtlas master/variant configuration & packing.
  - `sprite-editor`: Slicing, pivots, borders via script.
  - `sprite-segment-3x3grid`: Analyzing sprite color/structure distribution.
- **UI & Input**:
  - `create-ui`: Menus, HUDs, editor windows across UI Toolkit, uGUI, or IMGUI.
- **Audio**:
  - `optimize-audio`: Memory, CPU, load types, sample rates, mono conversion.
  - `route-audio-to-mixer-groups`: AudioSource routing and mixer classification.
- **Game Loops & Polish**:
  - `craft-game-floors`: Core game loop, juice, sound, menus, polish, game feel.
- **Optimization & Diagnostics**:
  - `project-auditor-fixes`: Scan and fix project issues with Project Auditor.
  - `optimize-text-mesh-pro`: Font asset atlases, memory, fallbacks, SDF quality.
  - `optimize-web`: WebGL/WebGPU download and runtime performance.
- **Editor Tooling & Management**:
  - `unity-cli`: Command-line management, open editor control, scripting API lookup.
  - `unity-pipeline`: Driving and inspecting running Editor via com.unity.pipeline.
  - `unity-package-management`: Managing UPM packages from outside the Editor.
  - `generate-editor-search-query`: Unity Search queries inside the Editor.
  - `build-gtk`: Graph Toolkit editors and state machines (Unity 6.6+).
- **Multiplayer, LiveOps & Services**:
  - `build-multiplayer-game`: Netcode, matchmaking, sync, lag/desync troubleshooting.
  - `setup-vivox-voice-chat`: In-game voice and text chat.
  - `build-live-game`: Unity Gaming Services (Auth, Cloud Code, Leaderboards, Remote Config).
  - `implement-in-app-purchases`: In-App Purchases, subscriptions, receipt validation.
  - `levelplay-unity-integration`: LevelPlay ad mediation (interstitial, rewarded, banner).
  - `instrument-game-telemetry`: Insights Events game analytics and event instrumentation.
- **Localization & Assets**:
  - `localize-unity-project`: Unity Localization package, tables, CJK fonts.
  - `import-and-optimize-cad-models`: Pixyz Asset Transformer Toolkit for CAD/point clouds.
  - `manage-cloud-build`: Unity Build Automation targets and troubleshooting.
  - `create-xr`: OpenXR and XR Rig setup.
  - `new-unity-project`: Paved path for starting a new Unity game.

---

## Unity 6 Formal Verification Rule (Adapted from 100x)

### 1. Discuss Before Coding (Intent Gate)
- Treat brainstorming, architectural questions, or *"tôi nghĩ là..."* as design discussion only: analyze trade-offs and propose options, writing **zero code** until the user explicitly confirms implementation.

### 2. Six Verification Properties (Required for Stateful Systems & Interactions)
Before writing or modifying gameplay state machines, controllers, UI puzzles, or interaction scripts (`GameModeManager`, `InteractionDetector`, `DockableIsland`, `PaperAssemblyController`, etc.), verify these six concrete properties:
1. **State:** List exact active states and coexisting components per state (e.g., which controllers, colliders, UI panels, and `InteractionDetector`s are active in `Sailing` vs `OnFoot` vs `PuzzleOpen`).
2. **Transitions:** Define every trigger entering/exiting a state and what must turn **off** in the same frame when another turns **on** (e.g., disable inactive detectors immediately to prevent same-frame double-toggles; clear/reset transient state on `OnDisable`).
3. **Preconditions:** Guard every action before execution (e.g., check `texture.isReadable` before setting `alphaHitTestMinimumThreshold`; validate active mode before `Interact()`; verify `Canvas.ForceUpdateCanvases()` before reading `RectTransform.rect`).
4. **Postconditions:** Guarantee cleanup and restoration immediately after an action completes (e.g., clear/hide `_feedbackText` on `ClosePuzzle()`; re-enable player colliders/controls after `DetachFromBoat()`).
5. **Invariants:** State properties that must hold across all reachable states:
   - *Single Active Target:* Input actions (drag, rotate, interact) affect at most one target at a time, with key conflicts (`E` interact vs `Q`/`E` rotate) explicitly locked out.
   - *Transform & Physics Isolation:* Never parent clean UI/character sprites under non-uniformly scaled parents (`worldPositionStays = true`) causing shear; disable all `Collider` components (`GetComponents<Collider>()`) when attaching non-parented characters to a dynamic `Rigidbody`.
   - *Unity 6 URP / Input Invariants:* Check `activeInputHandler` (`InputSystemUIInputModule` when Input System only); custom URP lit shaders must support Forward+ (`_CLUSTER_LIGHT_LOOP` + `LIGHT_LOOP_BEGIN`), and stylized surfaces must avoid high-frequency world-space quantization (`floor`) that aliases into pixel static.
6. **Liveness:** Confirm the player can never become stuck or soft-locked (e.g., overlapping draggable UI pieces stay reachable via Right-Click send-to-back and spaced scatter; no progress-blocking dead ends).

### 3. Seams & Build Verification Gate
- **Check Seams:** Whenever editing `GameEvents`, `IInteractable`, or shared managers, trace both caller and callee order-of-execution in the same frame and verify scene/prefab settings (`.unity`, `.meta`, `ProjectSettings.asset`) directly instead of assuming defaults.
- **Verify Before Reporting:** Run `dotnet build Assembly-CSharp.csproj` after the final C# edit (noting if newly created `.cs` files await Unity Editor `.csproj` regeneration) and provide the `WORKFLOW.md` Handover Checklist.

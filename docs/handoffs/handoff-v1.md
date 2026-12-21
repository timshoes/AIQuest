# Handoff v1 · 21 Dec 2026 · Week 0 setup + Room Probe

## What changed

- New repo `timshoes/AIQuest` (created by Tim; public). First commit holds everything below.
- `CLAUDE.md` and `PROJECT_BRIEF.md` copied from the v1.2 artifacts into markdown. Edits: project name AIQuest, Unity **6000.3.25f1** (decision logged in brief §9), handoffs live in `docs/handoffs/`.
- `docs/spikes/00_discgolf_baseline.md`: Spike 0 done (report only).
- `AIQuest/`: PICO's official OpenXR template, unchanged except: tutorial assets removed, plus our `Assets/_Project/` and `Assets/StreamingAssets/rooms/`.
- Code (all new, namespace `Ri.AIQuest`):
  - `Room/`: `RoomModel` (string labels), `IRoomProvider`, `RoomOccluder` (depth-only room mesh, box fallback), `RoomDebugView`, `HidingSpots` (cover finder for RoomStager), `FaceCamera`.
  - `Platform/Pico/`: `PicoRoomProvider` (Scene Capture anchors + Spatial Mesh via PICO OS 6 SDK on OpenXR), `PicoPassthrough`.
  - `Platform/Sim/`: `SimRoomProvider` + `sim_livingroom.json` (always labelled SIMULATED).
  - `Spikes/`: `RoomProbe` (provider choice, fallback after 20 s, panel, `[RoomProbe]` logs, `room_probe.json`), `CoverWalkerSpike`, `FurnitureOverlaySpike`.
  - `Core/`: `XRRig`, `DesktopRig` (adapted from Disc Golf).
  - `Shaders/`: `Ri/DepthOnly`, `Ri/Dissolve`.
  - `Editor/RiSetup.cs`: project settings, OpenXR feature sets (PICO Scene Capture + Spatial Mesh ON), scene generation, PICO/Quest builds.

## Verified

- Nothing has been compiled or run yet. There is no Unity on the machine that wrote this. C# files pass a syntax parse (tree-sitter) only. All PICO API calls were checked against the SDK source (`com.bytedance.pico.xr` 6.3.2): `PXR_MixedReality.StartSenseDataProvider`, `QuerySceneAnchorAsync`, `GetSceneSemanticLabel`, `GetSceneBox2DData/Box3DData/PolygonData`, `LocateAnchor`, `StartSceneCaptureAsync`, `OpenXRExtensions.SceneAnchorDataUpdated/SpatialMeshDataUpdated`, `PassthroughFeature`.

## Unverified [UNVERIFIED]

- That the project opens and compiles in 6000.3.25f1 with our scripts and shaders.
- Anchor coordinate space (assumed tracking space, so the room root sits under Camera Offset).
- Box2D offset/extent and Box3D extent meaning (full size assumed, following PICO's sample).
- Floor/ceiling polygon axis convention.
- That the emulator's built-in rooms return anchors and mesh to a Unity OpenXR app (other teams saw this with the Kotlin SDK).
- That `Ri/DepthOnly` hides content over passthrough without artefacts, and that `Ri/Dissolve` looks right in stereo.

## Open questions

- Repo is public now (brief recommended private until the relay key scan). Fine while it holds no secrets; the relay must keep keys out of git.
- Project name: AIQuest for repo, package (`com.ruscellaimmersive.aiquest`) and product; docs keep "VR Adventure" as the working title. Confirm.

## Next step

1. Tim: open `AIQuest/` in Unity 6000.3.25f1, run **AIQuest > Setup All**, press Play (see `docs/TESTING.md`). Send Console errors if any.
2. Then the emulator run in `livingroom_day`; capture `checkpoint-0.log` and `room_probe_livingroom_day.json`.
3. Claude Code: write Spike A/B/E reports from that evidence; add the wall window (Spike E clip 3); start Spike D (relay).

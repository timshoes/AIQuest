# Handoff v2 · 21 Dec 2026 · Wall window + relay hello world

## Since v1

- Tim opened the project in Unity 6000.3.25f1, ran **AIQuest > Setup All** and pressed Play (21 Dec, ~20:00 UTC): "a room with furniture and an orange cylinder man. looked good". So v1 compiles and the simulated room, occluder and cover walker run in the Editor. **Verified by Tim in the Editor; not yet in the emulator.**
- `b1be43e` Spike E clip 3: `World/WallRevealer` (v0, window mode) + `Shaders/WindowBackdrop.shader` (procedural dusk skyline from a high floor, drawn by view direction on a quad just inside the wall, animated aperture, frame) + `Spikes/WallWindowSpike` (loop; key 4 / left Y toggles). Generated scene and materials are now gitignored.
- Next commit: Spike D. `relay/` (Netlify Functions, TypeScript, `@anthropic-ai/sdk` 1.24.0, `POST /api/hello`, Claude Haiku 5.5, app-token gate, `[Relay:hello]` logs). Unity side: `Net/RelayConfig` (Resources asset, gitignored, created by Setup), `Net/RelayClient` (timeout, `[Relay]` logs), `Spikes/RelayPingSpike` (asks once the room loads; right trigger / key 5 again; canned line on failure). `relay` typechecks with `tsc`; it has not been deployed or called.

## Unverified [UNVERIFIED]

- Everything from v1's list that needs the emulator (room data, alignment, occlusion over passthrough).
- The window shader compiles and looks right (not yet run anywhere).
- Wall orientation in the emulator: the window's inward direction is derived from wall position relative to the room centre, because 6.3.0 reports identity plane rotations; the window width still uses the reported width.
- Relay: not deployed. Needs Tim's Netlify site and his `ANTHROPIC_API_KEY`.

## Open questions

- Relay host: Netlify (Tim already has a Netlify connection). Tim to deploy, or allow Claude to set it up with the Netlify connector (he still adds the API key himself).
- Speech-to-text and text-to-speech vendors (plan decision 4) are still open; `/api/talk` waits on them.

## Next step

1. Tim: pull, Play in the Editor (the window should open on the back wall), then the emulator run in `livingroom_day` (`docs/TESTING.md`).
2. Relay deploy (`relay/README.md`), then D1.
3. Claude Code: spike reports A/B/E/D from Tim's evidence; then the timed voice round trip once STT/TTS are chosen.

## Addendum: PICO build failed at OpenXR validation (21 Dec, Tim's Console)

Tim's first **AIQuest > Build > PICO APK** failed: "The Composition Layers Support feature is required to use the Composition Layers package" → `BuildFailedException: OpenXR Build Failed`. Fix: `ApplyXRFeatures` now turns on `OpenXRCompositionLayersFeature` for every build target group, and Setup All and every build run OpenXR Project Validation, apply its automatic fixes for errors and log what is left (`[Setup] OpenXR validation ...`; menu **AIQuest > Fix OpenXR Validation (Android)**). [UNVERIFIED] until Tim rebuilds. Root cause (from the com.unity.xr.openxr 1.16.1 source): the rule checks `EditorUserBuildSettings.selectedBuildTargetGroup` (the platform highlighted in Build Profiles), not the build target. Setup and Build now select Android before validating. Tim's second and third runs still showed RiSetup.cs lines 81 and 165, which match only commit 4a9caa0, so his Unity had not loaded the newer code.

# Spike 0 · Disc Golf baseline vs. the hackathon Unity guide

Date: 21 Dec 2026 · Report only · Author: Claude Code

## Sources read

- Disc Golf repo `timshoes/PICO-DISX` at its latest commit (pushed 16 Dec 2026): `DiscGolf/Packages/manifest.json`, `DiscGolf/ProjectSettings/ProjectVersion.txt`, `ProjectSettings.asset`, `Assets/XR/XRGeneralSettingsPerBuildTarget.asset`, `Assets/XR/Loaders/*`, `Assets/Settings/Mobile_RPAsset.asset`, `Assets/_Project/Editor/DiscGolfSetup.cs`, `docs/build.md`, `docs/sprint1-emulator-test.md`.
- Hackathon Unity guide: https://picospaceprogram.com/setup/unity.md (read 21 Dec 2026).
- PICO's official project templates: https://github.com/Pico-Developer/PICO-Unity-Project-Templates (`OpenXR/`).
- PICO Unity SDK: https://github.com/Pico-Developer/PICO-Unity-SDK (`XR/package.json` = `com.bytedance.pico.xr` **6.3.2**, last commit 1 Dec 2026 "update to 6.3.0").
- Unity release list: 6000.6.6f1 is the newest 6000.6 release found (https://unity.com/en/releases/editor/whats-new/6000.6.6f1).

## Disc Golf, as committed

| Item | Value |
|---|---|
| Unity editor | 6000.3.25f1 |
| Project origin | PICO's official **OpenXR** template; `manifest.json` is byte-identical to the template's |
| PICO SDK | `com.bytedance.pico.xr` from `PICO-Unity-SDK.git?path=/XR#main` (resolves to 6.3.2 today) |
| Other PICO packages | `com.bytedance.pico.spatialadapter`, `com.bytedance.pico.mcp-extensions`, `com.bytedance.ide.trae` (all `#main`) |
| OpenXR | `com.unity.xr.openxr` 1.16.1 |
| XR Hands | `com.unity.xr.hands` 1.7.3 |
| Input System | 1.20.1 |
| URP | 17.3.0 |
| AI Navigation | 2.0.16 |
| XR Interaction Toolkit | not in the manifest directly; pulled in by `com.bytedance.pico.xr` (needs ≥ 2.0.0) [UNVERIFIED exact resolved version: needs `packages-lock.json`, which is not committed] |
| AR Foundation | not used |
| Android XR loader | `OpenXRLoader` only (`PXR_Loader` asset exists but is not in the Android loader list) |
| PICO path | **PICO OS 6 SDK on Unity OpenXR**, not the legacy Integration SDK and not `com.unity.xr.picoxr` |
| URP mobile asset | HDR off, MSAA 1x, render scale 0.8 |
| Android | min API 29, target API automatic, IL2CPP, ARM64 only, Vulkan (graphics API set by the template) [UNVERIFIED: graphics API read from an encoded list] |
| Package name | `com.ruscellaimmersive.picodisx` |
| Deploy | Editor menu or batch build → `pico-cli emulator start --avd Pico_Emulator_6_3` → `pico-cli app install` → `pico-cli app launch` |
| Quest | Same project; the build script swaps OpenXR features (PICO features off, Meta Quest features on) for a Quest APK |

What Disc Golf proved in the emulator on 4 Dec (from its sprint 1 test): XR starts with `OpenXRLoader` on runtime "Pico XRRuntime() 6608.16384.0"; passthrough is supported and shows the emulator's virtual living room behind our content; controllers and eye-hand pinch reach Unity; network reaches `api.anthropic.com`. Webcam hand joints and microphone audio were **not** yet proven.

## Mismatches with the hackathon guide

| # | Guide says | Disc Golf has | Action for VR Adventure |
|---|---|---|---|
| 1 | Unity 6000.6.x | 6000.3.25f1 (and PICO's own templates still say 6000.3.25f1) | **Use 6000.3.25f1.** The official Devpost rules name no Unity or SDK version (only "tools available to the public" and "no unreleased PICO tools"), so 6000.3 is allowed. PICO's SDK and all three official templates still target 6000.3.25f1, and PICO publishes no statement of 6000.6 support. The guide itself says to keep 6.6 only if the SDK supports it and otherwise to explain the blocker. Disc Golf already runs on 6000.3.25f1 in the emulator. Revisit only if PICO ships a 6000.6 template. |
| 2 | PICO OS 6 SDK (`com.bytedance.pico.xr`), no legacy Integration SDK, no `com.unity.xr.picoxr` | Matches | None |
| 3 | Pin to current releases | PICO packages follow `#main` | Keep `#main` for now (the guide itself installs from `main`). Record the resolved commit in `packages-lock.json` once Tim opens the project, and commit that file so builds are repeatable. Rule check: confirm `main` counts as "released" (open question for the rules). |
| 4 | XR Mode (standalone app with passthrough and hands) | XR Mode via OpenXR | None |
| 5 | Excludes Meta XR tooling | Uses Unity's Meta Quest OpenXR feature (part of `com.unity.xr.openxr`, not Meta's SDK) only for the Quest build | Acceptable: the PICO build never enables it. Keep Meta's own SDK out of the project. |

## What changes from Disc Golf for this project

- Scene Capture (`PICOSceneCapture`) and Spatial Mesh (`PICOSpatialMesh`) OpenXR features are **on** for PICO (Disc Golf turned them off). Turning them on makes the SDK's build step add `com.picovr.permission.SPATIAL_DATA` to the Android manifest.
- Package name `com.ruscellaimmersive.aiquest`, product name "AIQuest" (repo `timshoes/AIQuest`, Unity project folder `AIQuest/`).
- Settings are applied by `Assets/_Project/Editor/RiSetup.cs` (adapted from `DiscGolfSetup.cs`), so they are reviewable code rather than clicks.

## Implications for a project that must ALSO build for Meta Quest 2

- Cross-platform: Unity OpenXR, XR Hands, Input System, URP, XR Interaction Toolkit, AI Navigation, all our own code.
- PICO-only: `com.bytedance.pico.xr` features (passthrough feature, scene capture, spatial mesh), `PxrSemanticLabel`, `PXR_MixedReality`. These stay inside `Scripts/Platform/Pico/` behind `#if ENABLE_PICO_OPENXR_SDK`.
- Quest-only (later): Meta's OpenXR package with AR Foundation for passthrough and scene data. Not added yet; it would be a package change, so it needs a report-only pass and Tim's approval (Spike C).
- Conclusion: the one-project / two-targets route looks open, because the PICO SDK runs on Unity OpenXR. Spike C confirms on the Quest 2.

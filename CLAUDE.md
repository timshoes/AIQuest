# CLAUDE.md — AIQuest (working title VR Adventure) · Ruscella Immersive

Read this file, `PROJECT_BRIEF.md` and the latest `docs/handoffs/handoff-vN.md` before doing anything.

## What this is

A generative mixed-reality adventure for **PICO (primary)** and **Meta Quest 2+ (secondary)**, built in Unity. The player's real room becomes the stage and stays visible (mixed reality, not a full VR swap): furniture transforms into story objects, characters emerge from behind real walls, doors and furniture, and mapped walls open one at a time (a window onto a skyline, then a wall dissolving into a field) so the player is eased from home into the story. Full VR is a later phase built on the same system. Claude writes a three-act mission and voices interactive characters the player can talk to and fight. Target: PICO Space Program hackathon, Unity track, submit by 29 Jan 2027.

The creative director (Tim) does not write code. You implement; Tim verifies in the headset or the PICO emulator.

## Non-negotiable working rules

1. **Read before you write.** Read the actual source files and verify assets exist (and what shaders they use) before changing anything. Never diagnose from a summary. If you have not read a file, say so.
2. **Proof = device or emulator observation.** A clean compile or a plausible log is not proof that something looks or plays right. Say what still needs Tim's eyes.
3. **Report-only first** for anything destructive (deleting, moving, renaming, package changes). Write the report, stop, wait for approval.
4. **Never pre-qualify a fix** as "simple", "quick", "surgical" or "obvious". Say "I don't know" when you don't.
5. **One checkpoint = one coherent bundle** of related, source-verified changes, then build, deploy, log, stop.
6. **Commit and push after every checkpoint.** Unpushed work is at risk.
7. **Mark anything unverified `[UNVERIFIED]`** in docs.
8. Diagnostics go to `docs/diagnostics/<name>.md`; never change source during a diagnostic pass.

## Architecture rules

- Gameplay code never calls a vendor XR SDK directly. Vendor calls live only in adapters under `Assets/_Project/Scripts/Platform/{Pico,Meta,Sim}/` behind `IRoomProvider`, `IVoiceInput`, `IPlatformInput`.
- **The LLM decides, the game executes.** LLM replies are strict JSON; `action` must be on the per-character whitelist; unknown fields or actions are ignored and logged. Health, trust thresholds and win/lose are owned by game code.
- **No API keys in the build.** All AI calls go through the relay (`/director`, `/talk`). The relay URL comes from a config asset.
- Every network call has a timeout and a fallback (canned JSON in `StreamingAssets/`, canned lines per character).
- AI-facing fields are **strings, not enums**.
- **No Asset Store environment packs.** Allowed meshes: the character rigs and animations (Mixamo), one pistol. Everything else is procedural from primitives with the shared materials.
- Materials: use the shared URP Lit and URP Unlit materials (plus the project's own `Ri/*` shaders for occlusion and dissolve), tinted at runtime with `MaterialPropertyBlock`. Do not call `new Material()` or `Shader.Find()` at runtime; materials are created by the editor setup script and assigned in the scene. URP property names: `_BaseColor`, `_BaseMap`.
- **Occlusion is required.** The room mesh (or furniture bounds as a fallback) renders as a depth-only occluder so characters and props are hidden behind real furniture. Never place a character where it should be hidden without the occluder in place.
- **The real room is never replaced all at once.** Furniture transformations are overlays fitted to the furniture's bounds; the real object stays readable. Walls open one at a time through `WallRevealer` (stencil window on the wall plane onto a curated backdrop), never more than the MissionPlan asks for, and always close in reverse order at mission end.
- Safety: enemies never charge the player; melee is telegraphed; enemy projectiles are slow and visible; boundary and MR safety features stay on.

## Folder layout

```
AIQuest/                      the Unity project (open this folder in Unity Hub)
  Assets/_Project/
    Scripts/{Core,Room,Story,World,Characters,Combat,Dialogue,Platform,UI,Spikes}/
    Editor/  Shaders/  Prefabs/  Materials/  Characters/  Audio/  Scenes/
  Assets/StreamingAssets/     (fallback mission JSON, canned lines, simulated rooms)
relay/                        (serverless function source; no secrets committed)
docs/{spikes,diagnostics,handoffs}/   TESTING.md
```

## Logging convention

Prefix every log with the system tag, e.g. `[RoomProvider]`, `[Director]`, `[ActRunner]`, `[Dialogue:Sovereign]`, `[Combat]`. Log every state transition and every network call (duration, status, chars). These lines are the checkpoint gates.

## Build & test

- Primary build: PICO (emulator or device). Secondary: Meta Quest 2.
- Unity 6000.3.25f1 and the PICO OS 6 SDK (`com.bytedance.pico.xr`), as PICO's SDK and templates target. The hackathon guide (https://picospaceprogram.com/setup/unity.md) asks for 6000.6.x, but the rules set no version and PICO states no 6000.6 support (Spike 0). The legacy PICO Unity Integration SDK is not used.
- Emulator test rooms (PICO Emulator 6.3+): `livingroom_day` (hero room), `livingroom_night`, `bedroom_day`, `bedroom_night`, museum day/night. Switch with `pico-cli emulator config set background <name>`. Emulator scene data is simulated: label it so in docs and never call it a scanned room. Known 6.3.0 quirks: identity plane rotations, floor plane at y = 0.40 m.
- Exact Unity, SDK and package versions: see `docs/spikes/00_discgolf_baseline.md`. Do not upgrade packages without a report-only pass and Tim's approval.
- Project settings, scenes and builds are generated by code: menu **AIQuest** in the Editor, or `-executeMethod Ri.AIQuest.EditorTools.RiSetup.<Method>` in batch mode (see `docs/TESTING.md`).
- Each checkpoint ends with: build → deploy → capture logs to `docs/diagnostics/checkpoint-N.log` → a short summary of what Tim must look at.

## Session end

Write `docs/handoffs/handoff-vN.md`: what changed (with commit hashes), what was verified on device and how, what is unverified, open questions, next step. Commit it with the code.

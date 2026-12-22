# CLAUDE.md — AIQuest (working title VR Adventure) · Ruscella Immersive

Read this file, `PROJECT_BRIEF.md` and the latest `docs/handoffs/handoff-vN.md` before doing anything.

## What this is

A realistic mixed-reality spy adventure for **PICO (primary)** and **Meta Quest 2+ (secondary)**, built in Unity (working game name "SPAI", not final). The first release is **one fixed story**: a phone rings on the player's real table, a real wall is blown open, ten infiltrators attack through the hole, windows and doorways while real walls and furniture hide them, then a flight ticket turns the room into a 25th-floor Tokyo hotel, a car waits around the player's real chair, and a short tunnel ride (no driving) leads to a mansion at night, guarded by the same enemies, with an AI called SPAI in the basement safe (steps 1–30 in `PROJECT_BRIEF.md` §1). Steps 1–17 must ship; 18–30 are the target, with early endings at 17 and 21. Keep mansion rooms, clues and the code as data (§3.1). A real drive, a chase and AI-written stories come later. Full staging and model list: https://claude.ai/artifact/YEVH3YS3MRqNNxjJHu9rcY. Target: PICO Space Program hackathon, Unity track, submit by 29 Jan 2027.

**Guiding principle (`PROJECT_BRIEF.md` §1):** SPAI is a mind game. The player stays themselves, faces a spy's challenges, and leaves feeling more capable. Never solve a problem for the player, never give them a spy identity, and don't add phone messages that tell them what to do next. The seven picked ideas, their build order and values are in `docs/design/freer-story.md`; it wins over `docs/design/mansion.md` where they differ.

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
- **The first story is fixed.** The only live AI in it is SPAI's words at the safe and the Director's text after the fight (both `claude-opus-5-6`, with canned fallbacks). Facts and choices are fixed by the game. It never changes the plot.
- **The LLM decides, the game executes.** LLM replies are strict JSON; `action` must be on the per-character whitelist; unknown fields or actions are ignored and logged. Health, trust thresholds and win/lose are owned by game code.
- **No API keys in the build.** All AI calls go through the relay (`/director`, `/spai`, `/talk`). The relay URL comes from a config asset.
- Every network call has a timeout and a fallback (canned JSON in `StreamingAssets/`, canned lines per character).
- AI-facing fields are **strings, not enums**.
- **No Asset Store environment packs.** The look is realistic, with few models. Allowed meshes: the models listed in the design doc (Tripo: phone, infiltrator (also the mansion guards), car key, open-top car; Blender: pistol, breach edge and rubble, hotel window wall, safe) and Mixamo or Tripo animations. Ask Tim before adding another. Everything else is simple shapes, images, particles and light.
- Materials: imported models use URP Lit materials with their own textures (2K or smaller). For everything else use the shared URP Lit and URP Unlit materials (plus the project's own `Ri/*` shaders for occlusion and dissolve), tinted at runtime with `MaterialPropertyBlock`. Do not call `new Material()` or `Shader.Find()` at runtime; materials are created by the editor setup script and assigned in the scene. URP property names: `_BaseColor`, `_BaseMap`.
- **Occlusion is required.** The room mesh (or furniture bounds as a fallback) renders as a depth-only occluder so characters and props are hidden behind real furniture. Never place a character where it should be hidden without the occluder in place.
- **The real room stays readable.** Walls change through `WallRevealer`: a breach (hole with broken edges) for the home attack, window walls for Tokyo, openings onto the garage and mansion views, and the mansion doors and safe. At most two walls are open at once. The breach seals before the Tokyo windows open and returns for the ending. Pick walls with a clear stretch and open floor in front.
- **Every scene fits any mapped room.** Never place anything at a fixed position or for one test room. Ask the `RoomPlan` for a role (main surface, seat, cover, entrance, view wall, clear stretch) and handle a missing one with the fallbacks in `PROJECT_BRIEF.md` §3.3. Log each pick and fallback. No virtual seats. A scene is done when it plays in all five Editor test rooms (living room, small bedroom, L-shape, nearly empty, open plan).
- **No full VR in this release.** The ride is a dark tunnel with the car standing still: no world motion, no strobing lights. Full VR is only for the later drive, once the player is seated in their real chair. While the player can walk, the real floor and furniture stay visible.
- **Input:** hands for the phone, controller for the gun, and everything must also work with controllers alone.
- Safety (guards too): enemies may advance but stop about 1.5 m away and never run at the player; melee is telegraphed; enemy projectiles are slow and visible; the blast is one flash, never a strobe, with a volume limit on ear ringing; boundary and MR safety features stay on.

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

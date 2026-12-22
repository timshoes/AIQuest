# Handoff v3 · 22 Dec 2026 · Spy opening (placeholders)

## Since v2

- Build fixes (21 Dec): `0cbfa6c`, `b805927`, `1751b4d`. OpenXR's Composition Layers rule reads the build target group selected in Build Profiles, so Setup and Build now select Android first and turn the feature on; RiSetup prints its version. Tim had two clones of the repo; sorted on 22 Dec. Whether the PICO APK now builds is **[UNVERIFIED]**.
- Theme decided (Tim, 22 Dec): **spy**. The Director meets the player and asks questions that shape the mission; the mission appears as a paper on the table or on the TV; accepting it starts the disturbance (shadow at the window, footsteps), then the player must find a weapon; next, a phone shows a flight ticket and the room becomes an airport / a plane.
- This checkpoint: the opening up to "find a weapon", in a new scene `Week1_SpyOpening` built by **AIQuest > Setup All**.
  - `Story/OpeningSequence.cs`: the state machine (`[Opening] state -> ...` logs).
  - `Story/OpeningScript.cs` + `StreamingAssets/story/opening_spy.json`: every line and question as data; also the canned briefing.
  - `Story/SpeechPanel.cs`, `BriefingBoard.cs`, `ChoicePointer.cs`, `Choosable.cs`: text panels, the TV/paper briefing, pointing and picking (right-controller ray + trigger; mouse and keys 1-4 in the Editor). No XR Interaction Toolkit.
  - `Story/Placeholders.cs` + `PropLibrary.cs`: grey-box props by slot name; a prefab in the slot replaces it (`docs/models.md`).
  - `Story/ProceduralSfx.cs`: synthesised footstep, thud, sting until real sounds arrive.
  - `Room/RoomBootstrap.cs`: provider choice (PICO, Sim, fallback) for scenes other than the Room Probe.
  - `relay/netlify/functions/briefing.mts`: `POST /api/briefing`, Claude Opus 5.6 with structured output (JSON schema), server-side refusal fallback, one retry on `schema_enforcement_failed`. Typechecks; not deployed.

## Verified

Nothing in Unity yet. C# parses (tree-sitter); the relay typechecks (`tsc`). No Unity compile was possible here.

## Unverified [UNVERIFIED]

- Everything in TESTING.md O1-O9.
- The Director walks through the door's wall plane; in the Editor the grey wall hides him until he is through. In the emulator, whether the room mesh has a hole at the door decides whether he looks like he comes through an open doorway.
- The window shadow is placed 4 cm inside the window plane and fades at the edges of the glass; it is not clipped to the window shape.
- Footstep spatialisation in the headset.
- The prop library asset is created by Setup on Tim's machine; it is not in the repo until it is committed from there.

## Open questions

- Voice: the Director only "speaks" in text panels until the STT/TTS vendors are chosen.
- Tripo MCP install and the full mission design / asset list are handled in other threads.

## Next step

1. Tim: pull, Setup All, Play; check O1-O9; send `[Opening]` lines if anything is off.
2. Next beat: the phone with the flight ticket, then the airport transition (a wall becomes the check-in counter via WallRevealer; the sofa becomes plane seats via a furniture overlay).

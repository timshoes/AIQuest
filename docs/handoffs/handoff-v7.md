# Handoff v7 · 22 Dec 2026 · SPAI 01, room plan and the whole mansion (steps 26-30)

## What changed

- **Room plan** (5720fc5): `Room/RoomPlan.cs` picks every role for a mapped room (main surface, seat, entrance, view walls) and logs each pick. When something is missing it adds a stand-in: a wall section on an open floor edge, a small table stand, up to two sheet-covered crates that fade as the player comes near.
- **Mansion, front door and study** (f120246): `StreamingAssets/story/mansion.json` holds the rooms, clues, code and SPAI's lines; `Story/MansionSequence.cs` plays them.
- **Mansion, gallery to the end** (the commit that adds this file):
  - `MansionSequence.Rooms.cs`: the gallery fight (`InfiltrationDirector.Fight`, separate from the home numbers), the crooked painting, the basement, the plan of the player's own room with exactly ten marks.
  - `SafeDial.cs`: the 1-12 dial.
  - `MansionSequence.Spai.cs`: SPAI, its three questions, the choice, home with the hole and night outside, the title.
  - `relay/netlify/functions/spai.mts`: `POST /api/spai`, Claude Opus 5.6 at low effort, 18 s budget. Canned lines per field when it is late, off or wrong.
  - Fixed: the study clock's hands were mirrored in f120246 (it would have read 5:00, not 7:00).
- Editor keys during the home attack: M front door, K gallery, B basement (T Tokyo and G garage as before).
- RiSetup ScriptVersion v12. Prop slots `painting`, `safe`, `home_plan`.

## Changes to the design sheet (docs/design/mansion.md, now updated to match)

- The gallery's "entrance" guard steps out from behind furniture. Opening the room's own door would make a third opening.
- Key K for the gallery is new.
- The relay's prompt also keeps the Director out of the three answers, not only the opening, so the truth line stays the reveal.

## Verified (no Unity involved)

- Runtime and Editor scripts compile against stand-in Unity libraries (older versions plus hand-written stubs for the PICO, XR and URP packages). This is not a Unity compile: eight older Editor lines (OpenXR and build-target settings, unchanged today) can't be checked this way.
- Placement of the mansion's doors, views, clock, painting, safe and plan was run on all five test rooms from two player positions each, with the real RoomPlan and placement code. Door, safe and painting found a place every time. The only missing piece: no view in the Small Bedroom's gallery (one usable wall), where the fallback is guards from behind furniture.
- Ten marks at one or two points spread to at least 62 units apart (about 3 cm on the sheet).
- `spai.mts` type-checks, and its token check, bad input, bad output and refusal paths were run against a faked Claude reply. It has not been called with the real model.

## Unverified [UNVERIFIED]

- Everything from Tokyo on has never been seen in Unity: TESTING.md T, G, M and L tables.
- SPAI's live lines: wording, length and time taken.
- The dial's grip-and-twist, the phone held to the light, and touching the painting need a headset or the emulator.

## Open

- [UNVERIFIED] Passthrough is not dimmed in the mansion, so a bright real room stays bright in the headset. The phone light and the night mood depend on dimming it. The real floor and furniture must stay readable while the player can walk. Whether the PICO SDK can dim passthrough has not been checked; if it can't, the design thread reworks the lighting.
- The phone light needs URP additional lights switched on in the active pipeline asset.
- On a device the room mesh may hide thin things hung on a wall.
- The hole above furniture (when no wall stretch reaches the floor) is not built.
- Removing the old spy opening code awaits Tim's OK.

## Next

Tim plays T to L in the Editor. Then fix what he finds, deploy the relay for live SPAI, and move to the emulator.

# Handoff v6 · 22 Dec 2026 · SPAI 01, garage and car (steps 22-25), rooms of any shape

## What changed

- Garage (`World/TokyoCity.BuildGarage`): after the car key, the opened walls look into a dim parking garage (level B2) instead of the city: concrete floor with painted bays and light pools, pillars on an 8 m grid with a yellow band, fluorescent strips (rare flicker), parked cars, green level signs, a low hum. Same stencil-gated `Ri/City` shader with two new kinds (6 garage floor, 7 strip light) and a new `_Ambient` property; its own material `TokyoGarage`.
- Car (`Story/TokyoSequence.Garage/Drive`, placeholder `open_car`): an open-top car is placed around the player's real seat (CHAIR, else SOFA, else BED; never a virtual seat: with none it stands where the player is), facing the garage. It chirps and flashes. The player sits (headset: head drops 0.35 m+ at the seat) or presses START (click, Enter, or a fingertip touch). Engine start and idle (new procedural sounds), then ~10 s of soft warm light bands sliding overhead while nothing else moves (no driving scene, no world motion, no strobing). Fade, phone "Kuroda residence. Lights off. Go in quiet.", end state "arrived at the mansion".
- Editor key **G** jumps straight to the garage.
- Rooms of any shape (Tim's rule: everything must work in a mapped space):
  - `RoomGeometry.InwardNormal` now tests which side of the wall is inside the room (even-odd ray test on the wall outline), so L-shaped rooms work; it only distrusts a wall rotation when it is the identity (PICO emulator quirk). `HostWall` uses the wall axis.
  - Four new simulated rooms in `StreamingAssets/rooms/` (small bedroom, L-shape, nearly empty, open plan with two walls) and an Editor menu **AIQuest > Simulated Room** to pick one for the next Play.
  - Tokyo glass: the two walls must meet at a real outside corner, else the widest single wall.
  - Infiltrators: with no door, window or hole they come in from the edge of the floor (no longer silently counted as defeated). Rooms with under 4 m² of clear floor: at most two standing at once, no hand-to-hand.
- RiSetup ScriptVersion v9: materials `TokyoGarage`, `CarPaint`; prop slot `open_car`.

## Verified

Nothing in Unity yet. All C# parses (tree-sitter). The new inward-normal maths was checked in Python on all five test rooms (every wall's inward side correct, including the L-shape).

## Unverified [UNVERIFIED]

- TESTING.md G1-G7 and the test-room table.
- Garage look and lighting; car proportions around a real chair; sit detection threshold on device.
- The light bands' comfort in the headset.
- Small-room and floor-edge infiltrator rules in play.

## Still open from the room rules (brief 3.3)

- A single RoomPlan object that hands out roles (main surface, seat, cover, entrance, view walls) and logs each pick: picks are still made in each sequence, but each is logged.
- Stand-in wall section when a room has no walls (the breach is skipped today), virtual stand when there is no table, cover crates when there is no cover.

## Next

Tim plays G1-G7 and tries the test rooms. Then RoomPlan and the remaining fallbacks, then the mansion once the design thread's values are in.

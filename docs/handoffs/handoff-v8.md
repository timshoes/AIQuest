# Handoff v8: realistic enemies, 22 Dec 2026

## What changed
- `Combat/Body/`: `BodyRig` (finds the bones of any Mixamo, Tripo or Unity-named character), `BodyMotion` (steps, cover, aim, boxing, hits, held), `BodyFall` (falling over floor, furniture and walls), `HitZones` (head, torso, arms, legs).
- `Room/RoomPath`: ways round the furniture in any mapped room.
- `Infiltrator` rewritten: gunners use cover and lean out; fighters box and block; both can be punched, grabbed, dragged and thrown, and fight back. Hits differ by body part. Bodies stay until the scene goes dark.
- `MeleeHands`: punches by body part, grab (grip, Editor R), block (hand before the face, Editor Space).
- Merged `claude/pistol-model`: the Blender pistol and the rigged Tripo infiltrator. `DefaultPropModels` fills their slots when the Editor loads.

## Checked
Outside Unity only: compile check, and the real `Infiltrator` code run in simulated fights in all five test rooms (20 fights, all finished 10 of 10, nobody walks through furniture), and the real model drawn in those poses. **Nothing here has been seen in Unity, the emulator or a headset yet.**

## Unverified
- Look and timing in the Editor; grabbing and blocking distances with real hands. `[UNVERIFIED]`
- Up to ten bodies of 21,646 triangles lying in view on a headset. `[UNVERIFIED]`
- A punch carries them to about 1.2 m, inside the 1.5 m stop distance. `Infiltrator.PunchStep = 0` keeps them at 1.5 m.

## Next
Player hands, then the seven story ideas Tim chose, starting with the phone and the turn-around door (the design thread writes the instructions).

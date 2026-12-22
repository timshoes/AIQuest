# Handoff v5 · 22 Dec 2026 · SPAI 01, Tokyo hotel (steps 15-21)

Tim played the home attack in the Unity Editor and liked it (22 Dec); he wants to keep building in the Editor and test in the PICO emulator later. The PICO build now produces an APK after the loader fix (e211961), not yet run in the emulator.

## What changed

- `World/TokyoCity.cs`: picks two walls that meet at a corner (never the door wall), opens them one at a time as floor-to-ceiling glass ("glass" openings in `WallBreacher`: stencil hole, no charred edge, nothing behind), and builds a procedural night city at real scale behind them: one combined mesh (towers with lit windows, setbacks, neon signs, roof beacons, roads with lane markings and light pools, the hotel's own floor slabs), street lamps and traffic as particles, a night sky dome that follows the camera. The street is ~78 m below the floor (25th floor). Camera far plane goes to 1500 m while in Tokyo.
- Shaders: `Ri/City`, `Ri/NightSky` (both drawn only where stencil == 1, i.e. through the glass), `Ri/Glass`, `Ri/StencilMark`. `Ri/SoftParticle` gains `_StencilComp` (default Always). `Ri/Breach` mask now skips pixels marked by `Ri/StencilMark`.
- `RoomOccluder`: invisible furniture boxes mark stencil bit 2 before any opening, so furniture in front of an opened wall still hides what is behind it (also helps the home-attack breach).
- `Story/TokyoSequence.cs`: fade to black with a jet whoosh; home damage cleared, gun holstered; glass walls open; phone messages; knock at the door (real DOOR, else a placeholder hotel door on the narrowest clear wall); envelope slides under the door; picked up, it opens: a photo-of-the-house card with the address, and "Basement. Open the safe." on the back; a car key drops; pressing it chirps a car far below. Photo label, address and note are data fields.
- `Story/HandProp.cs`: generic grab-or-click prop (envelope, key).
- `HomeAttackSequence`: hands over to Tokyo after the boarding pass; Editor key **T** skips straight to Tokyo. `TokyoSequence`: Editor key **N** skips the look-around.
- `InfiltrationDirector`: logs and keeps (`Entries`) where each infiltrator came in, for the room plan later; `Abort()`.
- `Gun.Holster()`, `ScreenFx.Fade()`, `WallBreacher.ClearAll()`.
- New sounds: city hum, knock, paper slide, fob click, car chirp, jet whoosh.
- Prop slots: `envelope`, `car_keys`, `hotel_door`. RiSetup ScriptVersion v8.

## Verified

Nothing in Unity yet: all C# parses (tree-sitter); no Unity or shader compile was possible here.

## Unverified [UNVERIFIED]

- TESTING.md T1-T8. City look, scale and performance (one mesh, ~50 particle systems; the headset may need fewer traffic lanes).
- Stencil marks on furniture in front of glass; glass and mullions over passthrough.
- T pressed before the gun is picked up leaves the glowing gun prop on its surface.
- The Editor camera can walk through the glass (no collision).

## Next

Steps 22-23 (parking garage, car at the real chair) per the design doc, then the mansion (design thread, brief v1.4 in PR #1).

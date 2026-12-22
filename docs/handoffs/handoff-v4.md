# Handoff v4 · 22 Dec 2026 · SPAI 01, the home attack (placeholders)

## Since v3

Tim replaced the story (22 Dec): the game is **SPAI**; story 1 runs from the phone ringing at home to a boarding pass for Tokyo, then a Tokyo hotel, a car park and a drive (steps 15-30, not built). The Director is an unlisted contact on the phone. The design thread owns the brief and CLAUDE.md (PR #1); this checkpoint does not touch them. Design values used (from the design thread, all tunable, not yet approved by Tim): breach on the farthest wall with a clear 1 m stretch and open floor in front, hole about 1 x 2 m, smoke and daylight behind, one flash, volume-limited ear ringing; waves 2, 3, 3, 2 (breach / breach+window / door+window / door+breach), at most three standing; fighters stop at about 1.5 m and wind up; slow visible tracers; bodies fade; a glowing virtual gun as the fallback for the flashing controller; the phone works with controllers and hands.

This checkpoint builds steps 3-14 in a new scene `SPAI_01_HomeAttack` (Setup All builds it last and puts it first in the build):

- `Story/HomeAttackSequence.cs`: the steps, `[HomeAttack] state -> ...` logs.
- `Story/PhoneProp.cs`: ring and buzz, pick up with grip or pinch (either hand) or a click, messages, buttons pressed by pointer, click or touch.
- `World/WallBreacher.cs` + shaders `Ri/Breach` (stencil mask + charred edge), `Ri/BreachVoid` (daylight/smoke or a dim hallway behind the hole), `Ri/SoftParticle` (smoke, sparks, tracers). `Ri/DepthOnly` now skips stencil-1 pixels, so the real wall stops hiding things only inside a hole. `Ri/RoomVisible` (new Editor room material) does the same, so the hole shows in the Editor.
- `Combat/`: `InfiltrationDirector` (waves, entrances, cover), `Infiltrator` (gunner and fighter behaviour, safety rules), `Gun` (right controller becomes the gun; hitscan, headshots, shooting tracers down), `MeleeHands` (fast-hand punches; F in the Editor), `Projectile`, `PlayerHealth` (forgiving knockdown), `ScreenFx` (hit vignette, blast flash, muffled hearing and ringing; shader `Ri/ScreenFlash`), `Haptics`.
- `Core/GrabInput.cs`: hand anchors that follow tracked palms (XR Hands) or controllers, grip/pinch, hand speed.
- `Room/RoomGeometry.cs`: shared wall/normal helpers.
- Prop slots now `phone`, `pistol`, `infiltrator`, `intruder_shadow`, `glint`.
- The superseded spy opening (Week1_SpyOpening) is no longer built; its code is left in place. **Report-only:** removing `OpeningSequence.cs`, `BriefingBoard.cs`, `OpeningScript.cs`, `StreamingAssets/story/opening_spy.json` and `relay/.../briefing.mts` needs Tim's approval.

## Verified

Nothing in Unity yet. All C# parses (tree-sitter). No Unity compile or shader compile was possible here.

## Unverified [UNVERIFIED]

- Everything in TESTING.md H1-H12.
- Shader compile on PICO/Vulkan; stencil availability in the XR eye buffers (needs a depth-stencil format).
- Passthrough compositing of the smoke and charred edge (alpha accumulated separately so it should blend over the video).
- Whether PICO tracks a resting controller while hand tracking is on (design thread found no confirmation); the glowing virtual gun is the fallback.
- Phone tilt in a tracked hand; poke size for buttons.
- Enemies walk straight lines: they can clip through furniture on the way to cover.

## Next step

1. Tim: pull, Setup All, Play; H1-H12; send the log lines listed in TESTING.md if anything is off.
2. Then emulator `livingroom_day`, and a headset if available.
3. Steps 15-17: the boarding pass leads to the Tokyo hotel room (two window walls through WallRevealer, a parallax street view).

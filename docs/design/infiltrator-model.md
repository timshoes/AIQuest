# Infiltrator model: what it needs

One character fills the `infiltrator` slot for the home attack and the mansion guards. The model is made; this page is the brief it was built to.

## Look
Original design, no logos, insignia or real unit markings. Black balaclava (eyes only), dark tactical vest with
pouches, gloves, knee pads, boots. The reference photos are for style only: do not copy the person or the exact outfit.
The weapon is a separate object, held at a child named `Weapon`.

## Budget (proposal, to be measured on a headset)
The game allows three standing at once, and defeated ones stay about 3 s while they fall and fade, so plan for five drawn.

| | Each | Five drawn |
|---|---|---|
| Triangles | 15,000 (20,000 at most) | 75,000 to 100,000 |
| Materials | 1 (the fade swaps a single material per renderer) | 5 draws, plus weapons |
| Textures | one shared 2K set: colour, normal, metal/AO/smoothness | shared |
| Skeleton | Unity Humanoid, up to 4 bone weights per vertex, simple fingers | |

Height 1.8 m, feet at the pivot, facing +Z. The hit volumes are fixed: body 1.7 m tall, head centre at 1.62 m.

## Moves, from `Infiltrator.cs`

| Move | Used for | Timing in the code | Tripo preset to try |
|---|---|---|---|
| Run | coming in, reaching cover | 1.7 m/s | `run` |
| Walk | closing in, stepping back, peeking | 1.0 and 1.4 m/s | `walk` |
| Idle, armed | facing the player | 0.2 to 0.25 s | `idle` |
| Crouch in cover | gunner hiding | 1.2 to 2.6 s | none: `text_to_motion` or Mixamo |
| Raise weapon | the warning before a shot | 0.9 s | part of `shoot` |
| Fire | tracer | 0.5 s after | `shoot` |
| Wind up and punch | hand to hand | 1.1 s, then 0.25 s | `box_01` to `box_03` |
| Hit reaction | shot or punched | 0.35 s | `hit_to_body_01`, `hit_to_head` |
| Fall | defeated | 0.5 s, then a 1.5 s fade | `fall` |

## Code that must change with a rigged model
Today the script animates the grey-box itself: it squashes the model to 55% height to crouch, turns `ArmL` and `ArmR`,
bobs the whole body, and tips it over to fall. On a skinned person these look wrong or fight the animation, so they
need to become Animator states. The visor flash is the attack warning. A balaclava has no visor, so the warning needs
another clear sign, such as a small light on the weapon.

## The finished rig
Prefab `Assets/_Project/Characters/Infiltrator/Infiltrator.prefab`. Transform path: `Infiltrator/Body/Armature/mixamorig:Hips/...`
The bones keep their Mixamo axes, so bone-local axes do not line up with the body: turn bones around world or body axes.

```
mixamorig:Hips
  LeftUpLeg > LeftLeg > LeftFoot > LeftToeBase > LeftToe_End      (same for Right)
  Spine > Spine1 > Spine2
    Neck > Head > HeadTop_End
    LeftShoulder > LeftArm > LeftForeArm > LeftHand               (same for Right)
      Index1-4, Middle1-4, Ring1-4, Pinky1-4, Thumb1-4
```
Every bone has the `mixamorig:` prefix. `LeftArm` is the upper arm, `LeftForeArm` the lower arm, `LeftUpLeg` the thigh and
`LeftLeg` the shin. Rest pose is a T-pose with open hands. There is no visor and no weapon.

## The moves
`InfiltratorMoves.fbx`, same bones and transform paths as the prefab (sample or play them on the `Body` object). Loops: Idle, Walk, Run.
Walk, Run and Shoot carry the hips forward, so take out the Hips Z movement when the game moves the body itself.

| Clip | Length | Notes |
|---|---|---|
| Idle | 15.3 s | standing, shifting weight |
| Walk | 2.3 s | 2.8 m, so about 1.2 m/s |
| Run | 1.25 s | 5.4 m, so about 4.3 m/s: play it slower for the game's 1.7 m/s |
| Crouch | 7.0 s | drops down (0 to 2 s), stays low (2 to 5 s), leans out and aims, still low (5 to 7 s) |
| Shoot | 9.0 s | runs 4.8 m, drops to one knee and aims as if with a long gun |
| Punch | 2.2 s | one punch from a guard, ends in guard |
| HitHead | 1.8 s | head snaps back, returns to guard |
| HitBody | 1.3 s | folds forward, returns to guard |
| Hurt | 13.8 s | sitting on the floor holding a leg: suits a leg shot |
| Fall | 3.0 s | falls and stays on the floor, ending about 1.4 m to his right |

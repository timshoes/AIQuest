# Infiltrator model: what it needs

One character fills the `infiltrator` slot for the home attack and the mansion guards. The model is made; this page is the brief it was built to.

## Look
Original design, no logos, insignia or real unit markings. Black balaclava (eyes only), dark tactical vest with
pouches, gloves, knee pads, boots. The reference photos are for style only: do not copy the person or the exact outfit.
The weapon is a separate object, held at a child named `Weapon`.

## Budget (proposal, to be measured on a headset)
The game allows three standing at once. The numbers below were planned for five drawn; bodies now stay, so up to ten can be in view.

| | Each | Five drawn |
|---|---|---|
| Triangles | 15,000 (20,000 at most) | 75,000 to 100,000 |
| Materials | 1 (the fade swaps a single material per renderer) | 5 draws, plus weapons |
| Textures | one shared 2K set: colour, normal, metal/AO/smoothness | shared |
| Skeleton | Unity Humanoid, up to 4 bone weights per vertex, simple fingers | |

Height 1.8 m, feet at the pivot, facing +Z. The hit areas follow the body: head, torso, each arm, each leg.

## How the game moves him
`BodyRig` finds the bones by name and `BodyMotion` / `BodyFall` pose them in code every frame: walking, cover, aiming, boxing, hit
reactions by body part, being grabbed, and falling. The hands are closed into fists, which also hold the pistol. The clips below are
not used yet; they can be blended in later where they look better. Bodies stay where they fall, so up to ten can lie in the room:
the cost of that has to be measured on a headset `[UNVERIFIED]`.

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

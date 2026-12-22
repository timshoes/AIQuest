# Bringing real models into AIQuest

Every story object is looked up by a **slot name** in `Assets/_Project/Config/SpyPropLibrary.asset`
(menu **AIQuest > Select Prop Library**). An empty slot uses a grey-box placeholder; a filled slot
uses your prefab. Nothing else in the game changes.

| Slot | What it is | Size | Notes |
|---|---|---|---|
| `phone` | The phone: dossier, messages and boarding pass | about 7.5 x 15.5 cm | Lying flat, screen up (+Y), top of the phone toward +Z. The game draws the screen on top |
| `pistol` | The gun in the player's hand | about 19 cm long | The one pistol mesh the rules allow. As held: barrel along +Z, pivot at the grip. Add an empty child named `Muzzle` at the barrel tip |
| `infiltrator` | The enemy | about 1.8 m tall | Feet at the pivot, facing +Z, T-pose or A-pose, straight elbows and knees. Rigged with Mixamo, Tripo or Unity bone names, import as Generic, Optimize Game Objects off. The game moves the bones itself (`Combat/Body`), closes the hands and puts the pistol in them, so it needs no Animator, clips or weapon. If a bone is missing, the Console says which and the stand-in is used |
| `intruder_shadow` | The figure running past the window | about 2 m | Must use the `PropShadowSilhouette` material (Ri/Dissolve) so it can fade |
| `glint` | The glow on the gun waiting to be picked up | 3 cm | Optional |
| `envelope` | Tokyo: slid under the hotel door | about 23 x 12 cm | Lying flat, face up (+Y). Optional child `Flap`, hinged at its +Z edge |
| `car_keys` | Tokyo: the car key fob | about 9 cm | Button up (+Y). Optional child `Button` |
| `hotel_door` | Tokyo: only used when the room has no mapped door | 0.95 x 2.1 m | Pivot at the bottom centre, facing +Z into the room |
| `open_car` | Garage: the open-top car built around the player's real seat | About 1.9 x 4.9 m | Pivot = the driver's seat on the floor, facing +Z, driver on the right (Japan). Optional children `StartButton` (pressable) and `Headlight` (flash). With no StartButton it starts by itself after 8 s |
| `mansion_door` | Mansion: every door (front door 1.1 x 2.3 m, inner doors 1.0 x 2.1 m) | 1.0 x 2.1 m, scaled by the story | Pivot at the bottom centre, facing +Z into the room. Child `Handle` |
| `wall_clock` | Mansion study: the stopped clock | 35 cm across | Pivot at the centre of the face, facing +Z. Children `HourHand` and `MinuteHand` turning about Z, at 12 when unrotated |
| `letter` | Mansion study: the letter on the main surface | About 15 x 21 cm | Lies flat, top toward +Z. The story writes the words on it |
| `painting` | Mansion gallery: the crooked painting | 60 x 45 cm | Pivot at the centre of the back, facing +Z. The story tilts it and swings it from its top corner |
| `safe` | Mansion basement: the wall safe | 50 x 50 cm face | Pivot at the centre of the face, facing +Z. Child `Door`, hinged at its +X edge, with a child `Dial` turning about Z |
| `home_plan` | Mansion basement: the sheet the player's room is drawn on | 60 x 45 cm | Pivot at the centre, face +Z. The story draws the plan and the red marks |

The Director has no model in this story: it is an unlisted number on the phone.

## Steps (any model, Tripo included)

1. Export from Tripo as **FBX** (Unity imports FBX directly; GLB needs an extra package).
   Ask for a low-poly / game-ready version: aim for under 30k triangles per prop, 50k for a character, with textures at 2048 px or less (Quest and PICO are mobile GPUs).
2. Drop the FBX and its textures into `Assets/_Project/Characters/` (people) or `Assets/_Project/Prefabs/Props/` (objects).
3. Drag the model into an empty scene, check its size against a 1 m cube, and fix the pivot so it sits at the **bottom centre**, facing **+Z (blue arrow)**. If it is the wrong size or the pivot is off, leave it and use the slot's **Scale**, **Offset** and **Rotation** fields instead.
4. Materials: switch them to **Universal Render Pipeline/Lit** (Edit > Rendering > Materials > Convert Selected Built-in Materials to URP if they show pink).
5. Drag it from the Hierarchy into the Project window to make a prefab, then drag the prefab into the slot.
6. Press Play. The Console shows `[Props] director: prefab 'YourModel'` when it is used.

## Rules from the brief

- No Asset Store environment packs. Story objects (characters, props) from Tripo are fine; the room itself stays the player's real room.
- Characters use Mixamo animations (walk, idle, talk) once the rig is in.
- Keep the real-world scale: 1 Unity unit = 1 metre. Wrong scale breaks occlusion and placement on furniture.

## Models that ship in the repository

`Editor/DefaultPropModels.cs` puts these into their slots when the Editor loads, but only if the slot is empty, so your
own choice is never replaced. The slot list itself (`SpyPropLibrary.asset`) is made on each PC by **AIQuest > Setup All**;
do not commit it, because pulling it would fail on a PC that already has one.

| Slot | Prefab | Source |
|---|---|---|
| `pistol` | `Prefabs/Props/Pistol/Pistol.prefab`: original design, 7,130 triangles, one 2K texture set | `ModelSource/pistol/` (Blender 4.5 scripts that rebuild it) |
| `infiltrator` | `Characters/Infiltrator/Infiltrator.prefab`: 1.8 m, 21,646 triangles, one skinned mesh, one material, one 2K texture set, Generic rig with 65 Mixamo-named bones | Made and rigged in Tripo, eyes repainted and exported by `ModelSource/infiltrator/build_infiltrator.py` |

# Bringing real models into AIQuest

Every story object is looked up by a **slot name** in `Assets/_Project/Config/SpyPropLibrary.asset`
(menu **AIQuest > Select Prop Library**). An empty slot uses a grey-box placeholder; a filled slot
uses your prefab. Nothing else in the game changes.

| Slot | What it is | Size | Notes |
|---|---|---|---|
| `director` | The Director | about 1.8 m tall | Humanoid. Rig it (Tripo auto-rig or Mixamo) so it can walk and talk later |
| `dossier` | Mission folder on the table | 31 x 23 cm | Closed folder, lying flat |
| `pistol` | The hidden weapon | about 19 cm long | The one pistol mesh the rules allow. Lying on its side |
| `intruder_shadow` | Figure seen through the window | about 2 m | Must use the `PropShadowSilhouette` material (Ri/Dissolve) so it can fade |
| `glint` | Sparkle on the hidden weapon | 3 cm | Optional |
| `phone` | Phone with the flight ticket | phone size | Next beat, not used yet |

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

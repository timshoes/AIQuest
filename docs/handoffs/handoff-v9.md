# Handoff v9 · 22-23 Dec 2026 (overnight)

Everything below is on `main`. Unity version text: **v23 (small rooms: he talks from behind a door)**. Build sheet: `docs/design/freer-story.md`.

## What changed

| Idea (freer-story.md) | Commit | Where |
|---|---|---|
| 1. The phone speaks only five times | 549ad9b | `StuckHelp`, `PhoneProp` |
| 2. Turn-around door, front door to study only | 8aa5d9b | `WallPicker`, `MansionSequence.Turn.cs` |
| 3. The tenth man at home, order card, ticket date | c692885 | `Infiltrator`, `InfiltrationDirector`, `HomeAttackSequence` |
| 4. Three ways into the safe, a guard looks in | 44d4018 | `SafeDial`, `SafeKnocks`, `MansionSequence.Rooms.cs` |
| 5. Deeds, SPAI's question, ending | 6999291 | `PlayerDeeds`, `MansionSequence.Spai.cs`, `relay/` |
| 6. Listen, knock, lift, turn over, hold to the light, search | 493f161 | `EarToDoor`, `KnockSurface`, `SheetLift`, `HandProp` |
| 7. The tenth man talks in the gallery; the watcher | 80033db | `Infiltrator.Visit.cs`, `MansionSequence.Visitor.cs`, `Watcher.cs`, `TokyoCity` |
| 8. Rope lift, gallery to basement | aed5062 | `RopeLift`, `MansionSequence.Lift.cs`, `MansionViews` |
| Design answers after v22: a door for him in small rooms, backs of the letter and order card, plan note | the commit after 'Handoff v9' | `Infiltrator.Visit.cs` (DoorPlan), `MansionSequence.Visitor.cs`, `Staging` |

Also in 80033db: with only one glass wall, the garage car now faces out of the opened wall. Before, it could face a closed one.

## Checked, and how (outside Unity)

- C# compiles against stub Unity references. That is not the Unity Editor.
- Home fight: 40 simulated fights (5 rooms, 2 positions, 4 styles), all end 10/10. Guard look-in: 60 runs, none stuck.
- The tenth man's visit through the hall: 120 runs (5 rooms, 4 positions; calm, gun pointed, shot, grabbed, punched), none stuck, he never attacks and never comes closer than 2.5 m.
- His door: 120 runs (5 rooms, 4 positions, 6 ways of treating him), none stuck, he never comes into the room, and from every position the whole tape and part of the mask show through the gap.
- Wall layout with the lift: 15 cases (5 rooms, 3 positions): the 1.2 m lift fits in all, the painting and safe too.
- The shaft, corridor and house across the street were drawn from the real mesh code in a browser and looked right.

## [UNVERIFIED]

- Nothing here has been seen in Unity, the emulator or a headset.
- Comfort of the turn-around door and the lift; hand grip on the rope; dimming of the real room in a headset.
- The live relay was only type-checked. It needs a redeploy by Tim for the deeds to reach SPAI; without it the canned lines play.
- Frame rate with ten bodies lying in the room.

## Known gaps

- In the small bedroom the gallery hall often doesn't fit (2 of 3 positions). There he now talks from behind a door, which fits in both. The door can be as near as 1.0 m from the player, so he stands about 1.4 m away, always behind the leaf and the wall.
- Idea 9 (study and gallery in either order) is **not built**. It needs turn-around doors on more doors, and those wait for Tim's test of the first one.
- Removing the old `OpeningSequence` code still waits for Tim's approval.

## Next

1. Tim: pull, run **AIQuest > Setup All**, play from the start (`docs/TESTING.md`).
2. Three answers wanted: does the turn-around door confuse or feel good, does the lift feel like going down, is the watcher fair to find.
3. Then idea 9, or fixes from the play test.

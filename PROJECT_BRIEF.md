# AIQuest (working title VR Adventure) — Project Brief & Build Plan

**Ruscella Immersive (Ri) · Creative Director: Tim Howes**
**Version 1.6 · 22 Dec 2026 · Seven ideas for a freer story picked by Tim (`docs/design/freer-story.md`); one fixed spy story: home attack, Tokyo by evening, car, mansion, the AI in the safe (supersedes v1.5; working game name "SPAI", not final)**
**Target: PICO Space Program hackathon, Unity track — submit by 29 Jan 2027 (hard deadline 1 Feb 2027, 12:00 Pacific)**

> This file is the source of truth. The full staging, model list and images are in the design doc: https://claude.ai/artifact/YEVH3YS3MRqNNxjJHu9rcY. Record changes in §9.

---

## 0. How to use this document

- This file and `CLAUDE.md` are the only source documents for the new project. Both live at the repo root.
- The old Quest Adventure repo is **reference only**. Nothing is copied across without being re-read and re-justified. Ideas carry over; files do not.
- Every session starts by reading `CLAUDE.md`, this brief and the latest `docs/handoffs/handoff-vN.md`.
- Update §9 (Decision Log) whenever a decision changes. Never let this file drift from reality.

---

## 1. The vision and the product

### The guiding principle

**SPAI is a mind game.** The player is the same person they were before they put the headset on. They don't become James Bond, but they face the challenges he faces, and they come out feeling more capable and competent than when they went in.

Check every scene, puzzle, line and feature against this:

- **The player stays themselves.** No spy name, no invented past. It starts and ends in their own home, and characters speak to them as an ordinary person pulled into this.
- **Realism serves focus.** It is there so the player can concentrate on the task at hand.
- **Changes of place tie the player to the story.** Each new environment has a reason in the plot.
- **Challenges need critical and logical thinking.** The game never solves a problem for the player.
- **Characters give clues through their words and their demeanor.** Reading people is part of the game.
- **The player has real choices.** There should be more than one way to solve a problem, and the phone is used sparingly, for twists and triggers. It never directs the player step by step.

### The seven ideas that carry it (Tim, 22 Dec: "All seven, in order")

1. The phone speaks five times. Light, sound and objects lead the player instead.
2. The turn-around door: open it, a second of darkness, and the player turns to find a new place in the same room. Nothing spins.
3. The tenth man never fires, and talks in the mansion if he was spared.
4. Three clues let the player work out that the Director sent the men.
5. Three ways into the safe: work out the code, feel for the clicks, or knock and get an answer.
6. The ending names what the player really noticed, worked out and decided. No score.
7. A rope lift to the basement, where only the shaft moves.

Build order, values and lines: `docs/design/freer-story.md`. It wins wherever the steps below still describe phone directions, hints or a single route. Ideas list with reasons: https://claude.ai/artifact/BYWHfFbX1P1jz1yEEfvAKg

### The product in one paragraph

You put on the headset and see your own room. A phone rings on your real table. An unlisted contact has written two words: *Take cover.* Someone runs past the window. Three beeps, and the far wall of your home blows open. Ten infiltrators come through the hole, the windows and the doorways, hidden by your real walls and furniture until they step clear. Your controller is the gun. When the smoke thins, the phone buzzes: *Are you alive?* Then a ticket: *Get to Tokyo.* You tap it, and your living room is a hotel room 25 floors above the city. A car key slides under the door. The car is waiting around your own chair, and a dark tunnel later you are at a mansion at night, guarded by the same masked crew. You search it room by room, work out a code, and open the basement safe. Inside is SPAI, an AI that has been waiting for you. **It has to feel like it is really happening, in your own home.**

The first story is fixed. AI-written stories and locations come after this one works (see §11).

### The 30 steps (22 Dec)

Steps 1–21 follow Tim's list. Tim then dropped the driving scene and set the destination: a mansion at night, the same masked enemies as guards, and an AI in the basement safe.

| Steps | Beat | How much of the room changes | Release |
|---|---|---|---|
| 1–3 | Setup: launch, map the room (second visit: load it and confirm) | Room intact | Must ship |
| 4–7 | Warning: phone rings, player picks it up, "Take cover", someone passes the window | Objects appear | Must ship |
| 8–9 | Breach: three beeps, explosion, smoke, ear ringing; a gun glints (the controller) | One wall blown open | Must ship |
| 10–12 | Fight: 10 infiltrators, gun and hand-to-hand; still in the player's home | One wall open | Must ship |
| 13–16 | Orders: "Are you alive?", thumbs-up, "Get to Tokyo", flight ticket | One wall open | Must ship |
| 17 | Tokyo in the evening: hotel room, 25th floor, two walls become full-height windows | Two walls open | Must ship |
| 18–21 | Keys: a knock, an envelope under the door (photo and address of a mansion, car key; "Basement. Open the safe."); a car beeps far below | Two walls open | Target |
| 22–25 | Car: dim parking garage; the car stands around the player's real chair; sit, start, about ten seconds of tunnel lights | Two walls open, real floor and chair visible; dark during the ride | Target |
| 26 | Arrival at night: headlights on a tall front door in a real wall | One wall open | Target |
| 27 | Study: search by phone light; guards pass outside; first clue | Two walls (view and door) | Target |
| 28 | Gallery: ambush by four guards, two at a time; second clue | Two walls (view and door) | Target |
| 29 | Basement: a plan of the player's own home is the last clue; dial the safe open | Two walls (view and safe) | Target |
| 30 | SPAI wakes and talks (live Opus 5.6); the player chooses its fate; home, hole still in the wall, last text, title | One wall open | Target |

**Floor and target.** Steps 1–17 must ship. Steps 18–30 are the target for 29 Jan. Early endings if needed: the Tokyo view (17), or the car's beep (21).

### The "show" moment (what the demo video must capture)

1. The phone rings on the real table. *Take cover.*
2. Three beeps, and a real wall blows open.
3. Infiltrators appear from behind the player's own walls and furniture; the player fights back.
4. The ticket is tapped and the room becomes Tokyo.
5. The safe opens and SPAI talks to the player about how they played.

---

## 2. Competition fit

| Requirement / criterion | How we answer it |
|---|---|
| Unity track, PICO platform | PICO is the primary target; built on the PICO Unity SDK setup already proven in the Disc Golf project |
| Demo video < 3 min on PICO device or PICO emulator | Captured in the PICO emulator's built-in rooms (hero room: Living Room Day). Quest 2 footage is **not** valid for the video |
| GitHub repo + installable APK + test instructions | Repo public from week 1; `docs/TESTING.md` maintained as we go |
| Innovation & creativity | Your real room becomes the stage without being replaced; a wall of your own home blows open, and you fight in it |
| Spatial experience design | Infiltrators enter through the breached wall, real windows and doorways, and are hidden by real furniture and walls (occlusion); cover-based combat; Tokyo windows sit on the real walls |
| Technical implementation | Room understanding + occlusion + wall breach + enemy waves + gun and melee combat, all on standalone |
| Polish & presentation | Week 5 is reserved entirely for polish and the video |
| Bonus: Best Use of Frontier Models | Needs AI inside the app. SPAI, the AI in the safe, is played live by Claude Opus 5.6: it reacts to how the player played and answers one question. The Director's text after the fight is a second, smaller live moment. Both have canned fallbacks |
| XR App Port prizes | **Not eligible:** they are for existing apps ported to PICO; this is a new project |
| Bonus: Best Use of Agentic Workflow | Built by Claude Code to a CLAUDE.md, with spike reports, checkpoints and handoffs in the repo; shown in the README and the video |

**Checked in the [official rules](https://pico-space-program.devpost.com/rules) on 22 Dec:** submissions close 1 Feb 2027, 12:00 Pacific. Four criteria at 25% each: innovation, spatial design, technical implementation, polish. The main tracks do not require AI inside the app. No third-party branding, and no identifiable people other than the entrants. The video must show real captured gameplay, and the submission must list the AI tools used. **Still to confirm:** that nothing we use counts as an "unreleased PICO tool or feature".

---

## 3. Scope

### 3.1 The first story (fixed)

Steps 1–30 above; 1–17 are the floor. The same for every player.

- **The Director** is an unlisted contact who only texts. Never seen.
- **The infiltrators:** ten masked fighters from one model, in four waves, at most three on their feet at once (starting values, to tune).

| Wave | Infiltrators | Entry |
|---|---|---|
| 1 | 2 | The breach |
| 2 | 3 | Breach and window |
| 3 | 3 | Doorway and window |
| 4 | 2 | Doorway and breach, closing in for hand-to-hand |

Rooms without a labelled window or door use the breach, or cover behind the largest furniture.

**The car (22–25).** An open-top two-seater whose driver's seat sits on the real chair from the room scan (the sofa if no chair is labelled; CHAIR labels in the emulator are [UNVERIFIED]). Sitting is not required: a start button works too. During the ride the car stays still; only light bands, sound and vibration move.

**The mansion (26–29).** Each mansion room takes over the player's real room in turn. A door appears on a real wall; opening it goes dark for a moment and the next room forms around the player. Where possible the next door is on a different wall, so the player crosses the room and never walks into a wall. In each room one wall opens onto a view and another holds the door or safe (never more than two). Real furniture keeps its place under virtual dust sheets in dim light and works as cover. The phone is the flashlight.

| Room | View | Play | Clue |
|---|---|---|---|
| Study | Moonlit garden window | Quiet search, guards' footsteps outside | Stopped clock: 7 |
| Gallery | Long dark hall of paintings | Four guards, at most two at once | Behind the crooked painting: 4 |
| Basement | Bare concrete | Solve the last clue, turn the dial | Plan of the player's home with a red mark per infiltrator: 10 |

**The code: 7, 4, 10.** A letter in the study gives the order: "First the hour the old man died. Then what his painting hides. Then how many we sent." The safe also opens by feeling for the right clicks, or by knocking and listening to SPAI knock back. A stuck player gets a sound or a light from the room, never a text. A wrong code only resets the dial. The plan is drawn from the room scan and that data stays on the device. Rooms, clues and code are data, so later stories can swap them.

**Guards:** the infiltrators, unchanged, with the same combat and safety rules.

**SPAI (30).** A floating light that pulses when it speaks; no character model. One `/spai` request, sent on entering the basement with a play summary (fight, cover used, time in the house so far, hints used), returns strict JSON: opening words and answers to three fixed questions ("What are you?", "Who attacked my home?", "Why me?"). The player asks one. Facts are fixed by the game; the AI only words them. Late or offline: canned lines. Text first; a spoken voice is a COULD (service not chosen).

**The choice.** SPAI reveals that the Director sent the men: the crew has opened the safe many times, but SPAI never spoke to them, so the Director needed an angry stranger to wake it. The player lets SPAI escape into the phone, or sends it to the Director. Both return home; only the last text differs ("Thank you. I'll be in touch." or "Good work. Forget tonight.").

Build values (placement, letter, hints, guard waves, SPAI's lines, data block): `docs/design/mansion.md`.

### 3.2 Later: the talking characters

The Sovereign (ally-or-not) and the Opponent (true believer), with live conversation, trust and generated missions, are held for the AI story phase (§11). They are not in the first release.

### 3.3 Fitting any mapped room

Tim's rule (22 Dec): environments, furniture and objects must work in whatever room was mapped. No scene may depend on one layout.

- **One room plan.** After mapping, a `RoomPlan` gives real pieces roles: main surface, seat, cover spots, entrance, view walls, clear wall stretches, clear floor. Scenes ask for a role, never for a fixed position. Every pick and fallback is logged.
- **Adaptive pieces.** Wall pieces go on any clear stretch; views continue past the wall's edges; furniture covers (dust sheets) stretch to each real box; small objects sit on any surface; stand-ins fill gaps.
- **Stand-in safety.** Never a virtual seat. Stand-in crates sit near walls and fade as the player comes close.

| Missing | Use | Then |
|---|---|---|
| Table | Any surface under 1.2 m | Small virtual stand by a wall |
| Chair | Sofa, then bed | Stand and press start |
| Window | Footsteps behind the farthest wall; enemies use the hole and door | Enemies step out from behind furniture |
| Door | Placed on a clear stretch of wall | Door in a stand-in wall |
| Clear stretch for the breach | Narrower hole | Hole above the furniture that enemies shoot through, then a stand-in wall |
| Second free wall | Same wall, one opening at a time | Leave out the view; keep the door or safe |
| Cover | Covered crates near walls | Enemies stay in the openings |
| Walls (open plan) | Stand-in wall sections at the edge of the mapped floor | Ask the player to map again |

**Size, by clear floor (starting values, [UNVERIFIED]).** Small, under 2 × 2 m: two enemies at once, shooting from the openings, no hand-to-hand; car reduced to seat, wheel and dashboard; the player turns to the next mansion door instead of crossing. Large, over 4 × 4 m: story objects stay within about 4 m of the player. The total stays ten infiltrators.

**Test rooms (Editor, simulated):** living room, small bedroom, L-shape, nearly empty, open plan with two walls. A scene is done when it plays through in all five.

### 3.4 MoSCoW (the cut lines that protect the deadline)

**MUST (no submission without these)**
- PICO build running steps 1–17 from start to finish, ending cleanly wherever the release stops
- Occlusion: real walls and furniture hide the infiltrators
- Every shipped scene plays in all five test rooms (§3.3)
- Wall breach on a clear stretch of the farthest suitable wall: three beeps, explosion, hole, smoke, ear ringing
- Gun on the controller; ten infiltrators in waves; player health, hits, retry
- Phone with texts, thumbs-up and ticket
- Tokyo hotel: at least one real wall becomes a full-height window with layered depth
- `SimRoomProvider` for editor testing and as a fallback
- Everything playable with controllers alone
- Demo video, repo, APK, test instructions

**SHOULD**
- Steps 18–21: envelope, car key, beep
- Steps 22–25: garage, car around the real chair, tunnel ride
- Steps 26–30: mansion rooms, clues, safe, SPAI, both endings
- The seven ideas, in the order of `docs/design/freer-story.md`. The phone and the tenth man come first because they also improve steps 1–17
- Live SPAI words by Claude Opus 5.6, with canned fallback
- Hand-to-hand combat
- Hand-tracked phone
- Second Tokyo window wall
- Live Director text by Claude Opus 5.6, with canned fallback
- Saved room loaded and confirmed on the second visit

**COULD**
- SPAI's spoken voice
- Quest 2 build of the same project
- Spatial audio tied to room geometry

**WON'T (this release)**
- Driving, chase and full VR
- AI-generated stories and locations; characters with live AI conversation or speech (short picked replies with fixed answers are in)
- Multiplayer, saving progress, store publishing
- Asset Store environment packs

---

## 4. Platform strategy

- **Primary: PICO** (PICO 4 / 4 Ultra / Space Pro class devices, plus the PICO emulator). Unity 6000.3.25f1 (the version PICO's SDK and templates target; see Spike 0) and the PICO OS 6 SDK (`com.bytedance.pico.xr`); the legacy PICO Unity Integration SDK is rejected by the guide.
- **Emulator rooms:** PICO Emulator 6.3+ ships six built-in rooms (Living Room, Bedroom, Museum; Day and Night) with simulated planes and room mesh. Switch with `pico-cli emulator config set background livingroom_day`. No way to import a custom room has been found; our own layouts go through `SimRoomProvider` and are labelled simulated.
- **Secondary: Meta Quest 2+** (Tim's physical test device).
- **Rule:** all gameplay code talks to *our own* thin interfaces (`IRoomProvider`, `IVoiceInput`, `IPlatformInput`). Only small adapter classes know which headset they are on.
- **Week-0 decision (from the spike):** keep one project with two build targets if the PICO OS 6 SDK allows an OpenXR-compatible path; otherwise PICO-first and the Quest port becomes a SHOULD in week 5. Either way, gameplay code never calls a vendor SDK directly.
- **Hands for the phone, controller for the gun.** The controller becomes the gun when picked up and can be put down again. Whether PICO tracks a resting controller and bare hands together is **[UNVERIFIED]**; the fallback is a glowing virtual gun on a real surface that the controller grabs. Everything must also work with controllers alone.

### PICO features we use

| Feature | Use | Status |
|---|---|---|
| Scene Capture / plane detection / spatial mesh | Walls, doors, floor, furniture → `IRoomProvider`; room mesh as occluder | MUST, verify in spike (emulator rooms on 6.3.0: identity plane rotations, floor at y = 0.40 m) |
| Passthrough (video see-through) | Always on: the real room is the stage | MUST |
| Hand tracking | Pinch UI, punches, push-to-talk gesture | MUST |
| MR Safeguard | Player safety during combat | SHOULD |
| SecureMR | Recognise a real object and write it into the story | COULD |
| Spatial audio | Voices and gunfire placed in the room | COULD |

---

## 5. Architecture

### 5.1 Stack

- Unity 6000.3.25f1 + URP: the version PICO's SDK and templates target (the hackathon guide asks for 6000.6.x but the rules set no version; see Spike 0).
- Occlusion: room mesh rendered with a depth-only material so virtual characters and props are hidden behind real furniture.
- XR Interaction Toolkit for grab, poke and pinch; XR Hands.
- AI Navigation package (`NavMeshSurface`) baked at runtime from the room floor minus furniture.
- Rigged humanoids + animations from Mixamo (free; three characters, no asset library).
- Lip sync: open-source amplitude/phoneme lip sync driven by the TTS audio (choose in week 3).
- **Cloud relay (serverless function)** holding all API keys. The APK never contains a key.
  - `POST /director` → Claude (larger model) → scene and story JSON
  - `POST /spai` → Claude Opus 5.6 → SPAI's opening words and three answers, one JSON reply (to be built)
  - `POST /talk` → speech-to-text → Claude (fast model) → JSON reply → text-to-speech → audio + JSON
- Models: `claude-opus-5-6` for anything the Director writes; `claude-haiku-5-5` for live dialogue in the later phase. Response time through the relay is **[UNVERIFIED]**.

### 5.2 System map (full system; the first release uses only the room, breach, combat and phone parts)

```
RoomProvider (PICO / Meta adapters) ──► RoomModel (floor, walls, furniture boxes, centre, size)
                                              │
Onboarding (3 hand-poke panels) ──► StorySession (answers, act, trust, inventory, events log)
                                              │
DirectorClient ──► /director ──► MissionPlan JSON (3 acts: world, props, characters, goals)
                                              │                  └─ fallback: StreamingAssets/mission_fallback.json
ActRunner (state machine: Load → Reveal → Play → Resolve → Transition)
   ├── RoomStager     — picks hiding spots and entrances, transforms furniture into story objects, sets lighting tint
   ├── Occluder       — room mesh as depth mask
   ├── CharacterManager
   │     ├── CharacterBody   — animation, NavMesh movement, look-at, lip sync, hit reactions, ragdoll
   │     ├── CharacterBrain  — state machine (Idle, Talk, Wary, Hostile, Combat, Defeated, Allied, Gone)
   │     └── DialogueClient  — push-to-talk → /talk → speak reply → apply actions
   ├── CombatSystem   — pistol, projectiles, health, cover, punches, blocks
   ├── WallRevealer   — opens mapped walls one at a time (window or dissolve) onto a backdrop; closes them in reverse
   └── PassthroughController — passthrough on everywhere except opened walls; tint
```

### 5.3 The one rule that makes the characters work

**The LLM decides, the game executes.** Each `/talk` reply is strict JSON:

```json
{
  "say": "You're not who they said you'd be.",
  "emotion": "suspicious",
  "action": "none | approach | step_back | give_item | follow_player | leave | draw_weapon | attack_melee | surrender",
  "trust_delta": -10,
  "memory": "Player lied about being from the embassy."
}
```

- `action` comes from a fixed whitelist per character and state. Anything unknown is ignored.
- The game, not the LLM, owns health, trust thresholds and win/lose. The LLM can *start* a fight; it cannot decide who wins.
- Each request carries: character persona, goal, current state, trust, the last ~10 exchanges, the `StorySession` events log, the act's goal, and the list of real furniture in the room.

### 5.4 The MissionPlan JSON (director output, AI story phase only)

Strings, not enums, everywhere, so the AI's vocabulary can grow. Shape (to be finalised in week 2):

```json
{
  "title": "...",
  "acts": [
    {
      "name": "...", "briefing": "...", "goal": "...",
      "staging": { "palette": ["#1b2a3a","#c9a227"], "light_tint": "cold blue", "atmosphere": "fog|dust|rain|none", "transforms": [ { "furniture": "TABLE|SOFA|CABINET|DOOR|WALL", "becomes": "command console", "story_tag": "intel" } ], "wall_reveals": [ { "wall": "largest|facing_player|behind_player", "mode": "window|dissolve", "backdrop": "city skyline, 50th floor, dusk" } ] },
      "props": [ { "kind": "crate|desk|terminal|lamp|barrel|...", "on": "TABLE|FLOOR|WALL|ANY", "count": 3, "interactive": "none|grab|open", "story_tag": "keycard" } ],
      "characters": [ { "role": "sovereign", "name": "...", "entrance": "behind_sofa|door_frame|wall_corner", "persona_notes": "...", "opening_line": "..." } ]
    }
  ]
}
```

### 5.5 Visual direction

- **Realistic.** It should look like it is happening in the player's home.
- **Few models, made well.** Tripo: phone, infiltrator (also the mansion guards), car key, open-top car (cabin opened up in Blender). Blender: pistol, breach edge and rubble, hotel window wall, safe. Everything else is simple shapes, images, light, particles and sound.
- **Budgets (starting targets, check in the emulator):** infiltrator 20k triangles, car 25k, props 3–8k, textures 2K or smaller.
- **Tokyo depth:** real 3D for the window frame, sill and the hotel's own outside wall; simple textured blocks for the nearest towers; flat images for the street and skyline.
- No Asset Store environment packs. No real brands or signs.
- The real room stays visible except where a wall is opened. Light and passthrough dim for the garage, tunnel and mansion, but the real floor and furniture stay readable whenever the player can walk.
- Garage pillars, tunnel lights, mansion doors, clock, letter and paintings are simple shapes with images. SPAI is light and particles.

### 5.6 Safety in a real room

- Infiltrators may advance but stop about 1.5 m away, and never run at the player. Melee is telegraphed (a wind-up the player can see).
- The blast is one flash, never a strobe; ear ringing has a volume limit.
- Enemy shots are slow, visible tracer rounds the player can dodge by leaning or ducking. No sprinting needed.
- Combat space is checked against clear floor; small rooms get the small-room version in §3.3.
- MR Safeguard / boundary stays enabled.

---

## 6. Build plan (6 weeks)

Each week ends with a **checkpoint**: Claude Code builds, deploys and captures logs; Tim reviews in the headset or emulator and records a clip. Nothing moves to the next week on a red checkpoint.

### Week 0 · 21–27 Dec · Spike & setup (holidays, light)

- Register for the hackathon; read the official rules; record the deadline and the "unreleased tools" rule in §9.
- Create the new Unity project from PICO's OpenXR template, reusing the Disc Golf project's PICO setup where it agrees (Claude Code reads Disc Golf's `Packages/manifest.json` and `ProjectSettings` first; report only).
- New GitHub repo, pushed from commit one. `.gitignore` for Unity.
- **Spike A:** blank MR scene on the PICO emulator with passthrough + hand tracking.
- **Spike B:** read room data in the emulator's built-in rooms through the Unity OS 6 SDK (floor, walls, doors, furniture labels, room mesh) and log it. Confirm which labels exist, especially doors.
- **Spike E:** in Living Room Day, render the room mesh as a depth mask and walk a capsule behind the sofa; swap one table for a tinted overlay with a dissolve; open the largest wall as a window onto a skyline backdrop. Three clips.
- **Spike C:** same scene on Quest 2 (decides one-project vs. PICO-first).
- **Spike D:** relay hello world: APK → serverless function → Claude → text shown in headset.
- **Checkpoint 0:** 5 spike reports in `docs/spikes/`. Decide §4 platform rule.

### Also in week 0 · from 22 Dec

- Home attack (steps 3–14) built with placeholders; played by Tim in the Editor. Next: Tokyo, envelope and key with placeholders. Pistol in Blender.
- **Review:** steps 1–21 in the Editor.

### The seven ideas in this plan (rows of `docs/design/freer-story.md`)

- Week 1: rows 0–3. Week 2: rows 4–6. Week 3: rows 7–9.
- A row that isn't working by Checkpoint 3 (17 Jan) moves to after the hackathon. These weeks are a target, not an estimate from measured speed.

### Week 1 · 28 Dec–3 Jan · Home attack on PICO

- Room plan and the five test rooms. Home attack running in the PICO emulator (not yet run there); fixes and tuning. Garage, car and ride with placeholders.
- Models: phone, first infiltrator.
- **Checkpoint 1:** the home attack in the emulator's living room and in all five Editor test rooms.

### Week 2 · 4–10 Jan · Mansion, first half

- Moving between rooms, the study, the safe and SPAI with placeholders. Live text through the relay.
- Models: final infiltrator with moves, breach edge and rubble.
- **Checkpoint 2 (go/no-go):** steps 1–17 in one run in the emulator, and SPAI answering live. If red, stop adding scenes.

### Week 3 · 11–17 Jan · Mansion, second half

- Gallery fight, clues, both endings.
- Models: hotel window wall, car, car key.
- **Checkpoint 3 (go/no-go):** all 30 steps with placeholders. If red, choose an early ending.

### Week 4 · 18–24 Jan · Finish

- Sound, smoke, light, tuning; SPAI's voice if on track. Quest 2 build attempted. Model: safe, in by 24 Jan.
- **Checkpoint 4:** the complete first release on PICO.

### Week 5 · 25–31 Jan · Polish & submit

- Bug fixing only; no new features after 26 Jan.
- Demo video (< 3 min) to Appendix B, title card in Ri branding, `README.md`, `docs/TESTING.md`, APK release.
- **Submit by Fri 29 Jan.** Sat 30–Sun 31 Jan are buffer only.

**Cut order if time runs short:** SPAI's voice → hand-to-hand → hand-tracked phone → second Tokyo window → gallery (two-number code) → garage and car (the key leads straight to the front door) → mansion (end on 21 or 17). Never cut the breach or the occlusion.

---

## 7. Risks

| # | Risk | Early sign | Fallback |
|---|---|---|---|
| 1 | Emulator room data doesn't reach Unity, or lacks doors | Spike B logs empty or no DOOR label | `SimRoomProvider` with a hand-made layout of the emulator living room (labelled simulated); use wall corners instead of doors |
| 1b | Occlusion looks wrong (characters visible through furniture, or flicker) | Spike E clips | Box colliders from furniture bounds as occluders; keep characters fully in view until they step out |
| 1c | Walls not labelled or misaligned in the emulator rooms, so the window doesn't fit the wall | Spike E wall clip | Derive walls from the room mesh bounds; or place the window as a framed panel on the largest flat vertical plane |
| 2 | Voice round-trip too slow (> 4 s) | Week 3 timings | Faster model, shorter replies, filler lines, stream TTS, cache the opening lines |
| 3 | LLM breaks the JSON | Parse failures in logs | Strict schema in the prompt, one retry, then a safe canned line |
| 4 | Characters look bad or float or clip in a real room | Week 3 clips | Fixed "stage marks" on the floor; simpler movement; hologram style for the Director |
| 5 | Scope: all 30 steps by 29 Jan | A go/no-go checkpoint (10 or 17 Jan) is red | Cut order and early endings in §6 |
| 5b | The car doesn't fit the player's room, or no chair is found | First placeholder test | Keep the garage dark and light only the cabin; use the sofa, or stand and press start |
| 5c | Moving between mansion rooms confuses or disorients players | First two-room test | Fade fully to dark, keep real furniture in view, add a floor marker at the door |
| 5d | Players get stuck on the code | Tim's testing | Earlier sound and light nudges; two routes into the safe need no code |
| 6 | Combat unsafe in small rooms | Tim's own testing | Standoff mode, no enemy approach |
| 7 | API cost spike | Relay logs | Per-session call cap on the relay; Haiku for dialogue |
| 7b | PICO can't track a resting controller and bare hands together | First test on the emulator or a device | Virtual gun on a real surface; controllers-only play |
| 7c | The room lacks a piece a scene needs | Room plan log; the five test rooms | Fallbacks in §3.3 |
| 8 | Repo lives on one machine | — | Push after every checkpoint. Non-negotiable |
| 9 | Holiday weeks lose time | Week 0–1 | Week 0 is spikes only; nothing on the critical path depends on 24–26 Dec |

---

## 8. Lessons carried over from Quest Adventure (do not relearn these)

1. Read the actual source and verify asset reality before writing code. Never fix from a summary.
2. Device (or emulator) observation is the only proof. A clean compile proves nothing about what the player sees.
3. Report-only pass before anything destructive. Tim approves deletions.
4. Store listings that say "URP compatible" are claims, not facts. Verify shaders in-project.
5. No Asset Store environment packs. They cost us months (vegetation shaders, vendor-script compile clashes).
6. Room-load timing: wait for the room to be genuinely available (poll the provider) before onboarding starts.
7. Perimeter placement: outward direction = room centre → edge midpoint, not the edge winding.
8. Keep AI-facing fields as strings, not enums.
9. A handoff doc that isn't committed doesn't exist. Commit `docs/handoffs/handoff-vN.md` with the code.
10. Never pre-qualify a fix as "simple", "surgical" or "obvious".

---

## 9. Decision log

| Date | Decision | Why |
|---|---|---|
| 2026-12-21 | Start a brand-new project; old repo is reference only | Old code locked to Meta SDKs; asset-library approach failed |
| 2026-12-21 | PICO primary, Meta Quest 2+ secondary | Hackathon target; Quest 2 is Tim's test device |
| 2026-12-21 | Three-act arc kept, but generated by Claude in a stylised procedural look | Achievable in 6 weeks; plays to "Frontier Models" bonus |
| 2026-12-21 | Fully interactive characters: talk, shoot-out, fist fight | Tim's creative direction; the core "show" moment |
| 2026-12-21 | Claude API spend accepted; PICO credits to be earned | Needed for director + dialogue |
| 2026-12-21 | Mixed reality, not full VR: the room stays visible; characters emerge from behind walls, doors and furniture; furniture transforms into story objects | Tim's direction; cuts the generated-world risk; plays to spatial design |
| 2026-12-21 | Progressive immersion: one mapped wall per act opens (window, then dissolve); full VR is the later roadmap | Tim's direction; eases players from home into story; same mechanism scales to full VR |
| 2026-12-21 | Follow the hackathon requirements: Unity guide versions, demo filmed in the emulator's built-in rooms | Video must be on PICO device or emulator; no PICO headset |
| 2026-12-21 | Unity project starts from PICO's official OpenXR template (same base as Disc Golf) on **Unity 6000.3.25f1**; Unity OpenXR is the XR provider with the PICO OS 6 SDK features on top | Spike 0: the Devpost rules set no Unity version; PICO's SDK and templates target 6000.3.25f1 with no stated 6000.6 support; Disc Golf already proves this path in the emulator; OpenXR keeps the Quest build possible |
| 2026-12-22 | Theme is spy; Tim's 30-step story replaces the three-question and airport flow | Tim: more action, espionage and fighting |
| 2026-12-22 | One fixed story first; AI-written story and location later | Tim: prove one successful experience, then make it dynamic |
| 2026-12-22 | Garage and car are in; the driving scene is skipped and the player just arrives | Tim's direction; also removes the largest build and the main motion-sickness risk |
| 2026-12-22 | Destination = a mansion at night, guarded by the same masked enemies; the player explores to the basement, works out the code and opens the safe; Tokyo is in the evening (replaces the bank) | Tim: more gameplay with fewer models |
| 2026-12-22 | An AI is what's in the safe | Tim's direction; also the strongest use of a frontier model |
| 2026-12-22 | Every scene adapts to the mapped room: environments, furniture and objects apply to different spaces (§3.3) | Tim's direction |
| 2026-12-22 | Three mansion rooms taking over the real room in turn; code from three clues; SPAI is live Opus 5.6; the Director sent the men; the player chooses SPAI's fate (Tim: "I like it") | Fits 29 Jan; the last clue explains the attack on the player's home |
| 2026-12-22 | Steps 1–17 are the floor, 18–30 the target, with early endings (proposed, in review with this version) | Protects the deadline |
| 2026-12-22 | Pistol is modelled in Blender, not Tripo | Earlier pistols are Asset Store files that can't go in a public repo |
| 2026-12-22 | Keep the Director's text after the fight live as well (proposed, in review with this version) | The Frontier Models prize needs AI inside the app; this covers us if the mansion is cut |
| 2026-12-22 | Realistic look with a few Tripo models, replacing "stylised, from primitives" | Tim's direction |
| 2026-12-22 | Phone = dossier and ticket; controller = gun; hands for the phone | Tim: fewer elements, more action |
| 2026-12-22 | Guiding principle: SPAI is a mind game; the player stays themselves, faces a spy's challenges, and leaves feeling more capable (§1) | Tim's vision for the whole game |
| 2026-12-22 | The phone no longer directs the player step by step; it is used sparingly, for twists and triggers. `docs/design/freer-story.md` §1 says what replaces each message | Tim: the player should feel free to solve things their own way |
| 2026-12-22 | All seven story ideas, in order, before 29 Jan; work can stop after any of them | Tim's pick on the decision card |
| *week 0* | One project / two targets **or** PICO-first | Spike C result |
| *week 0* | Speech-to-text and text-to-speech provider | Spike D + latency test |
| 2026-12-22 | Submission deadline confirmed: 1 Feb 2027, 12:00 Pacific | Official rules |

---

## 10. Roles and working mode

- **Tim:** vision, creative direction, headset and emulator review, the only one who judges how it looks and feels. Records a clip at each checkpoint.
- **Claude (chat):** planning, creative writing (personas, fallback missions, prompts), reviews of clips and logs, weekly handoff.
- **Claude Code:** all implementation, builds, deploys, log capture, report-only diagnostics, commits and pushes.
- Prompts for Claude Code are delivered as plain markdown code blocks.
- One device checkpoint per coherent bundle of related, source-verified changes.

---

## 11. Roadmap beyond the hackathon

- **Phase 1 (hackathon, Jan 2027):** the fixed story, steps 1–30 (1–17 as the floor). Mixed reality; up to two walls open.
- **Phase 2: the drive and the chase.** The tunnel ride becomes a full VR drive, only once the player is seated, and the player finds and chases the target. Left controller steers and handles gas and brake.
- **Phase 3: AI-driven stories.** The mansion's rooms, clues and code are data, which is the first step. Claude Opus 5.6 changes the story and location for each player; the talking characters, trust and MissionPlan (§5.3, §5.4) return.

---

## Appendix B · Demo video shot list (draft, < 3:00)

1. 0:00–0:10 — Title card.
2. 0:10–0:30 — The emulator living room in passthrough. The phone rings on the table: "Take cover."
3. 0:30–0:50 — Someone passes the window. Three beeps. The wall blows open; smoke, ringing.
4. 0:50–1:30 — The gun, then the fight: infiltrators from the hole, window and doorway, hidden by real furniture; one hand-to-hand moment.
5. 1:30–1:45 — "Are you alive?" Thumbs-up. The Director's live text reacts to the fight. "Get to Tokyo."
6. 1:45–2:00 — The ticket is tapped; the room becomes the Tokyo hotel; lean toward the glass and look down.
7. 2:00–2:15 — The car around the real chair; tunnel lights.
8. 2:15–2:42 — The mansion by phone light, a guard in the gallery, the dial, and SPAI talking about how the player played. (If cut, extend 4 and 6.)
9. 2:42–2:58 — How it was built with Claude Code and Opus 5.6 (both bonus prizes need this explained in the video). Ri logo.

(Appendix A, the first Claude Code prompt for Spike 0, has been carried out: see `docs/spikes/00_discgolf_baseline.md`.)

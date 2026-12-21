# AIQuest (working title VR Adventure) — Project Brief & Build Plan

**Ruscella Immersive (Ri) · Creative Director: Tim Howes**
**Version 1.2 · 21 Dec 2026 · Mixed-reality direction: the room stays, the story moves in, one wall at a time (supersedes v1.0 and all Quest Adventure handoffs v1–v16)**
**Target: PICO Space Program hackathon, Unity track — submit by 29 Jan 2027 (hard deadline 1 Feb 2027, 12:00 Pacific)**

> Source of truth for this file: the "VR Adventure project brief" artifact, v1.2 (21 Dec 2026). Keep the two in step; record changes in §9.

---

## 0. How to use this document

- This file and `CLAUDE.md` are the only source documents for the new project. Both live at the repo root.
- The old Quest Adventure repo is **reference only**. Nothing is copied across without being re-read and re-justified. Ideas carry over; files do not.
- Every session starts by reading `CLAUDE.md`, this brief and the latest `docs/handoffs/handoff-vN.md`.
- Update §9 (Decision Log) whenever a decision changes. Never let this file drift from reality.

---

## 1. The product in one paragraph

You put on the headset and see your own room. Three questions: *Who do you want to be? Where do you want to be? What are you in the mood for?* An AI director writes a three-act mission around your answers and your real room. Your room stays your room, but it changes how it feels: the table becomes a command console, the cabinet a weapons locker, the light shifts. Characters step out from behind your sofa, your door frame, the corner of your wall: they talk to you, listen to what you actually say, remember it, and react. Win them over, outwit them, or fight them: a shoot-out using your real furniture as cover, or a fist fight. As the mission builds, the room opens up one wall at a time: a wall becomes a window 50 storeys above a city, then another dissolves into an open field. You are eased out of your home and into the story, never dropped into it. When the mission ends, the walls close and the props fold back into furniture. **The room is always the same. The story inside it is never the same twice.**

### Progressive immersion (the spine of every mission)

| Act | How much of the room changes |
|---|---|
| 1 · Briefing | Room intact. Lighting tint; one or two pieces of furniture transform into story objects. |
| 2 · Encounter | One mapped wall becomes a window onto the story world (e.g. a city skyline from the 50th floor). |
| 3 · Confrontation | A second wall dissolves completely (e.g. into an open field); the room is now part home, part story world. |
| End | Walls close in reverse order; props fold back; the home room returns. |

The same mechanism scales to full VR later: open every wall and the floor, and the room is gone (see §11 Roadmap).

### The "show" moment (what the demo video must capture)

1. Room scanned → three answers given → the furniture transforms into story objects.
2. A character steps out from behind real furniture or a door frame, looks at the player and speaks about *their* scenario.
3. The player answers out loud, and the character answers back, in context.
4. The conversation turns. The Opponent ducks behind the sofa and draws. The player takes cover behind the table and fires back.

---

## 2. Competition fit

| Requirement / criterion | How we answer it |
|---|---|
| Unity track, PICO platform | PICO is the primary target; built on the PICO Unity SDK setup already proven in the Disc Golf project |
| Demo video < 3 min on PICO device or PICO emulator | Captured in the PICO emulator's built-in rooms (hero room: Living Room Day). Quest 2 footage is **not** valid for the video |
| GitHub repo + installable APK + test instructions | Repo public from week 1; `docs/TESTING.md` maintained as we go |
| Innovation & creativity | Your real room becomes the stage without being replaced; AI writes the story, restages your furniture and voices the characters |
| Spatial experience design | Characters hide behind and emerge from real furniture, doors and walls (occlusion); furniture transforms into story objects; cover-based combat |
| Technical implementation | Room understanding + live LLM director + voice conversation + combat, all on standalone |
| Polish & presentation | Week 5 is reserved entirely for polish and the video |
| Bonus: Best Use of Frontier Models | Claude writes the scenes and voices every character |
| Bonus: Best XR App Port | Same codebase also runs on Meta Quest 2+ (secondary build) |
| Bonus: Best Use of Agentic Workflow | Built by Claude Code to a CLAUDE.md, with spike reports, checkpoints and handoffs in the repo; shown in the README and the video |

**To confirm in the official Devpost rules (week 0):** exact submission deadline (registration closes 1 Feb 12:00 PT; judging 1–15 Feb), and that nothing we use counts as an "unreleased PICO tool or feature".

---

## 3. Scope

### 3.1 The three-act arc (hard constraint, now generated)

Each act is a scene in the same real room: its own furniture transformations, lighting tint, props, entrances and character focus.

| Act | Character focus | Player verbs | Typical outcome |
|---|---|---|---|
| 1 · Briefing | **The Director** (handler) | Listen, ask questions, accept mission | Player knows the objective and the stakes |
| 2 · Encounter | **The Sovereign** (ally-or-not) | Talk, persuade, search, pick up items | Trust earned or lost → help or no help in Act 3 |
| 3 · Confrontation | **The Opponent** | Talk him down, outwit him, or fight (guns or fists) | Mission success / failure → room returns |

Setting, genre and tone come from the onboarding answers. The default "spy mission" is just the fallback when the AI call fails.

### 3.2 The characters (carried over from the May character design)

- **The Director:** authority with a hidden cost. Professional by default; warmer or more urgent as the player performs. Appears as a hologram or a figure on the far side of the room.
- **The Sovereign:** smart, cautious, the emotional core. Trust has three stances: *Closed → Considering → Allied*. If trust drops below 20, she leaves for good and Act 3 gets harder.
- **The Opponent:** a True Believer. Certain, patient, few words. Resolution paths: **fight, outwit, disarm, negotiate**.
- **Goal gravity:** every character bends the conversation back toward their own objective. The player's actual words (not intent categories) go into the character's context.
- **Consequences:** rudeness or going off-mission makes characters go quiet, leave or withdraw help.

### 3.3 MoSCoW (the cut lines that protect the deadline)

**MUST (no submission without these)**
- PICO build: room load → onboarding → 3 acts → mission end → room restored
- Room staging: furniture transforms into story objects (fitted overlays with a dissolve), per-act lighting tint
- Occlusion: the room mesh hides characters behind real furniture, doors and walls
- Characters enter from behind furniture or door frames chosen from the room data
- Progressive wall reveal: one mapped wall per act from Act 2 becomes a window onto a story backdrop (360 image or skybox seen through a stencil portal fitted to the wall plane)
- Simulated room provider (`SimRoomProvider`) for editor testing and as a fallback
- Claude-generated scene and story JSON, with a canned fallback
- 2 embodied characters (Sovereign, Opponent) + Director (voice + simple visual)
- Push-to-talk voice conversation with all three
- Shoot-out with the Opponent: grabbable pistol, enemy fire, health, hits, win/lose
- Demo video, repo, APK, test instructions

**SHOULD**
- Fist fight path (punch hits, block, telegraphed enemy swings)
- Trust system driving Act 3 (Sovereign helps or leaves)
- Characters taking cover / moving around real furniture
- Quest 2 build of the same project

**COULD (only if weeks 1–4 finish early)**
- Wall fully dissolving with low-poly depth layers (parallax), not just a flat backdrop
- SecureMR: a real object in the room recognised and written into the story (PICO-only wow)
- Spatial audio tied to room geometry
- Player-chosen voice persona or character appearance variations

**WON'T (this phase)**
- Multiplayer, shared anchors
- Replacing the whole room with a VR world (later phase: §11 Roadmap)
- Large asset libraries, realistic vegetation, Asset Store environment packs
- Saving progress between sessions
- Store publishing

---

## 4. Platform strategy

- **Primary: PICO** (PICO 4 / 4 Ultra / Space Pro class devices, plus the PICO emulator). Unity 6000.3.25f1 (the version PICO's SDK and templates target; see Spike 0) and the PICO OS 6 SDK (`com.bytedance.pico.xr`); the legacy PICO Unity Integration SDK is rejected by the guide.
- **Emulator rooms:** PICO Emulator 6.3+ ships six built-in rooms (Living Room, Bedroom, Museum; Day and Night) with simulated planes and room mesh. Switch with `pico-cli emulator config set background livingroom_day`. No way to import a custom room has been found; our own layouts go through `SimRoomProvider` and are labelled simulated.
- **Secondary: Meta Quest 2+** (Tim's physical test device).
- **Rule:** all gameplay code talks to *our own* thin interfaces (`IRoomProvider`, `IVoiceInput`, `IPlatformInput`). Only small adapter classes know which headset they are on.
- **Week-0 decision (from the spike):** keep one project with two build targets if the PICO OS 6 SDK allows an OpenXR-compatible path; otherwise PICO-first and the Quest port becomes a SHOULD in week 5. Either way, gameplay code never calls a vendor SDK directly.
- **Design for hands first, controllers optional.** Space Pro defaults to eyes + hands. Guns work best with controllers, so support both: pinch-to-fire with hands, trigger with controllers.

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
  - `POST /talk` → speech-to-text → Claude (fast model) → JSON reply → text-to-speech → audio + JSON
- Models: `claude-sonnet-5-5` for the director, `claude-haiku-5-5` for character dialogue (speed). Swap if latency or cost says otherwise.

### 5.2 System map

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

### 5.4 The MissionPlan JSON (director output)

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

- **Stylised, procedural, cohesive.** One URP lit material and one unlit material, tinted at runtime. A tiny set of tileable textures. Props built from primitives with bevels and colour.
- Wall backdrops are 360 images or skybox scenes in the project's stylised palette (a skyline, a field, a harbour), shown through a stencil window on the wall plane. A small curated set of backdrops; the director picks one by tag. No Asset Store environment packs.
- The real room stays visible except where a wall is opened. Story objects are stylised overlays fitted to each furniture's bounding box, revealed with a dissolve, with the real object still readable underneath or at the edges.
- Characters are the only detailed meshes in the project.
- Readability over realism: the judges watch a 3-minute video.

### 5.6 Safety in a real room

- Enemies never charge the player. Melee is telegraphed (wind-up the player can see), and the enemy closes in only to a safe distance.
- Enemy shots are slow, visible bolts the player can dodge by leaning or ducking. No sprinting needed.
- Combat space is checked against room size; small rooms get a "standoff" version (cover and lean, no movement).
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

### Week 1 · 28 Dec–3 Jan · Room → stage

- `IRoomProvider` + `RoomModel`; `SimRoomProvider` first, then the PICO adapter.
- `Occluder`: room mesh as depth mask.
- Onboarding: 3 hand-poke panels → `StorySession`.
- `RoomStager` v1: hiding spots and entrances from room data; furniture transformations and lighting tint from the **fallback MissionPlan JSON**.
- Runtime NavMesh bake from the room.
- **Checkpoint 1:** scan → answer → furniture transforms → a placeholder figure emerges from behind the sofa → press "end" → props fold back. Clip recorded.

### Week 2 · 4–10 Jan · Director + Act flow

- `DirectorClient` → `/director` → MissionPlan JSON; validation, timeout (20 s) and fallback.
- `ActRunner` runs all 3 acts with transitions.
- Prefetch: generate during onboarding with a "preparing your mission" moment.
- **Checkpoint 2:** two runs with different answers produce two visibly different stagings of the same room.

### Week 3 · 11–17 Jan · Characters that talk

- Mixamo characters imported (Sovereign, Opponent; Director as hologram/voice). Idle, walk, talk, gesture, hit and death animations.
- `CharacterBody`: NavMesh walk to a spot in the room, look at the player, lip sync.
- `DialogueClient`: push-to-talk (pinch-and-hold or controller button) → `/talk` → speech → JSON actions → `CharacterBrain`.
- Latency cover: listening and thinking gestures, filler lines.
- **Checkpoint 3:** a 2-minute unscripted conversation with the Sovereign where she remembers what the player said earlier.

### Week 4 · 18–24 Jan · Fight

- Pistol (grab, fire with trigger or pinch, ammo, muzzle flash, sound).
- Opponent combat AI: take cover behind real furniture boxes, peek, fire slow bolts; health and hit reactions; defeat ragdoll.
- Player health: hit vignette, "down" state, retry.
- Dialogue → combat hand-off (`draw_weapon`) and combat → dialogue (`surrender`).
- SHOULD: fist fight (hand-velocity punches, block pose, telegraphed swings).
- Trust → Act 3 consequences.
- **Checkpoint 4:** full mission end to end, including at least one fight, on PICO. Quest 2 build attempted.

### Week 5 · 25–31 Jan · Polish & submit

- Bug fixing only; no new features after 26 Jan.
- Audio pass, transition polish, onboarding copy, title card in Ri branding.
- Demo video (< 3 min) to the shot list in Appendix B. Social post for "Most Viral on Social".
- `README.md`, `docs/TESTING.md`, APK release on GitHub.
- **Submit by Fri 29 Jan.** Sat 30–Sun 31 Jan are buffer only.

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
| 5 | Scope: characters + combat + generation in 6 weeks | A checkpoint slips by > 2 days | Cut by MoSCoW: fist fight → Quest build → trust system → generated stagings become curated presets |
| 6 | Combat unsafe in small rooms | Tim's own testing | Standoff mode, no enemy approach |
| 7 | API cost spike | Relay logs | Per-session call cap on the relay; Haiku for dialogue |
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
| *week 0* | One project / two targets **or** PICO-first | Spike C result |
| *week 0* | Speech-to-text and text-to-speech provider | Spike D + latency test |
| *week 0* | Confirmed submission deadline | Official rules |

---

## 10. Roles and working mode

- **Tim:** vision, creative direction, headset and emulator review, the only one who judges how it looks and feels. Records a clip at each checkpoint.
- **Claude (chat):** planning, creative writing (personas, fallback missions, prompts), reviews of clips and logs, weekly handoff.
- **Claude Code:** all implementation, builds, deploys, log capture, report-only diagnostics, commits and pushes.
- Prompts for Claude Code are delivered as plain markdown code blocks.
- One device checkpoint per coherent bundle of related, source-verified changes.

---

## 11. Roadmap beyond the hackathon

- **Phase 1 (hackathon, Jan 2027):** MR with progressive immersion. Room stays; furniture transforms; up to two walls open per mission.
- **Phase 2:** more backdrops and scenes; floor and ceiling reveals; several walls open at once; players can choose how far to go.
- **Phase 3: full VR, as originally designed.** Every wall, floor and ceiling opens; the mapped room becomes the invisible boundary and furniture becomes cover in a fully generated world. Built on the same `WallRevealer`, `RoomStager` and MissionPlan, with richer scene sets.

---

## Appendix B · Demo video shot list (draft, < 3:00)

1. 0:00–0:10 — Title card (Ri purple), one line: *"Your room. Their story."*
2. 0:10–0:30 — The emulator living room in passthrough; three questions answered by hand.
3. 0:30–0:50 — The reveal: the lights shift, the table dissolves into a command console, the cabinet into a locker.
4. 0:50–1:30 — The Director briefs; player asks a real question and gets a real answer.
5. 1:30–2:05 — The Sovereign: the far wall opens onto a city skyline from the 50th floor; a conversation that turns on what the player says.
6. 2:05–2:40 — A second wall dissolves into an open field. The Opponent steps out from behind the door frame: talk fails → he ducks behind the sofa and draws → cover behind the table → shoot-out (or fists).
7. 2:40–2:55 — Mission end: the walls close, the props fold back into furniture.
8. 2:55–3:00 — "A second run, a different mission" montage (Living Room Night, Bedroom) + Ri / PICO logos.

(Appendix A, the first Claude Code prompt for Spike 0, has been carried out: see `docs/spikes/00_discgolf_baseline.md`.)

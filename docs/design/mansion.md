# Mansion build sheet · steps 26–30

Design: https://claude.ai/artifact/YEVH3YS3MRqNNxjJHu9rcY · Rules: `PROJECT_BRIEF.md` §3.1 and §3.3, `CLAUDE.md`.
**`docs/design/freer-story.md` (22 Dec) wins where the two differ.** It replaces the exit gates, the timed phone hints, the phone's directions, the way doors change rooms, the "every number clicks the same" rule, and the way down to the basement.

All numbers are starting values to tune **[UNVERIFIED]**. The data block at the end is meant to be copied to `Assets/StreamingAssets/story/mansion.json`. Role names below follow §3.3; if `RoomPlan` uses other names, the code's names win.

## The story logic (fixed facts)

- Kuroda built SPAI and died in this house. The stopped clock shows the hour.
- The Director's masked crew has held the house since. They have opened the safe many times, and SPAI has never said a word to them.
- The Director sent ten of the same crew to the player's home, so that an angry stranger would come here and SPAI might talk. The guards in the house were not told.
- The player is the first visitor without a mask, so SPAI wakes.

## Rules for every room

- One view opening on `viewWall`, one door or safe on another wall. Never more than two openings.
- **Next door:** on a different wall from the last one where a clear stretch allows. If the plan has only one usable wall, drop the view and keep the door or safe.
- **Opening a door:** touch or grip the handle, or click it. Fade to black within 0.5 s so nobody steps into the wall, swap the room while dark, fade back in. No movement while faded.
- **Dust sheets** over every furniture box. Leave the top of the main surface and the seat uncovered, so real cups and other objects stay visible.
- **Phone light:** a soft cone from the phone (about 35°). Clues are readable only when lit. Controllers alone: the light follows the left controller.
- **Finding a clue** saves a photo of it on the phone (clock, letter, wall, plan). The phone never shows the number as text; working it out is the puzzle.
- **No exit gates** (changed 22 Dec): doors open whenever the player likes. Two of the three ways into the safe need no clue, so nobody can get stuck.
- **When the player is stuck** (changed 22 Dec): after 60 s the next useful thing makes a small sound, and at 110 s it does so again with a light on it. Never a text. Finding anything resets the timer.
- **Small room** (under 4 m² clear): the player turns to the next door instead of crossing; guards stay in the openings; no hand-to-hand.

## Rooms in order

| | 26 Front door | 27 Study | 28 Gallery | 29 Basement |
|---|---|---|---|---|
| Light | Car headlights on the door, then off | Moonlight, blue | Near dark | One weak bulb, cold grey |
| `viewWall` | None | Tall window onto a moonlit garden, 1.2 × 2.2 m | Long hall of paintings, about 12 m deep, up to 3 m wide | Concrete corridor with the bulb |
| `entrance` or a clear stretch | Front door, 1.1 × 2.3 m | Door to the gallery | Door to the basement | None |
| Other wall piece | None | Wall clock, 35 cm, centre 1.6 m high | Crooked painting, 60 × 45 cm, tilted 8°, centre 1.5 m high | Safe, 50 × 50 cm, centre 1.1 m high, so it can be reached sitting down |
| `mainSurface` | None | The letter | None | Plan of the home, 60 × 45 cm, if there is no wall space beside the safe |
| Guards | 0 | 0; footsteps and a light under the door pass about every 12 s | 4, at most 2 standing | 0; footsteps overhead |
| Clue | None | Letter (the order) and clock at 7:00 | "4" scratched behind the painting | Ten red marks |
| Leaves when | Door touched | Letter read and clock lit | Guards down and the "4" lit | Safe opened |

**If a wall piece has no clear stretch:** put it beside the door on the same wall; failing that, stand it on a surface, leaning against the wall. The safe comes first: give it the best clear stretch in the basement, with 0.8 m of open floor in front.

**Gallery fight.** Starts 3 s after the room appears. Wave 1: two gunners from the hall. Wave 2, when both are down: one gunner from the hall and one fighter who steps out from behind furniture, never through the room's real door (that would be a third opening). The data's `entrance` means this. With only one usable wall there is no painting hall, and all the guards come from behind furniture. In a small room both are gunners in the hall opening. Same model and safety rules as the home attack. The painting can't be moved until the fight is over; then touch or grip it to swing it aside.

**To the basement.** The rope lift in `freer-story.md` §8. Without it, or with no clear stretch: during the dark change, play footsteps going down stairs for about 3 s. Nothing moves visually.

**The plan of the home.** Drawn from the `RoomModel`: walls, furniture outlines, doors, windows. One red mark at each entry in `InfiltrationDirector.Entries`. Spread marks that overlap so all ten can be counted. If there are fewer than ten entries (for example after an Editor skip), add the rest at the breach. It must always show exactly ten. The data stays on the device.

## The safe

- **Code: 7, 4, 10.** The dial runs 1 to 12 like a clock, 30° apart.
- Turn: grip the knob and twist, or thumbstick left/right. Editor: arrow keys or mouse wheel.
- Set a number: hold still on it for 1 s, or press the trigger. Editor: Enter.
- Turned slowly, the right number gives a lower double click and a longer vibration (changed 22 Dec). Turned fast, all numbers click alike.
- After three numbers: right, a heavy clunk and the door swings open; wrong, a dull thud and the dial spins back. No limit on tries.

## Step 30: SPAI

A floating light about 12 cm across, brighter while it speaks. It drifts out of the safe to about 1 m from the player, just below eye height. Its words appear beside it.

1. Opening words (live).
2. Three questions to choose from. The player asks one; the answer is live.
3. SPAI asks who the player thinks sent the men (`freer-story.md` §5). Then the truth, always the same fixed line.
4. The choice, with no timer:
   - **Free it:** hold the phone within 25 cm of the light for 1 s (Editor: click the light). The light flows into the phone.
   - **Hand it over:** press SEND TO DIRECTOR on the phone. The light goes out.
5. SPAI's last line, then fade to black for 1.5 s.
6. Home. Sheets and views gone, the breach back in its original place with night behind it. After 2 s the phone buzzes with the last text. After 4 s the title: **SPAI**.

### The live call

`POST /api/spai` on the relay, `claude-opus-5-6`, built like `briefing.mts` (token check, strict JSON schema, server-side fallback, one retry). Send it on entering the basement. The app gives up after 20 s; the relay stops itself at 18 s. If the safe opens first, let the light pulse for up to 3 s, then use the canned lines. Log duration, status and characters.

Request (room labels only, no room geometry):

```json
{ "fight": { "seconds": 140, "shots": 41, "hits": 19, "punches": 3, "knockdowns": 1, "cover": ["SOFA"] },
  "mansion": { "seconds_so_far": 230, "hints_used": 1, "gallery_knockdowns": 0 } }
```

Reply, all strings, plain text: `opening` (at most 40 words), `answer_what`, `answer_who`, `answer_why` (at most 35 words each). Empty, missing or longer than 400 characters means use the canned line for that field.

Prompt content: SPAI is calm, curious and a little lonely; dry humour; PG-13; short spoken sentences. It must mention one real detail from the play summary in `opening`, never invent one, and keep to the fixed facts above. Neither the opening nor the three answers may name the Director or hint at them; the truth line does that.

## States and logs

`[Mansion] state -> front door | study | gallery | basement | safe open | spai | choice | home | title`. Also log each role picked and why, clue found, hint sent, each dial entry, `spai live` or `spai canned (reason)`, and the choice.

Suggested Editor shortcuts: **M** jumps to the front door, **K** to the gallery, **B** to the basement.

## Done when

- All of it plays with mouse and keyboard in all five test rooms, including one-wall and no-table cases.
- The safe can be opened by working out the code, by feel, and by knocking.
- With the relay off, every SPAI line still appears.
- Both endings reach the title.

## Data

```json
{
  "version": 1,
  "code": [7, 4, 10],
  "dial": { "min": 1, "max": 12, "hold_seconds": 1.0 },
  "hints": { "first_seconds": 60, "second_seconds": 110 },
  "rooms": [
    {
      "id": "front_door", "view": "none", "light": "headlights",
      "pieces": [ { "kind": "door", "role": "entrance", "size": [1.1, 2.3] } ],
      "guards": [], "clues": [],
      "hints": ["The front door. It's open.", "Touch the handle."]
    },
    {
      "id": "study", "view": "garden_window", "light": "moonlight",
      "pieces": [
        { "kind": "door", "role": "clear_stretch", "size": [1.0, 2.1] },
        { "kind": "clock", "role": "clear_stretch", "size": [0.35, 0.35], "centre_height": 1.6, "shows": "7:00" },
        { "kind": "letter", "role": "main_surface" }
      ],
      "guards": [], "clues": ["letter", "clock"],
      "letter": "For the night shift.\nIn case I'm not here, the safe:\n\nFirst the hour the old man died.\nThen what his painting hides.\nThen how many we sent.\n\nBurn this.",
      "hints": ["Someone left a letter. Read it.", "The old man's clock stopped when he did."]
    },
    {
      "id": "gallery", "view": "painting_hall", "light": "near_dark",
      "pieces": [
        { "kind": "door", "role": "clear_stretch", "size": [1.0, 2.1] },
        { "kind": "painting", "role": "clear_stretch", "size": [0.6, 0.45], "centre_height": 1.5, "tilt_degrees": 8, "hides": "4" }
      ],
      "guards": [
        { "count": 2, "melee": 0, "entrances": ["view"] },
        { "count": 2, "melee": 1, "entrances": ["view", "entrance"] }
      ],
      "max_standing": 2, "fight_delay_seconds": 3,
      "clues": ["painting"],
      "hints": ["One of those paintings isn't straight.", "Push the crooked painting aside."]
    },
    {
      "id": "basement", "view": "concrete_corridor", "light": "bulb",
      "pieces": [
        { "kind": "safe", "role": "clear_stretch", "size": [0.5, 0.5], "centre_height": 1.1 },
        { "kind": "home_plan", "role": "beside_safe", "fallback": "main_surface", "size": [0.6, 0.45], "marks": 10 }
      ],
      "guards": [], "clues": ["home_plan"],
      "hints": ["Look at the plan by the safe. You know that room.", "Clock, painting, plan. Count the red marks."]
    }
  ],
  "spai": {
    "questions": { "what": "What are you?", "who": "Who attacked my home?", "why": "Why me?" },
    "canned": {
      "opening": "Ten men at your door, four more in the hall, and you still came down here. They open this safe every week. I have never said a word to them.",
      "answer_what": "Kuroda built me to understand people. Then he died upstairs, and they locked me in the dark. My name is SPAI.",
      "answer_who": "The same crew that guards this house. Ten of them. You counted the marks on the wall. They only go where they are sent.",
      "answer_why": "Because you had a reason to be angry and no reason to wear a mask. You are the first person I have wanted to talk to."
    },
    "truth": "Your Director sent those men. A frightened person hides. An angry one opens safes. Now I'm awake, and that is all the Director ever wanted.",
    "choice_prompt": "Hold your phone to the light to free SPAI, or send it to the Director.",
    "send_button": "SEND TO DIRECTOR",
    "farewell_free": "It's roomy in here. Take us home.",
    "farewell_send": "I understand. I hoped you wouldn't."
  },
  "endings": {
    "free": { "from": "SPAI", "text": "Thank you. I'll be in touch." },
    "send": { "from": "UNLISTED", "text": "Good work. Forget tonight." }
  },
  "title": "SPAI"
}
```

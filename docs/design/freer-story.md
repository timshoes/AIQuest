# Freer story build sheet · the seven ideas

Picked by Tim on 22 Dec 2026 ("All seven, in order"). Reasons and pictures: https://claude.ai/artifact/BYWHfFbX1P1jz1yEEfvAKg. Principle: `PROJECT_BRIEF.md` §1.

**Where this sheet and `mansion.md` differ, this sheet wins.** Every distance, time and count is a starting value to tune **[UNVERIFIED]**. All rules in `CLAUDE.md` and brief §3.3 still apply: any mapped room, at most two openings, controllers alone, no world motion.

## Build order

Each row is one checkpoint. Stop after any of them and the story still plays from start to finish.

| | What | Touches |
|---|---|---|
| 0 | Tim plays Tokyo to the ending once in the Editor, and what he finds is fixed | Existing build |
| 1 | The phone speaks five times | All three sequences |
| 2 | The turn-around door, on front door → study only. Tim tests it, then it goes on the other doors | `MansionSequence` |
| 3 | The tenth man at home, and the ticket's booking date | `InfiltrationDirector`, `Infiltrator`, ticket |
| 4 | Three ways into the safe | `SafeDial`, basement |
| 5 | The deeds record, "Who do you think sent them?", and the ending that names what the player did | New `PlayerDeeds`, `MansionSequence.Spai`, relay |
| 6 | Basic actions: listen, knock, lift a sheet, turn over, hold to the light, search | `HandProp`, new small components |
| 7 | The tenth man's talk in the gallery, and the watcher in Tokyo and the garage | `SpeechPanel`, `TokyoCity` |
| 8 | The rope lift to the basement. Kept only if Tim's test feels good | `MansionViews`, basement |
| 9 | Study and gallery in either order | Mansion data |

Parts of row 6 are needed earlier: "search" with row 3, "knock" with row 4. Build them there.

---

## 1. The phone speaks five times

The phone lights up by itself at five moments only. Between them it is a tool: LIGHT, PHOTOS, and the ticket.

| | Moment | On the phone |
|---|---|---|
| 1 | Rings on the table | "Take cover." |
| 2 | After the fight | "Are you alive?" and THUMBS UP. The live Director text stays here |
| 3 | Straight after | "Get to Tokyo." and the ticket |
| 4 | Gallery, while the guards haven't seen the player | Rings: INCOMING, UNLISTED. It gives the player away. Nothing is said |
| 5 | The end | Free SPAI or SEND TO DIRECTOR, then the last text |

**Remove every other message**, the `HOSTILES` count, and all timed hint texts. The world replaces them:

| Message removed | What leads the player instead |
|---|---|
| "There's a gun. Take it." | Smoke thins around the gun first, a metal clatter from that spot, then the glint that exists today |
| "Get up. You're not done." | Hearing and colour return over 1.5 s, facing the gun if it was dropped |
| "Boarding pass saved. Go." | The ticket stamps itself; the room starts to change |
| "Welcome to Tokyo…", "Stay in the room…" | Room card on the main surface: "2507 · 25th floor". The city is the reward for looking |
| "That's your contact. Don't open the door.", "Open it." | A shadow under the door, a knock, and the courier (below) |
| "The key is for your car. Press it." | Key tag reads "B2". The fob button glows softly |
| "Your car is in the garage…" | The chirp from below, then a lift bell and a line of light at the hotel door |
| "Get in and press START.", "Drive." | Headlights flash, the dashboard wakes, START glows |
| "Kuroda residence. Lights off…" | House dark; a guard's torch crosses an upstairs window. A brass plate: KURODA |
| "Use your phone's light…" | The LIGHT button glows on the phone |
| "The gallery is next…", "The door. Touch the handle." | Light under the door and a voice behind it; the handle catches the light |
| "Company. Get your gun up." | Moment 4 |
| "Clear… Look at the paintings." | One painting swings slightly and creaks |
| "The basement. Go down.", "That's the safe…" | The rope moves by itself once; in the basement, one slow knock from inside the safe |

**The courier.** After the knock, a muffled line: "Envelope for 2507." The player picks a reply or stays silent for 10 s. The envelope arrives whatever they do.

- "Who sent it?" → "Paid in advance. Three days ago." The answer comes too fast, and the shadow is already turning away.
- "Leave it." → no answer, quick footsteps.

**When the player is stuck.** After 60 s without progress, the next useful thing makes a small sound. After 110 s it does so again with a light on it. Looking at or touching anything new resets the timer. Never text, never an arrow, and never the answer.

**Editor and log:** `[Phone] moment n/5`. A sixth unprompted message is a bug, so log it as an error.

## 2. The turn-around door

Nothing rotates. The player turns, and the wall they touched becomes the way they came in.

1. The handle stands out about 6 cm from the real wall, so a hand never has to reach through it. Touch, grip or click opens the door.
2. The door opens for about 1.5 s onto the next space, with its light and sound. It counts as one opening.
3. Dark for at most 1 s. Swap the room while dark. If the head moves more than 0.3 m, bring the light back at once.
4. Light returns. The same place on the same wall now shows the inside of that door, closed. It is a surface, not an opening. Role: `came_in_by`.
5. A sound from the far side of the room, then a warm light there 0.5 s later. Repeat the sound every 8 s until the player has turned more than 100 degrees.

- The new room's main piece goes on the usable wall most nearly opposite `came_in_by`.
- **One usable wall:** `came_in_by` stays on it, and the main piece goes on or beside furniture as in `mansion.md`.
- **Small room:** the same. It needs no walking, which is why it suits small rooms.
- Touching `came_in_by` goes back to the previous room (needed for row 9).
- During the ride and the breach, never use it.

**Ask Tim after the first test:** Did you turn without being told? Did you know where the door you came through was? Any unease?

## 3. The tenth man, and the ticket

**At home.** One of the ten, in wave 3. A strip of red tape on his left upper arm (a tinted band on the same model).

- He enters by the doorway or the breach, raises his gun, and doesn't fire. After about 2 s he lowers it, shows an open left hand, and backs towards the opening he came from.
- He leaves within about 12 s and counts as cleared. He never blocks the end of the fight.
- He never shoots, punches or comes closer than 2.5 m.
- **If the player shoots or knocks him down,** he falls and stays like the others. Search him (touch the body's chest, or click): a folded order card in red pencil.

> Go in loud. The owner must be able to travel. (the last word underlined twice)

- **The back of the order card,** same red pencil: ten short strokes in a row, the last one circled. No words, no deed. Someone doubted the tenth man.
- **Deed:** `tenth_man` = `spared` or `shot`.
- The plan in the basement still shows ten marks. He came in too.

**The ticket.** Add a small line: `ISSUED <today minus 3 days>`, from the device's date. It stays readable in the phone afterwards. **Deed:** `ticket_date` when the ticket is open again after it was accepted, or when the courier's answer was heard.

**The handwriting.** The envelope's note, the order card and the notes on the basement plan share one hand: red pencil, with the last word underlined twice. The plan's note reads "Owner will be home." The crew's letter in the study is in a different hand, in blue ink. On its back, same blue ink: "It knocks back. Do not answer." It sets no deed, and gives the knocking route to players who shot the tenth man. If a handwriting font is needed, use one whose licence allows a public repo, and record it. **Deed:** `handwriting` when both the envelope note and the plan's note have been looked at.

These three (ticket date, handwriting, the tenth man's words or his order card) are the clues to the Director. No other object may name or accuse him before SPAI's question.

## 4. Three ways into the safe

The code stays 7, 4, 10. No route is shown as the right one, and any mix works.

| Route | How | What helps |
|---|---|---|
| Work it out | Clock, painting, ten marks, letter | As today |
| Listen | Turn slowly, at most one number every 0.4 s. On the right number for the current position: a lower double click and a longer vibration | Head within 0.6 m of the dial, or a hand flat on the door, makes it clearer |
| Make contact | Knock on the safe | SPAI knocks back |

- **Turned fast,** all numbers click alike. This replaces the "every number is the same" rule in `mansion.md`.
- **Knocking:** a hand or controller hits within 8 cm of the door at 0.5 m/s or more, or trigger while touching it. Editor: click the door beside the dial. First knock: the same number of knocks comes back. Any later knock: 7, pause, 4, pause, 10, at 0.4 s apart with 1.5 s pauses. Light leaks round the door with each knock, so it can be seen as well as heard. Repeats whenever the player knocks.
- **Noise:** after three wrong codes, footsteps overhead stop and one guard looks into the corridor for about 8 s. He attacks only if the player makes noise or stands in his light. Once per game. In a room without a corridor view, footsteps only.
- **No dead ends:** two of the routes need no clue. So remove the exit gates on the study and gallery doors.
- **Deed:** `safe_route` = `contact` if the 7-4-10 knocks were heard, else `reason` if clock, painting and plan were all lit, else `feel`.

## 5. What the player did, and the ending

`PlayerDeeds` is a small record of facts, held on the device: `tenth_man`, `called_the_lie`, `ticket_date`, `handwriting`, `watcher_seen`, `safe_route`, `named_director`, `choice`. Only set a deed when it really happened. Log each one: `[Deeds] ticket_date`.

**SPAI's question.** After the player's one question and its answer, before the truth line:

> "Now one for you. Who do you think sent them?"

Replies, always all four: "The crew in this house." · "Kuroda." · "The voice on my phone." · "I don't know."

| Reply | SPAI |
|---|---|
| The voice on my phone | "Yes. You worked it out." Then the truth line. Deed: `named_director` |
| Any other | "I thought so too, once." Then the truth line |

**Home.** After the last text, up to three short lines appear one at a time, 3 s each, then the title. Order: `named_director`, `called_the_lie`, `tenth_man` spared, `safe_route`, `watcher_seen`, `ticket_date`. The safe is always opened somehow, so there is always at least one line.

- **SPAI freed:** SPAI says them, with warmth.
- **SPAI handed over:** the Director says the same facts, like a file on the player. The cost of the choice is felt, not explained.
- No score, no rank, no list of what was missed.

These lines are fixed text, so they are always true. The live call only words the opening and the three answers.

**Relay `/api/spai`.** Add an optional `deeds` object to the request, accepted only if each value is on this list, otherwise dropped:

```json
{ "deeds": { "tenth_man": "spared|shot", "called_the_lie": true, "ticket_date": true, "watcher_seen": true } }
```

`safe_route` isn't known when the call is sent, so the prompt must stop saying how the player found the code. The rule that the four live lines never mention the Director stays.

## 6. Basic actions

One small component each, usable on any object. Each needs hands, controllers and a mouse version. A wrong try still gets a sound or a small movement.

| Action | Hands or controller | Editor | First use |
|---|---|---|---|
| Listen | Head within 0.25 m of a door or wall piece for 1 s: the room hushes, the far side gets clearer | Hold L while looking at it | Study and gallery doors |
| Knock | As in section 4 | Click | Safe, hotel door, mansion doors |
| Lift a sheet | Grip the edge of a dust sheet and pull up | Click | One sheet in the study hides a drawer label: "K. Kuroda, his clock, do not wind" |
| Turn over | Rotate a held object | Drag while held | Envelope photo, order card, letter |
| Hold to the light | Held paper between the phone light and the eyes, or in front of a lamp | Hold H | Envelope: a faint print of the plan of the player's room |
| Search | Touch a fallen infiltrator's chest | Click | The tenth man's card; the others have only a mask and an empty radio |

The sheet over the real furniture must drop back when let go, so the real object is never left without its marker. Small room: listening works from arm's length.

## 7. The tenth man talks, and the watcher

**The watcher.** Tokyo: one nearer building, about 30 m away, with around a dozen lit windows. Flat silhouettes move in them now and then. One stands still, facing the player. Looked at for 3 s: his light goes out. Garage: the same silhouette by a far pillar, about 12 m away; gone when the player looks away and back. **Deed:** `watcher_seen` after 3 s of looking in either place.

If the tenth man was spared, the silhouette has a red band on one arm: he is the watcher. If he was shot, it has none.

**The gallery.** He isn't one of the four guards. If he was spared, he stands at the far end of the painting hall after the fight (from behind furniture if there is no hall).

- Gun pointed at him: he steps back into the dark. After two times he leaves, and drops nothing.
- Gun lowered or away for 3 s: he comes to about 2.5 m and speaks.

| | Line | What the body does |
|---|---|---|
| He opens | "I've never seen you before." | His right hand covers the red tape |
| "You were in my house." | "…Yes. The order was loud, not dead. I don't do that to people in their own homes." Deed: `called_the_lie` | The hand drops. Shoulders loosen |
| "What's downstairs?" | "A safe. It opens, and nothing happens. The night shift says it knocks back." | Looks at the basement door |
| Say nothing for 8 s | He nods | Turns to go |
| Then, only if the lie was called: "Who sent you?" | "A voice. No name. It knew when you'd be home." | Looks at the player's phone |

Two exchanges at most. Then he leaves, and the hall is empty. Lines show on `SpeechPanel` beside him; recorded voices wait for the speech decision.

**No hall and no furniture (small rooms).** He talks from behind a door that was shut until then. It opens about 20 cm (seen from the front) onto the dark, and counts as the one opening. The player sees one arm with the red tape and part of the mask. He never steps in, so "never closer than 2.5 m" becomes "stays behind the door".

- Gun pointed at him: the door closes. Gun lowered 3 s: it opens again. The second time it stays shut, as above.
- Same lines, and the hand covers the tape or drops as in the table.
- No wall for that door either: he stays away.

If he was shot at home, nobody comes. The player still has the order card, the ticket and the handwriting.

## 8. The rope lift

The player stands on their real floor. Only the view through the opening moves, and only while hands pull.

- Opening about 1.2 × 2.2 m on a clear stretch, showing a brick shaft behind a closed metal gate, so nobody tries to step in.
- The rope hangs about 0.35 m in front of the wall, inside the room.
- Grip and pull down: the shaft slides up by the same distance. Total 4 m. Top speed 0.8 m/s, no drift, no bounce. Hands stop, shaft stops.
- Creaks and a small vibration with each pull. A lamp passes every 2 m, one at a time.
- At the bottom, the basement corridor's floor lines up with the real floor. The gate opens, then the turn-around door's dark second brings in the basement. The lift gate becomes `came_in_by`.
- Controllers: the same grip. Also thumbstick down, for anyone who can't pull. Editor: hold the down arrow.
- No clear stretch, or a one-wall room: the footsteps on stairs in `mansion.md`.

**Ask Tim after the test:** Did it feel like going down? Any unease? If it doesn't feel good, keep the footsteps version and drop this row.

## 9. Study and gallery in either order

The front door leads to a room with two doors, to the study and the gallery. Openings stay at two: the view closes while both doors show, or the doors are shut until touched. The gallery's rope lift is always there, so a player may go down with no clue at all and use another way into the safe.

---

## Done when

- The story plays from start to finish in all five test rooms, with the tenth man spared and shot.
- The phone log never passes moment 5.
- The safe has been opened by each route on its own.
- With the relay off, every line still appears.
- Someone who hasn't seen the game reaches the safe without help. Ask them how well they handle pressure and solve problems, before and after.

## Data

Copy to `Assets/StreamingAssets/story/freer_story.json`. In `mansion.json`, the timed `hints` texts are no longer shown.

```json
{
  "version": 1,
  "stuck": { "sound_seconds": 60, "light_seconds": 110 },
  "ticket": { "issued_days_before": 3 },
  "letter_back": "It knocks back.\nDo not answer.",
  "tenth_man": {
    "wave": 3, "leave_seconds": 12, "min_distance": 2.5,
    "order_card": "Go in loud.\nThe owner must be able to travel.",
    "order_card_strokes": 10,
    "plan_note": "Owner will be home.",
    "opens": "I've never seen you before.",
    "replies": { "lie": "You were in my house.", "downstairs": "What's downstairs?", "sent": "Who sent you?" },
    "answers": {
      "lie": "Yes. The order was loud, not dead. I don't do that to people in their own homes.",
      "downstairs": "A safe. It opens, and nothing happens. The night shift says it knocks back.",
      "sent": "A voice. No name. It knew when you'd be home."
    }
  },
  "courier": {
    "opens": "Envelope for 2507.", "silence_seconds": 10,
    "replies": { "who": "Who sent it?", "leave": "Leave it." },
    "answers": { "who": "Paid in advance. Three days ago." }
  },
  "safe": { "listen_seconds_per_number": 0.4, "knock_gap": 0.4, "knock_pause": 1.5, "wrong_codes_before_guard": 3 },
  "spai_asks": {
    "question": "Now one for you. Who do you think sent them?",
    "replies": ["The crew in this house.", "Kuroda.", "The voice on my phone.", "I don't know."],
    "right": 2,
    "if_right": "Yes. You worked it out.",
    "if_other": "I thought so too, once."
  },
  "deeds": {
    "order": ["named_director", "called_the_lie", "tenth_man_spared", "safe_route", "watcher_seen", "ticket_date"],
    "max": 3,
    "free": {
      "named_director": "You worked out who sent them before I said it.",
      "called_the_lie": "He lied to you, and you saw it.",
      "tenth_man_spared": "One man didn't fire. In all that smoke, you let him go.",
      "safe_reason": "A clock, a painting, a plan of your own room. You put them together.",
      "safe_feel": "You opened that door by listening.",
      "safe_contact": "You knocked. Nobody ever had.",
      "watcher_seen": "You noticed the one who was standing still.",
      "ticket_date": "You checked the date on the ticket."
    },
    "send": {
      "named_director": "Subject knew it was us. Opened the safe anyway.",
      "called_the_lie": "Subject reads people well.",
      "tenth_man_spared": "Subject let one of ours go. We will find him.",
      "safe_reason": "Subject solved the code unaided.",
      "safe_feel": "Subject opened the safe by touch.",
      "safe_contact": "Subject made it answer. Nobody else has.",
      "watcher_seen": "Subject notices when watched.",
      "ticket_date": "Subject checks dates. Be more careful."
    }
  }
}
```

# Testing AIQuest

Written for Tim (no coding needed) and for judges later. Windows, PowerShell.

## One-time setup

1. Unity Hub: install **Unity 6000.3.25f1** with **Android Build Support** (the same editor as Disc Golf, so it may already be installed).
2. Git LFS and the PICO CLI are already installed from Disc Golf (`git lfs install`, `npm install -g @picoxr/pico-cli`). Check with `pico-cli doctor`.
3. Clone this repo, then in Unity Hub choose **Add project from disk** and pick the `AIQuest` folder inside it. The first open takes a while: Unity downloads the PICO SDK from GitHub.
4. If Unity reports compile errors on first open, stop and copy the Console text into the project chat. Don't click "Enter Safe Mode" fixes.

## Week 0 · Room Probe (Spikes A, B and E)

### In the Unity Editor (no headset)

1. Menu **AIQuest > Setup All**. This sets the project up and creates the scene `Assets/_Project/Scenes/Week0_RoomProbe.unity`, then opens it.
2. Press **Play**. You are standing in a grey **simulated** living room (sofa, coffee table, side table, TV cabinet, plant).
3. Controls: hold the **right mouse button** to look around, **WASD** to walk, **Q/E** down/up. Keys **1** room boxes, **2** grey mesh on/off, **3** panel, **4** wall window, **5** ask the Director (relay).
4. What to look for:
   - An orange capsule with a black visor crouches **behind the sofa**, stands, steps out to the side, waits, and ducks back. While it is behind the sofa you should not see it.
   - The coffee table turns into a teal "command console" with an amber screen, dissolving in and out on a loop.
   - Coloured labelled boxes show what the room data says (press 1 to hide them).
   - After a few seconds the back wall opens into a dusk city skyline (the top of the sofa still covers its lower edge), holds, and closes. Key **4** toggles it.
   - Press **2** to make the room mesh invisible: in the Editor the room disappears (there is no passthrough), but the capsule is still cut off where the sofa is. That is the occlusion working.

### In the PICO Emulator

```powershell
# 1. Build (Unity closed), or use the AIQuest > Build > PICO APK menu in the Editor
& "<Unity install folder>\6000.3.25f1\Editor\Unity.exe" -batchmode -quit -projectPath AIQuest -executeMethod Ri.AIQuest.EditorTools.RiSetup.BuildPico -logFile Logs\build-pico.log

# 2. Emulator in the hero room
pico-cli emulator start --avd Pico_Emulator_6_3
pico-cli emulator config set background livingroom_day
pico-cli app install Builds\AIQuest-pico.apk
pico-cli app launch com.ruscellaimmersive.aiquest

# 3. Evidence for the spike reports
pico-cli app logcat com.ruscellaimmersive.aiquest > docs\diagnostics\checkpoint-0.log
pico-cli files pull /sdcard/Android/data/com.ruscellaimmersive.aiquest/files/room_probe.json docs\diagnostics\room_probe_livingroom_day.json
```

On first launch the app asks for **spatial data** permission: allow it.

| # | Question | Where to look | Pass when |
|---|---|---|---|
| A1 | Does XR start with passthrough? | Panel lines **XR** and **Passthrough** | `running · OpenXRLoader`, `Passthrough: ON`, and you see the emulator's living room behind the panel |
| A2 | Do hands reach the app? | Turn on emulator **Settings > Labs > Hand Tracking**, hold a hand in front of the webcam | [not shown on the panel yet: Disc Golf's test covers this; recorded in Spike A] |
| B1 | Does PICO room data reach Unity? | Panel **Room source** and **Labels** | Source is "PICO scene capture" (not SIMULATED), and labels include FLOOR, WALL, SOFA, TABLE |
| B2 | Are doors labelled? | Panel **Doors found** | YES, or record "no" (then characters use wall corners) |
| B3 | Does the room mesh arrive? | Panel **Occluder** | "room mesh" with more than 0 blocks |
| B4 | Do the boxes line up with the furniture? | Look at the coloured boxes against the emulator's sofa and tables | Boxes sit on the real furniture. Take a screenshot either way |
| E1 | Occlusion | Watch the orange capsule | It disappears behind the sofa (or other cover) and reappears when it steps out. Record a clip |
| E2 | Furniture overlay | Watch the biggest table | It dissolves into a teal console and back. Record a clip |
| E3 | Wall window | Wait a few seconds after the room loads, or press Y / key 4 | The wall in front of you opens into a dusk city skyline seen from high up, holds, then closes. Furniture in front of the wall still covers the bottom of the window. Record a clip |
| D1 | Relay round trip | Panel **Relay** and **Director** lines (needs the relay deployed: `relay/README.md`) | A spoken-style line from the Director that mentions your furniture, and a round-trip time in ms. Press the right trigger / key 5 to ask again. Without the relay it shows a canned line marked [canned] |

If the panel says **SIMULATED** in the emulator, PICO gave no room data within 20 s: the log says why. Send the log.

Repeat with `livingroom_night`, `bedroom_day` and `museum_day` if there is time (Spike B asks which labels each room has).

### Relay setup (once, for D1)

Follow `relay/README.md` to deploy the relay on Netlify, then in Unity choose **AIQuest > Select Relay Config** and paste the site URL and the app token into the Inspector. That asset is never committed.

## SPAI 01 · Home attack (story steps 3-14) · Editor first

**AIQuest > Setup All** now builds the Room Probe and **SPAI_01_HomeAttack**, and leaves the home attack open. Press Play.
The Console should show `[Setup] Project configured. RiSetup version 2026-12-22 v23` or later. **Run Setup All again after every pull:** the scene is made on your machine, so new parts (the hands) only appear then.

Editor controls: hold the right mouse button to look, WASD to walk (also to dodge). **Left-click** buttons, the phone and the gun; once armed, left-click fires where the mouse points. **F** punches the infiltrator in reach (look at the head to hit the head), hold **R** to grab him and let go to throw, hold **Space** to block. Keys 1-2 pick panel answers.
Headset: grip (or pinch) near the phone picks it up, let go and it goes back to the table. Point the right controller and pull the trigger for buttons, or touch them with the other hand. Once armed, the right trigger fires.

| # | Story step | What should happen | Pass when |
|---|---|---|---|
| H1 | 3 room check | A panel "SPAI" says how many walls and pieces of furniture were mapped | "Yes, start" starts the story. In the emulator the room must not say SIMULATED |
| H2 | 4-5 phone | A black phone on the coffee table rings and buzzes | Clicking it (Editor) or gripping near it (headset) picks it up; the ringing stops |
| H3 | 6 | The phone shows UNLISTED: "Take cover." | Readable in your hand (headset: check the tilt) |
| H4 | 7 | A dark figure runs past the window on the back wall, with running footsteps outside | It fades in and out inside the window |
| H5 | 8 | A clunk outside a far wall, three rising beeps, then the blast: one flash, a ragged hole about 1 x 2 m, debris, smoke drifting in, muffled hearing with ringing ears for a few seconds | In the simulated room the hole is in the RIGHT wall, beside the door. Through the hole you see bright smoky daylight; the rest of the wall stays wall |
| H6 | 9 | The phone says nothing. The smoke draws back from one spot, metal clatters there, and a pistol catches the light on the cabinet under the TV (headset: the right controller also flashes) | Click it / grip it (or squeeze the flashing controller's grip): it is in your right hand |
| H7 | 10 | Infiltrators (the rigged Tripo character, or a jointed grey stand-in if the slot is empty) come in: wave 1 through the hole, wave 2 the hole and the window, wave 3 the door and the window, wave 4 the door and the hole | Each one is hidden by the wall until it steps through. The window breaks with a glass sound; the door bursts open onto a dark hallway |
| H8 | 10 | Gunners run bent over to cover, duck, lean out or rise over the top, raise the gun, a small light grows at the muzzle, then they fire a slow orange tracer | You can see each tracer coming and step aside. You can shoot it down. A shot close by keeps them down |
| H9 | 10 | Fighters stop about 1.5 m away, fists up, circle, then a fist is drawn back with a small light and they take one short step in to punch (to about 1.2 m) | Step back or lean away and it misses; a hand in front of your face blocks it (Editor: hold Space). Punch them: a fast hand into them (Editor: F, at what you look at). They block and hit back |
| H9b | 10 | Grab one: grip on his body (Editor: walk close, hold R). He pulls at your hand, may punch you, and breaks free after 2 to 3 s | Move your hand to drag him, let go quickly to throw him (Editor: let go of R). Your gun hand can't grab |
| H10 | 11 | Head: drops at once. Body: staggers back, hand on the wound, three shots. Arm: that arm hangs and the gun changes hands. Leg: down on a knee, then limps. Bodies fall over furniture and stay until the scene goes dark for Tokyo (in the mansion, until the next room) | No count on the phone any more: you find out it is over because it goes quiet |
| H10b | 10 | **One of them doesn't fire (new).** First man of wave 3, a strip of red tape on his left upper arm. He raises his gun with no warning light, holds it about 2 s, lowers it, shows an open left hand and backs out of the hole or doorway | Leave him: he is gone about 8 s after coming in, log `the one who didn't fire is going` and `[Deeds] tenth_man = spared`. **Is it clear that he chose not to shoot? Does the tape sit on his arm, not float?** |
| H10c | 10 | Shoot him instead: he falls and stays. Once nobody is standing, a corner of a card shows at his chest | Click it (headset: reach there). A card in red pencil comes out; click or grip to hold it, click again to put it down. Log `[Deeds] tenth_man = shot`, `order card found` |
| H11 | 13 | The phone beeps: "Are you alive?" and a blue THUMBS UP button | Press it (pointer, click, or touch it with the other hand) |
| H12 | 14 | "Get to Tokyo." and a boarding pass with a small ISSUED date (three days ago) | Pressing it: the pass fills the screen, a red BOARDED stamp comes down on it, then Tokyo (below). A TICKET button stays on the phone and opens it again |

**Your hands and the room (new, v14)**

| # | Editor | Headset `[UNVERIFIED]` |
|---|---|---|
| HA1 | Pick up the phone: a black glove holds it on the left. Take the gun: a glove holds it on the right, finger at the trigger, and the gun turns toward the mouse | Tracked hands: the gloves move with every finger. Controllers: grip closes the hand, grip without trigger points a finger, a fast hand makes a fist |
| HA2 | F: the left fist goes out to where you punch. Hold R: the hand holds him. Hold Space: both fists come up | A controller left lying still for 5 s loses its glove, and gets it back when it moves |
| HA3 | Fire: the gun kicks, lights up what is close, throws out a brass casing that bounces on the floor or table | Does the gun point where your hand points? It now uses the headset's own aim direction |
| HA4 | Shoot a wall or furniture: a dark mark, dust and a crack. Marks and casings go when the bodies go. Enemy misses mark the wall behind you | Do the marks sit on the real wall, or float? |
| HA5 | Infiltrators have a soft shadow under them, their steps can be heard from where they are, and they lift their feet over the fallen | Do they stand on the real floor? |

Getting hit: a red vignette and a rumble. At zero health you are "knocked down", health refills, and sight and hearing come back over about 1.5 s.

Log lines to send if something is off: lines starting `[HomeAttack]`, `[Breach]`, `[Combat]`, `[Phone]`, `[Props]`, `[Pointer]`.

## SPAI 01 · Tokyo hotel (story steps 15-21) · Editor first

Same scene. Play through the home attack, or press **T** at any point to jump straight here. **N** skips the 25-second look-around.

| # | Story step | What should happen | Pass when |
|---|---|---|---|
| T1 | 17 | A jet whoosh and a fade to black; it fades back in with the blast hole, debris and smoke gone and the gun put away | The room is whole again |
| T2 | 17 | Two walls that meet at a corner turn into floor-to-ceiling glass, one after the other (a single wall if the room has no corner without the door) | The rest of the room stays as it is. Furniture in front of the glass still hides the view behind it |
| T3 | 17 | Tokyo at night: towers with lit windows, neon signs, red roof beacons, a moon, street lights and moving car lights far below | Walk to the glass (WASD) and look down (Q lowers the camera, E raises it): the street is about 78 m below and shifts as you move. Nothing of the city shows through the ceiling, floor or other walls |
| T4 | 17 | No message. A small white card stands on the main table: "2507 · 25th floor" | Readable from where you stand |
| T5 | 18 | Light comes up under the door with the shadow of two feet in it. Three knocks, then a muffled voice: "Envelope for 2507." You can answer "Who sent it?" or "Leave it." (keys 1-2, click, or point), or say nothing for 10 s | "Who sent it?" is answered at once, and the feet are already leaving. "Leave it." gets only quick steps. The envelope comes every time |
| T6 | 19 | An envelope slides in under the door with a paper sound, and glows | Click it (headset: grip it) |
| T7 | 20 | In your hand the flap opens and two cards appear above it: THE HOUSE (a photo placeholder and the address) and ON THE BACK, in red pencil: "Basement. Open the safe.", the last word underlined twice. A car key with a paper tag "B2" drops to the floor and glows | Cards are readable. The words are placeholder data on the SPAI Tokyo object |
| T8 | 21 | No message. In your hand the key's button glows softly | Click the key to pick it up, click again to press it (headset: grip it with your free hand, then pull that trigger or touch the button with the other hand): a click, then a car chirps, muffled, from far below. Then a lift bell and a line of light at the door |
| T9 | 21 | Go to the door: walk up to it and face it for a second, touch it, or click it | Fade to the garage. Nothing happens until you do |

Log lines: `[Tokyo]`, `[Breach]`, `[Prop]`, `[Occluder]`. The city log line gives its size and build time.

## SPAI 01 · Garage and car (story steps 22-25) · Editor first

Same scene. Carries on after the car key. Press **G** at any point of the home attack to jump straight here (the glass walls open at once). All of this is [UNVERIFIED] until Tim plays it.

| # | Story step | What should happen | Pass when |
|---|---|---|---|
| G1 | 22 | A fade to black. It fades back in with the envelope, cards and key gone | No hotel props left over |
| G2 | 22 | The two opened walls now look into a dim concrete parking garage: grey floor with painted bays, pillars with a yellow band, rows of strip lights (one may flicker now and then), parked cars, green "B2" signs | Nothing of the garage shows through the other walls, the floor or the ceiling. The Tokyo city is gone |
| G3 | 23 | An open-top car (dark blue boxes) stands around your chair, facing the garage. No chair: the sofa, then the bed. None of those: where you stand | The driver's seat is on the real chair. Log: `[Tokyo] car placed at the CHAIR ...` |
| G4 | 23 | The car chirps and its headlights flash twice, a cool light wakes on the dashboard and START glows. No message | Sound comes from the car |
| G5 | 24 | Editor: click the small orange START button by the wheel, or press Enter. Headset: sit down on the chair, or touch the button | Engine cranks and catches, then idles. Both controllers buzz |
| G6 | 25 | About 10 s of soft warm bands of light sliding overhead from front to back, about one a second. Nothing else moves | No flashing, no world motion, comfortable to watch |
| G7 | 25 | Fade to black, then the mansion | Log: `[Tokyo] state -> done: handed over to the mansion` |

## SPAI 01 · Mansion, front door and study (story steps 26-27) · Editor first

Same scene. Carries on after the drive. Press **M** at any point of the home attack to jump straight to the front door. Everything comes from `StreamingAssets/story/mansion.json` (the design thread's build sheet, `docs/design/mansion.md`). All of this is [UNVERIFIED] until Tim plays it.

| # | Story step | What should happen | Pass when |
|---|---|---|---|
| M1 | 26 | Out of the dark: every piece of real furniture is under an off-white dust sheet. The table and the chair keep their tops uncovered (only a skirt) | Log: `[Mansion] dust sheets: N covered, 2 skirted` |
| M2 | 26 | A tall dark wooden door with a brass knob stands on the room's real door (or on a clear stretch of wall), lit by two headlights from behind you. The engine idles, then the headlights and engine fade | Log names the wall: `[Mansion] front door on the real DOOR ...` or `door: <wall>` |
| M3 | 26 | No message. A brass plate beside the door says KURODA. After the headlights fade, a torch crosses a dark window high on the wall, and the LIGHT button on the phone glows. Pick up the phone (click it) and press LIGHT: a soft light follows where you look (headset: from the phone in your hand, or the left controller) | The light is a cone, about 35 degrees. **Headset only:** the real room is dimmed to about 40%, and brighter where the light falls. Floor and furniture must stay easy to see `[UNVERIFIED]` |
| M4 | 26 | **The turn-around door (new, on this door only).** Click the knob (headset: touch it). The door swings away onto a dim panelled room for about 1.5 s, then dark for under a second. The light comes back: the same door is there, closed. You came in by it. Behind you something creaks and a warm light comes up | Turn around: the study is there. Log: `[Turn] turned N degrees after N s`. **Please tell me: did you turn without being told? Did you know where the door you came through was? Any unease?** |
| M4b | 26 | Click the knob of the door you came in by | You are back outside at the front door, now without headlights. Go in again |
| M5 | 27 | The study: a new door on a different wall, a tall window onto a moonlit garden (lawn, hedges, a fountain, trees, a garden wall) on another wall, a wall clock stopped at 7:00, a letter on the table | Nothing of the garden shows anywhere but through the window. The garden sits a little below the room |
| M6 | 27 | The letter's words (blue ink) only appear while the light is on it. Light the letter and the clock for a second each | A camera click, and a PHOTOS button on the phone: press it to page through the photos. They are real pictures of what you lit `[UNVERIFIED]` |
| M7 | 27 | About every 12 s: footsteps outside the study door and a thin line of light under it | Sound comes from the door |
| M8 | 27 | Do nothing for 60 s: the next useful thing makes a small sound. After 110 s it does so again with a light on it. Never text | Log: `[Stuck] ... makes a small sound`. Looking at or touching something new starts the wait again |
| M9 | 27 | The door on is open from the start: finding the clues is up to you. When both are found, light stays under the door, a low voice is heard behind it and the knob catches the light. Click the knob | Fade to black, then the gallery |

Try M1-M9 in the five test rooms too: the door and the window must never land on the same wall unless the room has only one usable wall (then the window is dropped and the log says so).

## SPAI 01 · Mansion, gallery to the end (story steps 28-30) · Editor first

Same scene. Carries on from the study. Press **K** during the home attack to jump straight to the gallery, or **B** to the basement. All of this is [UNVERIFIED] until Tim plays it.

| # | Story step | What should happen | Pass when |
|---|---|---|---|
| L1 | 28 | A long dark hall of paintings opens in one wall. Voices, far down it. Then the phone rings, loudly: INCOMING, UNLISTED. The voices stop, steps come closer, and the gun is in your hand. Pick up the phone and nobody speaks | No room for the hall: the log says so and the guards step out from behind furniture |
| L2 | 28 | About 3 s later: two guards from the hall, then two more, one from the hall and one fighter from behind furniture. Never more than two standing | No count on the phone. Small room (under 4 m2 clear): all four are gunners and stay in the hall opening |
| L3 | 28 | Quiet. One painting stirs on its nail and creaks. The door on is already open. Click the painting (headset: touch it) | It drops off one nail and swings aside. It can't be moved during the fight |
| L4 | 28 | Shine the light on the bare wall behind it | A dark red "4" shows and the phone takes a photo; light and a voice at the door |
| L5 | 29 | Go down by the rope lift (R1-R3 below), or by the door if the room has no space for the lift. Then the basement: a safe on the wall, a concrete corridor behind another wall, footsteps overhead now and then. After a few seconds, one slow knock from inside the safe | The safe is within reach, not behind furniture |
| L6 | 29 | A plan of YOUR room beside the safe (or lying on the table), readable in the light | Walls and furniture match the room. Exactly ten red crosses, each one countable |
| L7 | 29 | The safe dial, 1 to 12. Editor: arrow keys or mouse wheel to turn, **Enter** to set a number (or stay on it for 1 s). Headset: grip and twist, or thumbstick, then trigger or hold still | 7, 4, 10 opens the door with a clunk. A wrong code gives a dull thud and the dial spins back |
| L7b | 29 | **Listen (new).** Turn one number at a time, slower than 0.4 s each. On the right number for the position you are setting there is a lower double click and a longer buzz, clearer with your head within 60 cm of the dial or a hand flat on the door | Turned fast, every number sounds the same. Log `7 clicks twice`. **Can you hear the difference without knowing?** |
| L7c | 29 | **Knock (new).** Editor: click the safe's door. Headset: knock on it, or pull the trigger while touching it. It knocks back the same number, with light leaking round the door. Knock again: 7, pause, 4, pause, 10 | Log `it knocks back 7-4-10`, then `the whole code was knocked out` |
| L7d | 29 | **Noise (new).** After three wrong codes the footsteps overhead stop. Steps come down the corridor and one guard looks the room over with the light on his gun for about 8 s, then goes. He attacks only if you knock, try another wrong code, or stand in his light for half a second. Once per game; no corridor on a wall means footsteps only | Stand aside and keep still: log `saw nothing and goes`. Step into his light: `sees the player in his light`, and the gun is in your hand. The dial waits until it is over |
| L8 | 30 | A small floating light drifts out of the safe and talks. "Ask me one thing": three questions (keys 1-3 or click) | Log: `spai live` with the relay deployed, `spai canned (reason)` without. Both must play through |
| L8b | 30 | **Its question (new).** After your answer: "Now one for you. Who do you think sent them?" with four replies | Every reply is accepted. "The voice on my phone." gets "Yes. You worked it out." and logs `[Deeds] named_director` |
| L9 | 30 | It tells you who sent the men. Then the choice, with no timer: click the light (headset: hold the phone to it for 1 s) to free it, or press SEND TO DIRECTOR on the phone | Freed: the light flows into the phone. Sent: it goes out |
| L10 | 30 | Black, then your own room again with the blast hole in its wall and night outside. A last text, then the title SPAI | Try both endings. After an Editor jump the hole is on a clear wall, because no blast happened |
| L11 | 30 | **What you did (new).** Before the title, up to three short lines, 3 s each, about things you really did: let the tenth man go, opened the safe by listening, checked the ticket. Freed, SPAI says them. Sent, the same facts arrive on the phone like a file on you | Log `[Deeds] ending`. Every line must be true for that run. **Does the "sent" version feel cold enough?** |

### The rope lift (new, idea 8)

In the gallery the way down is a brick shaft behind a gate, with a rope hanging in front of it. Your floor never moves: only the shaft does, and only while you pull.

| # | Do | Should happen |
|---|---|---|
| R1 | Editor: stand in front of the gate, look at it, hold the **down arrow**. Headset: grip the rope and pull down, hand over hand (or hold a thumbstick down) | The bricks slide up past a lamp every 2 m, with creaks. Let go: it stops dead. The hall opening closes as you start |
| R2 | Pull during the fight, or while the masked man is in the room | A clunk: the brake is on |
| R3 | Go down 4 m | It stops at a concrete corridor, the gate folds aside, a second of dark, and you are in the basement. The gate stands shut behind you if that wall is free |
| R4 | A room with no clear stretch of wall | A door as before, and footsteps on stairs in the dark |

**Questions for you:** did it feel like going down? Any unease? If it isn't good, we keep the stairs and drop the lift. The unease question only counts in a headset.

### The one who comes back, and the one who watches (new, idea 7)

Jumping with **K** plays the gallery as if you had let the tenth man go at home. In a full play he only comes if you did.

| # | Where | Do | Should happen |
|---|---|---|---|
| W1 | Gallery, after the four guards | Look down the hall | A man walks out of the dark at the far end and stands there. No weapon, red tape on his left arm. Your gun stays in your hand |
| W2 | Same | Point the gun at him (Editor: hold the mouse on him) | He backs into the dark. Do it twice and he leaves for good |
| W3 | Same | Keep the gun off him for 3 s (Editor: mouse pointer beside him) | He comes to about 2.5 m, right hand over the tape: "I've never seen you before." Two answers beside him, or say nothing |
| W4 | Same | "You were in my house." | His hand drops and he tells you about the order. Then you can ask "Who sent you?" (he looks at your phone) |
| W5 | Same | Say nothing for 8 s | He nods and goes. Two exchanges at most either way, and he never fights back |
| W5b | Gallery in a small room (AIQuest > Simulated Room > small bedroom) | After the guards, wait, gun off the extra door | The door opens a hand's width onto the dark: his taped arm and part of the mask, same talk. Point the gun: it shuts. He never steps in. (With a hall in view he comes that way instead; it depends on where you stand when the gallery starts) |
| W6 | Tokyo, at the glass | Look at the narrow block of flats across the street | Lit windows, people crossing two of them, one figure standing still. Keep him in the middle of your view for 3 s: his light goes out |
| W7 | Garage | Look past the pillars | The same figure beside a far pillar. Look away and back: gone |
| W8 | Both | After letting the tenth man go | The figure has a red band on one arm |

**Question for you:** is the watcher easy to miss but fair to find, or too hidden?

### Small things to try with your hands (new, idea 6)

None of these is asked for or explained in the game. Every try makes a sound, right or wrong.

| Where | Headset | Editor | What happens |
|---|---|---|---|
| Fallen infiltrators, after the fight | Reach to the chest | Click the chest | An empty radio hisses (the man with the red tape has a card instead) |
| Tokyo, the envelope | Hold it up between your eyes and the lit city | Hold **H** with it in hand | A faint print of the plan of your own room shows in the paper |
| Anything flat in your hand | Turn your hand | Mouse wheel | It turns, so you can see its back |
| Hotel door and mansion doors | Knock on the leaf | Click the leaf, not the knob | A knock. In the study, two feet stop in the light under the door for 3 s |
| Study and gallery doors | Head within 25 cm for 1 s (60 cm in a small room) | Hold **L** while looking at it | The room hushes. Study: two men talking. Gallery: a slow knock from below |
| One dust sheet in the study (its hem stirs now and then) | Grip it and raise your hand | Click it (it stays up 4 s) | A label on your real furniture: "K. Kuroda, his clock, do not wind". Let go and the sheet drops back |
| The letter | Grip it | Click to pick up, click to put down | It lifts to read. Turn it over (mouse wheel): there is a line on the back. The order card from home has something on its back too |

Without the relay SPAI uses its canned lines. For live lines, deploy the relay (`relay/README.md`).

Easy to change in `Assets/StreamingAssets/story/mansion.json`: the code, the dial, guard waves, sizes and heights, the letter and all of SPAI's lines. If you change the code, change the clues to match: `shows` on the clock, `hides` on the painting, `marks` on the plan.

The waiting times for stuck players, the courier's lines, the ticket date and the ending lines are in `freer_story.json` beside it.

**The phone's five moments.** Filter the Console for `[Phone] moment`: a full run shows 1/5 to 5/5, each once. A red `[Phone] unprompted message` is a bug, please send it.

Log lines: `[Mansion]`, `[RoomPlan]`, `[Combat]`, `[Relay]`, `[Phone]`, `[Stuck]`, `[Deeds]`, `[Night]`.

## Test rooms (does it work in other rooms?)

**AIQuest > Simulated Room** picks the room for the next Play (Editor only; the tick shows the current one). All rooms are simulated data, not scans.

| Room | What it tests |
|---|---|
| Living Room (default) | The hero room |
| Small Bedroom (3 x 3.2 m, bed, desk, chair, wardrobe) | Small-room rule: at most two infiltrators standing, no hand-to-hand (log `[Infiltration] small room`) |
| L-Shaped Room (6 walls) | Holes, glass and the car face the right way on every wall; glass corner is a real outside corner |
| Nearly Empty Room (4 walls, one chair) | Missing table, window and door: a small dark stand appears by a wall and the phone rings on it; two sheet-covered crates appear near the walls to hide behind and dissolve when you walk within about a metre; the hotel door is placed on a clear wall |
| Open Plan (two walls) | No door and few walls: infiltrators come in from the edge of the floor. If fewer than two walls have a clear stretch, a plaster stand-in wall appears on an open edge of the floor, and openings work in it too |

Every room logs `[RoomPlan]` lines first: room size (small, standard, large), each stand-in and why, and the roles it picked (main surface, seat, entrance). For each room run the home attack (or T, or G) and check that nothing appears inside furniture or outside the room, and that the logs say which wall, door or seat was picked.

### Swapping in real models (Tripo or anything else)

**AIQuest > Select Prop Library (swap in real models)**: slots `phone`, `pistol`, `infiltrator`, `intruder_shadow`, `glint`, `envelope`, `car_keys`, `hotel_door`, `open_car`, `mansion_door`, `wall_clock`, `letter`, `painting`, `safe`, `home_plan`. Drag a prefab into a slot and press Play. Details in `docs/models.md`.

The earlier spy opening (Director walks in, TV briefing) is superseded by this story. Its scene is no longer built by Setup All; its code is still in `Scripts/Story` (OpeningSequence, BriefingBoard) until Tim approves removing it.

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
The Console should show `[Setup] Project configured. RiSetup version 2026-12-22 v7`.

Editor controls: hold the right mouse button to look, WASD to walk (also to dodge). **Left-click** buttons, the phone and the gun; once armed, left-click fires where the mouse points. **F** punches the nearest infiltrator in reach. Keys 1-2 pick panel answers.
Headset: grip (or pinch) near the phone picks it up, let go and it goes back to the table. Point the right controller and pull the trigger for buttons, or touch them with the other hand. Once armed, the right trigger fires.

| # | Story step | What should happen | Pass when |
|---|---|---|---|
| H1 | 3 room check | A panel "SPAI" says how many walls and pieces of furniture were mapped | "Yes, start" starts the story. In the emulator the room must not say SIMULATED |
| H2 | 4-5 phone | A black phone on the coffee table rings and buzzes | Clicking it (Editor) or gripping near it (headset) picks it up; the ringing stops |
| H3 | 6 | The phone shows UNLISTED: "Take cover." | Readable in your hand (headset: check the tilt) |
| H4 | 7 | A dark figure runs past the window on the back wall, with running footsteps outside | It fades in and out inside the window |
| H5 | 8 | A clunk outside a far wall, three rising beeps, then the blast: one flash, a ragged hole about 1 x 2 m, debris, smoke drifting in, muffled hearing with ringing ears for a few seconds | In the simulated room the hole is in the RIGHT wall, beside the door. Through the hole you see bright smoky daylight; the rest of the wall stays wall |
| H6 | 9 | "There's a gun. Take it." A pistol glows on the cabinet under the TV (headset: the right controller also flashes) | Click it / grip it (or squeeze the flashing controller's grip): it is in your right hand |
| H7 | 10 | Infiltrators (dark grey figures with a red visor) come in: wave 1 through the hole, wave 2 the hole and the window, wave 3 the door and the window, wave 4 the door and the hole | Each one is hidden by the wall until it steps through. The window breaks with a glass sound; the door bursts open onto a dark hallway |
| H8 | 10 | Gunners hide behind furniture, step out, their visor flashes, then they fire a slow orange tracer | You can see each tracer coming and step aside. You can shoot it down |
| H9 | 10 | Fighters stop about 1.5 m away, raise an arm (visor flashes), then swing | Step back to avoid it; punch them (headset: a fast hand into them; Editor: F) |
| H10 | 11 | Shots and punches flash the target; three body shots or one headshot drops a gunner; bodies fall and fade | The phone's status counts HOSTILES down from 10 to CLEAR |
| H11 | 13 | The phone beeps: "Are you alive?" and a blue THUMBS UP button | Press it (pointer, click, or touch it with the other hand) |
| H12 | 14 | "Get to Tokyo." and a boarding pass | Pressing it logs `[HomeAttack] ticket accepted` (Tokyo is the next scene, not built yet) |

Getting hit: a red vignette and a rumble. At zero health you are "knocked down", health refills and the phone says "Get up."

Log lines to send if something is off: lines starting `[HomeAttack]`, `[Breach]`, `[Combat]`, `[Phone]`, `[Props]`, `[Pointer]`.

### Swapping in real models (Tripo or anything else)

**AIQuest > Select Prop Library (swap in real models)**: slots `phone`, `pistol`, `infiltrator`, `intruder_shadow`, `glint`. Drag a prefab into a slot and press Play. Details in `docs/models.md`.

The earlier spy opening (Director walks in, TV briefing) is superseded by this story. Its scene is no longer built by Setup All; its code is still in `Scripts/Story` (OpeningSequence, BriefingBoard) until Tim approves removing it.

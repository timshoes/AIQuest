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

## Spy Opening (week 1) · Editor first

**AIQuest > Setup All** now builds two scenes and leaves **Week1_SpyOpening** open. Press Play.
The Console should show `[Setup] Project configured. RiSetup version 2026-12-22 v5`.

Controls in the Editor: hold the right mouse button to look, WASD to walk. **Left-click** an answer (or press **1-4**). In the headset: point the right controller and pull the trigger.

| # | What should happen | Pass when |
|---|---|---|
| O1 | After 2 s, the Director (a dark-suited grey-box figure with sunglasses) walks in through the door on your right | He is hidden by the wall until he steps through the doorway, then turns to face you |
| O2 | A purple panel beside him types out three greeting lines, then asks three questions | Clicking an answer (or 1-4) moves to the next question |
| O3 | "Pulling your file", then the briefing appears on the TV on the left wall | CLASSIFIED header, an operation name, your codename, the objective, then three lines appear one by one |
| O4 | He asks if you accept | "Tell me more" shows the threat line in red; "Accept" stamps MISSION ACCEPTED on the TV |
| O5 | He walks back out through the door | He disappears behind the wall again |
| O6 | A low tone, then a dark figure slides across the window on the back wall | It fades in and out within the window |
| O7 | Footsteps pass behind the door wall from one side to the other, then a thud | You can hear which side they come from (use headphones) |
| O8 | Radio panel in front of you: "You're not alone... find it" | A glinting pistol sits on the cabinet under the TV. After 25 s the radio hints where |
| O9 | Point at the pistol and pull the trigger / click it | It jumps to your hand (Editor: lower right of the view) and the radio says "Good. Keep it close." |

Log lines to send if something is off: every line starting with `[Opening]`, `[Props]`, `[Pointer]` or `[Relay]`.

The briefing is canned until the relay is deployed (`[Opening] briefing from canned`). With the relay, Claude Opus 5.6 writes it from your answers (`[Opening] briefing from relay (claude-opus-5-6, ... ms)`); expect a few seconds' wait.

### Swapping in real models (Tripo or anything else)

**AIQuest > Select Prop Library (swap in real models)** opens the list of slots: `director`, `dossier`, `pistol`, `intruder_shadow`, `glint`, `phone`. Drag a prefab into a slot and press Play: the game uses it instead of the grey box. Details in `docs/models.md`.

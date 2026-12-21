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
3. Controls: hold the **right mouse button** to look around, **WASD** to walk, **Q/E** down/up. Keys **1** room boxes, **2** grey mesh on/off, **3** panel.
4. What to look for:
   - An orange capsule with a black visor crouches **behind the sofa**, stands, steps out to the side, waits, and ducks back. While it is behind the sofa you should not see it.
   - The coffee table turns into a teal "command console" with an amber screen, dissolving in and out on a loop.
   - Coloured labelled boxes show what the room data says (press 1 to hide them).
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

If the panel says **SIMULATED** in the emulator, PICO gave no room data within 20 s: the log says why. Send the log.

Repeat with `livingroom_night`, `bedroom_day` and `museum_day` if there is time (Spike B asks which labels each room has).

Not in this build yet: the wall window onto a skyline (Spike E, clip 3) and the voice relay (Spike D). They come next.

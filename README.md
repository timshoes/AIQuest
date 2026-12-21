# AIQuest

A generative mixed-reality adventure for PICO (and Meta Quest), built by [Ruscella Immersive](https://github.com/timshoes/RuscellaImmersive) for the PICO Space Program "Build with AI" hackathon, Unity track. Working title: VR Adventure.

Your real room stays visible. An AI director writes a three-act mission around it: furniture transforms into story objects, characters step out from behind your sofa and door frame and talk with you, and walls open one at a time onto the story world.

**Status:** week 0 (spikes). See [PROJECT_BRIEF.md](PROJECT_BRIEF.md) for the plan and [docs/TESTING.md](docs/TESTING.md) to run it.

## Repository layout

```text
AIQuest/                 Unity project (open this folder in Unity Hub; Unity 6000.3.25f1)
  Assets/_Project/       our scripts, shaders, editor setup, generated scenes and materials
  Assets/StreamingAssets/ simulated rooms, later fallback missions and canned lines
relay/                   (week 0/1) serverless relay that holds the AI keys; none in the app
docs/spikes/             week 0 spike reports
docs/diagnostics/        logs and room dumps from checkpoints
docs/handoffs/           end-of-session handoffs
CLAUDE.md                working rules for Claude Code
PROJECT_BRIEF.md         scope, architecture, schedule, decisions
```

## Toolchain

| Tool | Version |
| --- | --- |
| Unity Editor | 6000.3.25f1 (what PICO's SDK and templates target; see Spike 0) |
| PICO Unity SDK | `com.bytedance.pico.xr` (OS 6 SDK, 6.3.2 at setup) on Unity OpenXR |
| Base project | PICO's official OpenXR template |
| PICO CLI | `@picoxr/pico-cli` |
| Test target | PICO Emulator 6.3, built-in room `livingroom_day` |

## How it is built

The whole project is written by Claude Code working to [CLAUDE.md](CLAUDE.md), with a spike report for every unknown, a checkpoint per week and a committed handoff after every session. Tim Howes (creative director, Ri) reviews every checkpoint in the PICO emulator.

## License

To be chosen before submission (the rules require a license shown in the repo's About section).

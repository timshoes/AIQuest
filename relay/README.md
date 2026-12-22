# AIQuest relay

A tiny serverless relay on Netlify Functions. The headset app talks only to this relay; the relay
holds the AI keys and calls Claude (later also speech-to-text and text-to-speech). No key is ever in
the app or in this repo.

| Endpoint | Status | What it does |
|---|---|---|
| `POST /api/hello` | Spike D | Room labels in → one in-character line from the Director (Claude Haiku 5.5) + timings |
| `POST /api/briefing` | week 1 | Opening answers + room labels → mission briefing JSON (Claude Opus 5.6, structured output, falls back to another model on refusal) |
| `POST /api/spai` | SPAI 01 | Play summary (numbers, furniture labels and an optional fixed list of deeds) in → SPAI's opening and three answers (Claude Opus 5.6, structured output, falls back to another model on refusal). Finishes inside 18 s, because the app gives up at 20 s and uses its canned lines |
| `POST /api/director` | week 2 | Full MissionPlan JSON |
| `POST /api/talk` | week 3 | Player audio → STT → Claude → JSON reply → TTS audio |

## Deploy (once)

1. Netlify → **Add new project → Import an existing project** → GitHub → `timshoes/AIQuest`.
2. **Base directory:** `relay` (leave the build command empty; publish directory comes from `netlify.toml`).
3. **Site configuration → Environment variables**, add:
   - `ANTHROPIC_API_KEY`: a Claude API key from the Claude Console (keep it secret; never paste it in chat or commit it).
   - `RELAY_APP_TOKEN`: any long random string. The app sends it with every request; it stops casual callers, but it ships inside the APK, so it is not a real secret.
4. Deploy. The site URL (e.g. `https://aiquest-relay.netlify.app`) goes into the Unity asset `Assets/_Project/Resources/RelayConfig.asset` (menu **AIQuest > Select Relay Config**) together with the same `RELAY_APP_TOKEN`.

## Test without the headset

```bash
curl -s -X POST https://<your-site>.netlify.app/api/hello \
  -H "Content-Type: application/json" -H "X-AIQuest-Token: <RELAY_APP_TOKEN>" \
  -d '{"player":"Tim","room":["SOFA","TABLE","DOOR"]}'
```

Expected: `{"say":"...","model":"claude-haiku-5-5","ms":...,"stop_reason":"end_turn"}`. Function logs (Netlify → Logs → Functions) show `[Relay:hello]` lines with timings and token counts.

## Cost guard (to add before the repo is shared widely)

The token check is the only gate today. Before the demo build is public: a per-day call cap and a
per-request size cap on every endpoint (brief §7 risk 7).

## Develop

`npm install`, then `npm run typecheck`.

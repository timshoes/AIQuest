// Spike D: relay hello world. The app sends a short JSON request; the relay asks Claude for a
// one-line in-character greeting and returns it with timings. All keys live in Netlify
// environment variables, never in the app or the repo.
//
//   POST /api/hello
//   headers: X-AIQuest-Token: <RELAY_APP_TOKEN>
//   body:    { "player": "Tim", "room": ["SOFA", "TABLE", "DOOR"] }
//   reply:   { "say": "...", "model": "...", "ms": 812, "stop_reason": "end_turn" }
//
// Env vars (Netlify > Site configuration > Environment variables):
//   ANTHROPIC_API_KEY   the Claude API key (secret)
//   RELAY_APP_TOKEN     shared token the app sends; keeps casual callers out (not a real secret:
//                       it ships inside the APK)
import Anthropic from "@anthropic-ai/sdk";
import type { Config, Context } from "@netlify/functions";

const MODEL = "claude-haiku-5-5"; // dialogue model from the brief (speed first)
const MAX_INPUT_CHARS = 2000;

const client = new Anthropic(); // reads ANTHROPIC_API_KEY

function json(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "content-type": "application/json" },
  });
}

export default async (req: Request, _context: Context): Promise<Response> => {
  const started = Date.now();
  if (req.method !== "POST") return json({ error: "POST only" }, 405);

  const expected = process.env.RELAY_APP_TOKEN;
  if (!expected || req.headers.get("x-aiquest-token") !== expected) {
    console.log("[Relay:hello] rejected: bad or missing app token");
    return json({ error: "unauthorized" }, 401);
  }

  const raw = await req.text();
  if (raw.length > MAX_INPUT_CHARS) return json({ error: "request too large" }, 413);
  let player = "agent";
  let room: string[] = [];
  try {
    const body = JSON.parse(raw || "{}") as { player?: unknown; room?: unknown };
    if (typeof body.player === "string") player = body.player.slice(0, 40);
    if (Array.isArray(body.room)) room = body.room.filter((x): x is string => typeof x === "string").slice(0, 30);
  } catch {
    return json({ error: "body must be JSON" }, 400);
  }

  try {
    const response = await client.messages.create({
      model: MODEL,
      max_tokens: 300,
      output_config: { effort: "low" },
      system:
        "You are The Director, a mission handler in a mixed-reality spy adventure that plays out in the player's own room. " +
        "Reply with ONE short spoken line (under 25 words), in character, plain text, no stage directions.",
      messages: [
        {
          role: "user",
          content: `Greet ${player} on their first connection. The room has: ${room.length ? room.join(", ") : "nothing mapped yet"}. Mention one piece of their furniture.`,
        },
      ],
    });

    if (response.stop_reason === "refusal") {
      console.log("[Relay:hello] refusal", response.stop_details?.category ?? "");
      return json({ say: "", error: "refusal", ms: Date.now() - started }, 200);
    }
    const say = response.content
      .map((b) => (b.type === "text" ? b.text : ""))
      .join("")
      .trim();
    const ms = Date.now() - started;
    console.log(`[Relay:hello] ok ${ms} ms, ${say.length} chars, in ${response.usage.input_tokens} / out ${response.usage.output_tokens} tokens`);
    return json({ say, model: response.model, ms, stop_reason: response.stop_reason });
  } catch (err) {
    const ms = Date.now() - started;
    if (err instanceof Anthropic.RateLimitError) {
      console.log(`[Relay:hello] rate limited after ${ms} ms`);
      return json({ error: "rate_limited", ms }, 429);
    }
    if (err instanceof Anthropic.APIError) {
      console.log(`[Relay:hello] Claude API error ${err.status} after ${ms} ms: ${err.message}`);
      return json({ error: "upstream", status: err.status ?? 502, ms }, 502);
    }
    console.log(`[Relay:hello] failed after ${ms} ms: ${String(err)}`);
    return json({ error: "relay_failed", ms }, 500);
  }
};

export const config: Config = { path: "/api/hello" };

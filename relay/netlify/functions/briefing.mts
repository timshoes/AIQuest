// Opening, step 3: the Director writes the player's mission briefing from their answers and their
// room. The game shows it on the TV (or as a dossier on the table) and asks the player to accept.
// The LLM decides, the game executes: the reply is strict JSON matching BRIEFING_SCHEMA, and the
// app still validates it and falls back to its canned briefing if anything is off.
//
//   POST /api/briefing
//   headers: X-AIQuest-Token: <RELAY_APP_TOKEN>
//   body:    { "theme": "spy", "player": "agent",
//              "answers": [ { "id": "codename", "ask": "...", "answer": "..." }, ... ],
//              "room": ["SOFA", "TABLE", "DOOR", "WINDOW", "SCREEN"] }
//   reply:   { "briefing": { codename, mission_title, objective, lines[3], threat, accept_prompt },
//              "model": "...", "ms": 4210, "stop_reason": "end_turn" }
//
// Model: Claude Opus 5.6 (Tim, 22 Dec: "leverage Opus 5.6"). One call per session, so quality wins
// over speed here; live dialogue stays on Haiku 5.5 (/api/hello, later /api/talk).
// Refusals fall back to another model server-side (fallbacks: "default").
import Anthropic from "@anthropic-ai/sdk";
import type { Config, Context } from "@netlify/functions";

const MODEL = "claude-opus-5-6";
const MAX_INPUT_CHARS = 4000;

const client = new Anthropic(); // reads ANTHROPIC_API_KEY

const BRIEFING_SCHEMA = {
  type: "object",
  additionalProperties: false,
  required: ["codename", "mission_title", "objective", "lines", "threat", "accept_prompt"],
  properties: {
    codename: { type: "string", description: "The player's agent codename, 1-3 words." },
    mission_title: { type: "string", description: "Operation name, 2-4 words, e.g. 'Operation Glass Harbour'." },
    objective: { type: "string", description: "One sentence: what the player must achieve. Under 25 words." },
    lines: {
      type: "array",
      items: { type: "string" },
      description: "Exactly 3 short briefing lines the Director says, each under 22 words.",
    },
    threat: { type: "string", description: "One sentence hinting the enemy already knows where the player lives. Under 20 words." },
    accept_prompt: { type: "string", description: "The Director's question asking the player to accept. Under 12 words." },
  },
} as const;

const SYSTEM =
  "You are The Director, a calm, dry-witted spymaster in a mixed-reality spy adventure that plays out " +
  "in the player's real living room. You write the mission briefing shown on their TV. " +
  "Use the player's answers to shape tone and stakes. Mention one real object from their room by its " +
  "everyday name (sofa, table, window, door, TV). Keep it PG-13: tension and intrigue, no gore, no real " +
  "people, brands or places that could be confused with real events. The mission will soon take the " +
  "player from their room to an airport and onto a plane, so the objective should involve travelling to " +
  "meet a contact or recover something abroad.";

type Answer = { id: string; ask: string; answer: string };

function json(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), { status, headers: { "content-type": "application/json" } });
}

function str(x: unknown, max: number): string {
  return typeof x === "string" ? x.slice(0, max) : "";
}

export default async (req: Request, _context: Context): Promise<Response> => {
  const started = Date.now();
  if (req.method !== "POST") return json({ error: "POST only" }, 405);

  const expected = process.env.RELAY_APP_TOKEN;
  if (!expected || req.headers.get("x-aiquest-token") !== expected) {
    console.log("[Relay:briefing] rejected: bad or missing app token");
    return json({ error: "unauthorized" }, 401);
  }

  const raw = await req.text();
  if (raw.length > MAX_INPUT_CHARS) return json({ error: "request too large" }, 413);
  let theme = "spy";
  let player = "agent";
  let answers: Answer[] = [];
  let room: string[] = [];
  try {
    const body = JSON.parse(raw || "{}") as Record<string, unknown>;
    theme = str(body.theme, 20) || "spy";
    player = str(body.player, 40) || "agent";
    if (Array.isArray(body.answers))
      answers = body.answers.slice(0, 8).map((a) => {
        const o = (a ?? {}) as Record<string, unknown>;
        return { id: str(o.id, 30), ask: str(o.ask, 200), answer: str(o.answer, 120) };
      });
    if (Array.isArray(body.room)) room = body.room.filter((x): x is string => typeof x === "string").slice(0, 30);
  } catch {
    return json({ error: "body must be JSON" }, 400);
  }

  const userText =
    `Theme: ${theme}. Player: ${player}.\n` +
    `Room contains: ${room.length ? room.join(", ") : "unknown"}.\n` +
    `Player's answers:\n${answers.map((a) => `- ${a.ask} -> ${a.answer}`).join("\n") || "- none"}\n` +
    "Write the briefing.";

  try {
    // One retry if structured output enforcement fails (resending can succeed).
    for (let attempt = 1; attempt <= 2; attempt++) {
      const response = await client.beta.messages.create({
        model: MODEL,
        max_tokens: 4000,
        betas: ["server-side-fallback-2026-07-01"],
        fallbacks: "default",
        output_config: { effort: "medium", format: { type: "json_schema", schema: BRIEFING_SCHEMA } },
        system: SYSTEM,
        messages: [{ role: "user", content: userText }],
      });
      const ms = Date.now() - started;

      if (response.stop_reason === "refusal") {
        console.log(`[Relay:briefing] refusal after ${ms} ms`, response.stop_details?.category ?? "");
        return json({ error: "refusal", ms }, 200);
      }
      if (response.stop_reason === "schema_enforcement_failed") {
        console.log(`[Relay:briefing] schema enforcement failed (attempt ${attempt}) after ${ms} ms`);
        continue;
      }
      const text = response.content.map((b) => (b.type === "text" ? b.text : "")).join("");
      let briefing: unknown;
      try {
        briefing = JSON.parse(text);
      } catch {
        console.log(`[Relay:briefing] reply was not JSON (attempt ${attempt}, ${text.length} chars)`);
        continue;
      }
      console.log(
        `[Relay:briefing] ok ${ms} ms, model ${response.model}, ${text.length} chars, ` +
          `in ${response.usage.input_tokens} / out ${response.usage.output_tokens} tokens, stop ${response.stop_reason}`,
      );
      return json({ briefing, model: response.model, ms, stop_reason: response.stop_reason });
    }
    return json({ error: "bad_output", ms: Date.now() - started }, 502);
  } catch (err) {
    const ms = Date.now() - started;
    if (err instanceof Anthropic.RateLimitError) {
      console.log(`[Relay:briefing] rate limited after ${ms} ms`);
      return json({ error: "rate_limited", ms }, 429);
    }
    if (err instanceof Anthropic.APIError) {
      console.log(`[Relay:briefing] Claude API error ${err.status} after ${ms} ms: ${err.message}`);
      return json({ error: "upstream", status: err.status ?? 502, ms }, 502);
    }
    console.log(`[Relay:briefing] failed after ${ms} ms: ${String(err)}`);
    return json({ error: "relay_failed", ms }, 500);
  }
};

export const config: Config = { path: "/api/briefing" };

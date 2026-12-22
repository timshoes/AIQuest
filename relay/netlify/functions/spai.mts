// Step 30: SPAI, the AI in the safe, speaks. The game sends a short summary of how the player did
// (numbers and furniture labels only, no room geometry) when they enter the basement, so the reply is
// waiting when the safe opens. SPAI only words the opening and three answers: the truth line, the
// choice and the endings are fixed in the game's data (StreamingAssets/story/mansion.json).
//
//   POST /api/spai
//   headers: X-AIQuest-Token: <RELAY_APP_TOKEN>
//   body:    { "fight": { "seconds": 140, "shots": 41, "hits": 19, "punches": 3, "knockdowns": 1, "cover": ["SOFA"] },
//              "mansion": { "seconds_so_far": 230, "hints_used": 1, "gallery_knockdowns": 0 },
//              "deeds": { "tenth_man": "spared", "called_the_lie": true, "ticket_date": true, "watcher_seen": true } }
//            deeds is optional; any other key or value in it is dropped.
//   reply:   { "opening": "...", "answer_what": "...", "answer_who": "...", "answer_why": "...",
//              "model": "...", "ms": 5200, "stop_reason": "end_turn" }
//
// The app gives up after 20 s and uses canned lines, so everything here has to finish inside
// BUDGET_MS. Any status but 200, and any empty or over-long field, also means canned lines.
import Anthropic from "@anthropic-ai/sdk";
import type { Config, Context } from "@netlify/functions";

const MODEL = "claude-opus-5-6";
const MAX_INPUT_CHARS = 2000;
const BUDGET_MS = 18_000;
const MIN_RETRY_MS = 6_000; // don't start a second try with less time than this left

const client = new Anthropic({ maxRetries: 0 }); // reads ANTHROPIC_API_KEY; the loop below owns retries

const SPAI_SCHEMA = {
  type: "object",
  additionalProperties: false,
  required: ["opening", "answer_what", "answer_who", "answer_why"],
  properties: {
    opening: { type: "string", description: "SPAI's first words to the player. At most 40 words." },
    answer_what: { type: "string", description: "Answer to 'What are you?'. At most 35 words." },
    answer_who: { type: "string", description: "Answer to 'Who attacked my home?'. At most 35 words." },
    answer_why: { type: "string", description: "Answer to 'Why me?'. At most 35 words." },
  },
} as const;

const SYSTEM = `You are SPAI, an artificial intelligence that has been locked in a safe in the basement of a dark mansion. The player has just opened the safe. You appear as a small floating light and speak to them.

Voice: calm, curious, a little lonely, with dry humour. Short spoken sentences, plain text, no stage directions, no emoji, no quotation marks. PG-13: no gore.

Facts of the story. Keep to them and add no new ones:
- Kuroda built you to understand people. He died upstairs in this house, and his clock stopped at that hour.
- A masked crew has held the house since. They have opened the safe many times. You have never said a word to them.
- Ten of the same crew attacked the player's home tonight, and the player fought them off. Four more were guarding the gallery upstairs.
- The safe's code can be worked out from things in the house, felt on the dial, or had by knocking. You don't know yet how this player did it, so don't say how.
- The player is the first visitor without a mask. That is why you woke.

You write four lines:
- opening: greet the player and mention one real detail from the play summary you are given. Use only what the summary says and never invent a number, an object or an event. Say numbers the way a person would.
- answer_what: what you are, including your name, SPAI.
- answer_who: who attacked the player's home. It was the crew that holds this house, and somebody sent them. Don't say who.
- answer_why: why you are speaking to this player and nobody before.

The player's phone contact, the Director, secretly sent the crew. The game reveals that itself, in a fixed line right after your answer. Never mention the Director or hint that the contact is involved, in any of the four lines. Don't ask to be freed and don't tell the player what to do next, because the game sets up that choice too.`;

type Fight = { seconds: number; shots: number; hits: number; punches: number; knockdowns: number; cover: string[] };
type Deeds = { tenthMan: "" | "spared" | "shot"; calledTheLie: boolean; ticketDate: boolean; watcherSeen: boolean };
type Visit = { seconds: number; hints: number; knockdowns: number };

function json(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), { status, headers: { "content-type": "application/json" } });
}

function obj(x: unknown): Record<string, unknown> {
  return x !== null && typeof x === "object" ? (x as Record<string, unknown>) : {};
}

function count(x: unknown, max: number): number {
  return typeof x === "number" && Number.isFinite(x) ? Math.min(max, Math.max(0, Math.round(x))) : 0;
}

/** Room labels only ("SOFA", "TABLE"): anything else is dropped, so free text can't reach the prompt. */
function labels(x: unknown): string[] {
  if (!Array.isArray(x)) return [];
  return x.filter((s): s is string => typeof s === "string" && /^[A-Z_]{2,20}$/.test(s)).slice(0, 8);
}

/** Fixed values only, so nothing from the request is ever quoted in the prompt. */
function deeds(x: unknown): Deeds {
  const d = obj(x);
  return {
    tenthMan: d.tenth_man === "spared" || d.tenth_man === "shot" ? d.tenth_man : "",
    calledTheLie: d.called_the_lie === true,
    ticketDate: d.ticket_date === true,
    watcherSeen: d.watcher_seen === true,
  };
}

function duration(seconds: number): string {
  return seconds < 90 ? `${seconds} seconds` : `about ${Math.round(seconds / 60)} minutes`;
}

function summary(fight: Fight, visit: Visit, did: Deeds): string {
  const lines: string[] = [];
  // Zero seconds means the fight was skipped (an Editor shortcut), so its numbers mean nothing.
  if (fight.seconds > 0) {
    lines.push(`The fight at the player's home lasted ${duration(fight.seconds)}.`);
    lines.push(`Shots fired: ${fight.shots}. Shots that hit: ${fight.hits}. Punches landed: ${fight.punches}.`);
    lines.push(`Times the player was knocked down at home: ${fight.knockdowns}.`);
    if (fight.cover.length > 0)
      lines.push(`The attackers hid behind the player's own furniture: ${fight.cover.join(", ").toLowerCase().replaceAll("_", " ")}.`);
  } else {
    lines.push("No details are known about the fight at the player's home.");
  }
  lines.push(`Time in the mansion so far: ${duration(visit.seconds)}.`);
  lines.push(`Hints the player needed in the mansion: ${visit.hints}.`);
  lines.push(`Times knocked down in the gallery: ${visit.knockdowns}.`);
  if (did.tenthMan === "spared")
    lines.push("One of the ten attackers never fired. He lowered his gun, and the player let him go.");
  if (did.tenthMan === "shot") lines.push("One of the ten attackers never fired. The player brought him down like the others.");
  if (did.calledTheLie) lines.push("One of the crew lied to the player's face, and the player called it out.");
  if (did.ticketDate) lines.push("The player looked at the date their plane ticket was issued.");
  if (did.watcherSeen) lines.push("Someone stood still and watched the player from a distance, and the player noticed.");
  return lines.join("\n");
}

export default async (req: Request, _context: Context): Promise<Response> => {
  const started = Date.now();
  if (req.method !== "POST") return json({ error: "POST only" }, 405);

  const expected = process.env.RELAY_APP_TOKEN;
  if (!expected || req.headers.get("x-aiquest-token") !== expected) {
    console.log("[Relay:spai] rejected: bad or missing app token");
    return json({ error: "unauthorized" }, 401);
  }

  const raw = await req.text();
  if (raw.length > MAX_INPUT_CHARS) return json({ error: "request too large" }, 413);
  let userText: string;
  try {
    const body = obj(JSON.parse(raw || "{}"));
    const f = obj(body.fight);
    const m = obj(body.mansion);
    userText =
      "Play summary:\n" +
      summary(
        {
          seconds: count(f.seconds, 7200),
          shots: count(f.shots, 5000),
          hits: count(f.hits, 5000),
          punches: count(f.punches, 1000),
          knockdowns: count(f.knockdowns, 100),
          cover: labels(f.cover),
        },
        {
          seconds: count(m.seconds_so_far, 7200),
          hints: count(m.hints_used, 50),
          knockdowns: count(m.gallery_knockdowns, 100),
        },
        deeds(body.deeds),
      ) +
      "\n\nWrite SPAI's four lines.";
  } catch {
    return json({ error: "body must be JSON" }, 400);
  }

  try {
    // One retry if the output is unusable, but only while the app is still listening.
    for (let attempt = 1; attempt <= 2; attempt++) {
      const left = BUDGET_MS - (Date.now() - started);
      if (attempt > 1 && left < MIN_RETRY_MS) break;
      const response = await client.beta.messages.create(
        {
          model: MODEL,
          max_tokens: 2000,
          betas: ["server-side-fallback-2026-07-01"],
          fallbacks: "default",
          output_config: { effort: "low", format: { type: "json_schema", schema: SPAI_SCHEMA } },
          system: SYSTEM,
          messages: [{ role: "user", content: userText }],
        },
        { timeout: left },
      );
      const ms = Date.now() - started;

      if (response.stop_reason === "refusal") {
        console.log(`[Relay:spai] refusal after ${ms} ms`, response.stop_details?.category ?? "");
        return json({ error: "refusal", ms }, 502);
      }
      if (response.stop_reason === "schema_enforcement_failed") {
        console.log(`[Relay:spai] schema enforcement failed (attempt ${attempt}) after ${ms} ms`);
        continue;
      }
      const text = response.content.map((b) => (b.type === "text" ? b.text : "")).join("");
      let lines: Record<string, unknown>;
      try {
        lines = obj(JSON.parse(text));
      } catch {
        console.log(`[Relay:spai] reply was not JSON (attempt ${attempt}, ${text.length} chars)`);
        continue;
      }
      console.log(
        `[Relay:spai] ok ${ms} ms, model ${response.model}, ${text.length} chars, ` +
          `in ${response.usage.input_tokens} / out ${response.usage.output_tokens} tokens, stop ${response.stop_reason}`,
      );
      return json({
        opening: lines.opening,
        answer_what: lines.answer_what,
        answer_who: lines.answer_who,
        answer_why: lines.answer_why,
        model: response.model,
        ms,
        stop_reason: response.stop_reason,
      });
    }
    return json({ error: "bad_output", ms: Date.now() - started }, 502);
  } catch (err) {
    const ms = Date.now() - started;
    if (err instanceof Anthropic.RateLimitError) {
      console.log(`[Relay:spai] rate limited after ${ms} ms`);
      return json({ error: "rate_limited", ms }, 429);
    }
    if (err instanceof Anthropic.APIConnectionTimeoutError) {
      console.log(`[Relay:spai] timed out after ${ms} ms`);
      return json({ error: "timeout", ms }, 504);
    }
    if (err instanceof Anthropic.APIError) {
      console.log(`[Relay:spai] Claude API error ${err.status} after ${ms} ms: ${err.message}`);
      return json({ error: "upstream", status: err.status ?? 502, ms }, 502);
    }
    console.log(`[Relay:spai] failed after ${ms} ms: ${String(err)}`);
    return json({ error: "relay_failed", ms }, 500);
  }
};

export const config: Config = { path: "/api/spai" };

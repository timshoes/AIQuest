using System;
using System.Collections;
using System.Linq;
using Ri.AIQuest.Combat;
using Ri.AIQuest.Core;
using Ri.AIQuest.Net;
using Ri.AIQuest.Room;
using UnityEngine;

namespace Ri.AIQuest.Story
{
    // Step 30: SPAI wakes, talks (live Claude Opus 5.6 through the relay, canned lines if late or
    // offline), the player chooses its fate, and goes home. The LLM only words the opening and three
    // answers; the truth, the choice and the endings are fixed by the data.
    public partial class MansionSequence
    {
        [Serializable] class SpaiFight { public int seconds, shots, hits, punches, knockdowns; public string[] cover = new string[0]; }
        [Serializable] class SpaiVisit { public int seconds_so_far, hints_used, gallery_knockdowns; }
        [Serializable] class SpaiDeeds { public string tenth_man = ""; public bool called_the_lie, ticket_date, watcher_seen; }
        [Serializable] class SpaiRequest { public SpaiFight fight = new SpaiFight(); public SpaiVisit mansion = new SpaiVisit(); public SpaiDeeds deeds = new SpaiDeeds(); }

        const float SpaiTimeout = 20f;
        const int MaxLine = 400;

        SpaiLines _live;
        bool _spaiAnswered;
        string _spaiReason = "no answer yet";

        IEnumerator AskSpai()
        {
            _live = null;
            _spaiAnswered = false;
            var ask = new SpaiRequest();
            if (Guards != null)
            {
                ask.fight.seconds = Mathf.RoundToInt(Guards.FightSeconds);
                ask.fight.hits = Guards.Hits;
                ask.fight.punches = Guards.Punches;
                ask.fight.cover = Guards.CoverUsed.ToArray();   // labels only, no room geometry
            }
            if (Gun != null) ask.fight.shots = Gun.Shots;
            if (Player != null) ask.fight.knockdowns = Player.Knockdowns - _galleryKnockdowns;
            ask.mansion.seconds_so_far = Mathf.RoundToInt(Time.time - _startedAt);
            ask.mansion.hints_used = StuckHelp.Given - _helpedBefore;
            ask.mansion.gallery_knockdowns = _galleryKnockdowns;

            ask.deeds.tenth_man = PlayerDeeds.TenthMan;
            ask.deeds.called_the_lie = PlayerDeeds.Has("called_the_lie");
            ask.deeds.ticket_date = PlayerDeeds.Has("ticket_date");
            ask.deeds.watcher_seen = PlayerDeeds.Has("watcher_seen");

            RelayResult result = default;
            yield return RelayClient.Post(RelayConfig.Load(), "/api/spai", JsonUtility.ToJson(ask), r => result = r, SpaiTimeout);
            if (result.Ok)
            {
                try { _live = JsonUtility.FromJson<SpaiLines>(result.Body); }
                catch (Exception e) { _spaiReason = "reply was not JSON: " + e.Message; }
                if (_live != null && string.IsNullOrWhiteSpace(_live.opening) && string.IsNullOrWhiteSpace(_live.answer_what)) { _live = null; _spaiReason = "empty reply"; }
            }
            else _spaiReason = result.Error;
            _spaiAnswered = true;
            Debug.Log($"{Tag} {(_live != null ? "spai live" : $"spai canned ({_spaiReason})")}");
        }

        /// <summary>The live line if it is usable, else the canned one. Per field, so one bad line doesn't cost the rest.</summary>
        string SpaiLine(string field, string live, string canned)
        {
            if (!string.IsNullOrWhiteSpace(live) && live.Length <= MaxLine) return live.Trim();
            if (_live != null) Debug.LogWarning($"{Tag} spai canned for {field} ({(string.IsNullOrWhiteSpace(live) ? "missing" : "too long")})");
            return canned;
        }

        IEnumerator Spai()
        {
            SetState("spai");
            var script = _data.spai;
            Vector3 player = PlayerLocal();

            _goingOut = false;
            // The light: a small bright core and a soft halo. No character model.
            var light = new GameObject("SPAI").transform;
            light.SetParent(transform, false);
            light.localPosition = _safe != null ? _safe.localPosition + _safeInward * 0.12f : player + Vector3.forward;
            _pieces.Add(light.gameObject);
            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(light, false);
            core.transform.localScale = Vector3.one * 0.06f;
            var cr = core.GetComponent<MeshRenderer>();
            cr.sharedMaterial = GlowMaterial;
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", new Color(0.75f, 0.95f, 1f));
            cr.SetPropertyBlock(tint);
            var halo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(halo.GetComponent<Collider>());
            halo.transform.SetParent(light, false);
            halo.GetComponent<MeshFilter>().mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };   // the soft shader multiplies by vertex colour
            var hr = halo.GetComponent<MeshRenderer>();
            hr.sharedMaterial = HaloMaterial != null ? HaloMaterial : GlowMaterial;
            halo.AddComponent<FaceCamera>();
            var glow = light.gameObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(0.6f, 0.85f, 1f);
            glow.range = 4f;
            glow.shadows = LightShadows.None;
            StartCoroutine(Pulse(light, halo.transform, hr, glow));

            // Give a late answer up to 3 s while the light wakes, then go with the canned lines.
            for (float t = 0f; t < 3f && !_spaiAnswered; t += Time.deltaTime) yield return null;
            if (!_spaiAnswered) Debug.Log($"{Tag} spai canned (still waiting when the safe opened)");
            var live = _live ?? new SpaiLines();

            // Drift out to about a metre from the player, just below eye height.
            Vector3 from = light.localPosition;
            Vector3 toSafe = RoomGeometry.Flat(from - player);
            Vector3 dir = RoomGeometry.DirOr(toSafe, Vector3.forward);
            Vector3 rest = player + dir * Mathf.Clamp(toSafe.magnitude - 0.35f, 0.5f, 1f);
            rest.y = Mathf.Max(Room.FloorY + 0.9f, player.y - 0.15f);
            for (float t = 0f; t < 2.5f; t += Time.deltaTime)
            {
                light.localPosition = Vector3.Lerp(from, rest, Mathf.SmoothStep(0f, 1f, t / 2.5f));
                yield return null;
            }

            // Its words, beside it.
            if (Panel != null)
            {
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                Panel.transform.position = transform.TransformPoint(rest + side * 0.62f + dir * 0.15f + Vector3.up * 0.2f);
                Vector3 look = Panel.transform.position - (Camera.main != null ? Camera.main.transform.position : transform.position);
                Panel.transform.rotation = Quaternion.LookRotation(RoomGeometry.DirOr(look, Vector3.forward), Vector3.up);
            }

            yield return SpaiSays(SpaiLine("opening", live.opening, script.canned.opening));
            int asked = -1;
            if (Panel != null)
            {
                yield return Panel.Ask(data_name, "Ask me one thing.", new[] { script.questions.what, script.questions.who, script.questions.why }, i => asked = i);
                while (asked < 0) yield return null;
            }
            else asked = 0;
            Debug.Log($"{Tag} asked question {asked + 1}");
            string answer = asked == 0 ? SpaiLine("answer_what", live.answer_what, script.canned.answer_what)
                          : asked == 1 ? SpaiLine("answer_who", live.answer_who, script.canned.answer_who)
                          : SpaiLine("answer_why", live.answer_why, script.canned.answer_why);
            yield return SpaiSays(answer);
            yield return SpaiAsksBack();
            yield return SpaiSays(script.truth);

            // The choice. No timer.
            SetState("choice");
            string choice = null;
            _phone.ClearButtons();
            _phone.Show(Contact, "", "");
            _phone.Moment(5, Contact);
            _phone.AddButton(script.send_button, "button", () => choice = choice ?? "send");
            var click = light.gameObject.AddComponent<SphereCollider>();
            click.radius = 0.12f;
            light.gameObject.AddComponent<Choosable>().Chosen = () => { if (!XRRig.XRActive) choice = choice ?? "free"; };   // headset: the phone has to be held to it
            if (Panel != null) yield return Panel.Say(data_name, script.choice_prompt);
            float close = 0f;
            while (choice == null)
            {
                bool near = XRRig.XRActive && _phone.Held && Vector3.Distance(_phone.transform.position, light.position) < 0.25f;
                close = near ? close + Time.deltaTime : 0f;
                if (near) Haptics.Pulse(_phone.HeldBy, 0.2f, 0.05f);
                if (close >= 1f) choice = "free";
                yield return null;
            }
            Destroy(click);
            _phone.ClearButtons();
            Debug.Log($"{Tag} choice: {choice}");
            PlayerDeeds.SetChoice(choice);

            bool free = choice == "free";
            yield return SpaiSays(free ? script.farewell_free : script.farewell_send);
            _goingOut = true;
            Vector3 start = light.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f)
            {
                float s = 1f - Mathf.SmoothStep(0f, 1f, t);
                if (free) light.position = Vector3.Lerp(_phone.transform.position, start, s);   // into the phone
                light.localScale = Vector3.one * Mathf.Max(0.01f, s);
                glow.intensity = 1.5f * s;
                yield return null;
            }
            light.gameObject.SetActive(false);
            if (Panel != null) Panel.Hide();
            yield return Home(free ? _data.endings.free : _data.endings.send, free);
        }

        /// <summary>Its one question to the player, before the truth: what they made of the evening.</summary>
        IEnumerator SpaiAsksBack()
        {
            var q = FreerStory.Current.spai_asks;
            if (Panel == null || q.replies == null || q.replies.Length == 0) yield break;
            int reply = -1;
            yield return Panel.Ask(data_name, q.question, q.replies, i => reply = i);
            while (reply < 0) yield return null;
            Debug.Log($"{Tag} SPAI asked who sent them: \"{q.replies[reply]}\"");
            if (reply == q.right) PlayerDeeds.Set("named_director");
            yield return SpaiSays(reply == q.right ? q.if_right : q.if_other);
        }

        /// <summary>
        /// Up to three true things about what the player did, one at a time. Freed, SPAI says them; handed
        /// over, the same facts arrive on the phone like a file on the player.
        /// </summary>
        IEnumerator WhatYouDid(bool free, string from)
        {
            var lines = PlayerDeeds.Lines(FreerStory.Current.deeds, free);
            Debug.Log($"[Deeds] ending ({(free ? "free" : "send")}): {string.Join(" | ", lines)}");
            if (free && Panel != null)
            {
                var cam = Camera.main;
                Vector3 ahead = cam != null ? RoomGeometry.DirOr(transform.InverseTransformDirection(cam.transform.forward), Vector3.forward) : Vector3.forward;
                Panel.transform.position = transform.TransformPoint(PlayerLocal() + ahead * 1.3f + Vector3.up * 0.1f);
                Panel.transform.rotation = transform.rotation * Quaternion.LookRotation(ahead);
            }
            foreach (var line in lines)
            {
                if (free && Panel != null) yield return Panel.Say(data_name, line);
                else _phone.Continue(from, line);
                yield return new WaitForSeconds(3f);
            }
            if (Panel != null) Panel.Hide();
        }

        const string data_name = "SPAI";
        bool _speaking, _goingOut;

        IEnumerator SpaiSays(string line)
        {
            if (Panel == null) { _phone.Echo(line); yield return new WaitForSeconds(4f); yield break; }
            _speaking = true;
            yield return Panel.Say(data_name, line);
            _speaking = false;
            yield return new WaitForSeconds(Mathf.Clamp((line ?? "").Length * 0.03f, 1.5f, 6f));   // time to finish reading
        }

        IEnumerator Pulse(Transform light, Transform halo, Renderer haloRenderer, Light glow)
        {
            var block = new MaterialPropertyBlock();
            float level = 0f;
            while (light != null && !_goingOut)
            {
                float target = _speaking ? 0.8f + 0.2f * Mathf.Sin(Time.time * 5f) : 0.45f + 0.08f * Mathf.Sin(Time.time * 1.5f);
                level = Mathf.MoveTowards(level, target, Time.deltaTime * 1.2f);
                halo.localScale = Vector3.one * (0.14f + 0.16f * level);
                block.SetColor("_BaseColor", new Color(0.5f, 0.85f, 1f, level));
                haloRenderer.SetPropertyBlock(block);
                glow.intensity = 1.5f * level;
                yield return null;
            }
        }

        // ------------------------------------------------------------------ home

        IEnumerator Home(MansionText last, bool free)
        {
            var fx = ScreenFx.Instance;
            if (fx != null) yield return fx.Fade(0f, 1f, 1.5f);
            SetState("home");
            Vector3 player = PlayerLocal();
            Breacher.ClearAll();
            CleanUp();
            // The hole is still where it was blown, with night behind it.
            var b = HomeBreach(player);
            Breacher.Open("blast", b.centre, b.inward, b.width, b.height, 0.05f, backdrop: false);
            if (Views != null) Views.Build("home_night", b.centre, b.inward, b.width, b.height, Room.FloorY);
            _phone.Show(last.from, "", "");
            yield return new WaitForSeconds(1f);
            if (fx != null) yield return fx.Fade(1f, 0f, 1.5f);

            yield return new WaitForSeconds(2f);
            _phone.Continue(last.from, last.text);
            Haptics.Pulse(Hand.Left, 0.6f, 0.4f);
            Haptics.Pulse(Hand.Right, 0.6f, 0.4f);
            Debug.Log($"{Tag} last text from {last.from}: {last.text}");
            yield return new WaitForSeconds(4f);
            yield return WhatYouDid(free, last.from);

            SetState("title");
            var cam = Camera.main;
            Vector3 ahead = cam != null ? RoomGeometry.DirOr(transform.InverseTransformDirection(cam.transform.forward), Vector3.forward) : Vector3.forward;
            Vector3 at = PlayerLocal() + ahead * 1.6f;
            var canvas = WorldCanvas("Title", transform, at, Quaternion.LookRotation(ahead), new Vector2(1600f, 500f), 0.001f, out var group);
            var t = WorldText(_data.title, canvas, new Vector2(1600f, 400f), Vector2.zero, 300, Color.white);
            t.alignment = TextAnchor.MiddleCenter;
            t.fontStyle = FontStyle.Bold;
            _pieces.Add(canvas.gameObject);
            for (float u = 0f; u < 1f; u += Time.deltaTime / 1.5f) { group.alpha = u; yield return null; }
            group.alpha = 1f;
            Debug.Log($"{Tag} the end: {Time.time - _startedAt:F0} s in the mansion, helped {StuckHelp.Given - _helpedBefore} times");
        }
    }
}

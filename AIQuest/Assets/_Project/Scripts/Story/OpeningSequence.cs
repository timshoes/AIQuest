using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ri.AIQuest.Net;
using Ri.AIQuest.Room;
using UnityEngine;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// The spy opening, in the player's own room:
    ///   1. The Director walks in through the real door (hidden by the wall until he steps through).
    ///   2. He asks setup questions; the answers shape the mission.
    ///   3. The briefing appears on the TV (or as a dossier on the table); the player accepts it.
    ///   4. He leaves. A shadow crosses the window, footsteps pass behind the door, something thuds.
    ///   5. On the radio: "You're not alone. Find a weapon." A pistol is hidden on a piece of furniture.
    /// Next beat (not built yet): the phone with the flight ticket.
    ///
    /// Everything happens in tracking space (this object sits at the room root's origin), placed from
    /// the room's string labels, so it works in the PICO emulator's rooms and in the simulated room.
    /// Every relay call has a canned fallback from StreamingAssets/story/opening_spy.json.
    /// </summary>
    public class OpeningSequence : MonoBehaviour
    {
        const string Tag = "[Opening]";

        [Header("Scene wiring (set by AIQuest > Setup All)")]
        public RoomBootstrap Rooms;
        public Placeholders Props;
        public SpeechPanel DirectorPanel;
        public SpeechPanel RadioPanel;
        public Transform RightHand;

        [Header("Story")]
        public string ScriptFile = "opening_spy.json";
        public float StartDelay = 2f;
        public float WalkSpeed = 0.9f;
        public float BriefingTimeout = 40f;
        [Tooltip("Seconds before the radio hints where the weapon is.")]
        public float WeaponHintAfter = 25f;

        [Header("Sounds (empty = synthesised placeholder)")]
        public AudioClip FootstepClip;
        public AudioClip ThudClip;
        public AudioClip StingClip;

        public string State { get; private set; } = "loading";

        IRoomProvider _provider;
        OpeningScript _script;
        RoomModel Room => _provider?.Room;
        readonly List<OpeningQuestion> _asked = new List<OpeningQuestion>();
        readonly List<string> _answers = new List<string>();
        MissionBriefing _briefing;
        string _briefingSource = "canned";
        GameObject _director;
        Vector3 _directorOut;      // where he came in from (behind the door)
        BriefingBoard _board;
        RoomEntity _briefingSurface;
        bool _weaponTaken;

        string Director => _script?.director_name ?? "The Director";

        void Awake()
        {
            if (Rooms != null) Rooms.ProviderChosen += p => _provider = p;
        }

        IEnumerator Start()
        {
            if (FootstepClip == null) FootstepClip = ProceduralSfx.Footstep();
            if (ThudClip == null) ThudClip = ProceduralSfx.Thud();
            if (StingClip == null) StingClip = ProceduralSfx.Sting();
            if (DirectorPanel != null) DirectorPanel.gameObject.SetActive(false);
            if (RadioPanel != null) RadioPanel.gameObject.SetActive(false);

            yield return OpeningScript.Load(ScriptFile, s => _script = s);
            SetState("waiting for room");
            while (Room == null) yield return null;
            Debug.Log($"{Tag} room ready: {Room.Summary()}");
            yield return new WaitForSeconds(StartDelay);

            yield return DirectorArrives();
            yield return Greeting();
            yield return Questions();
            yield return FetchBriefing();
            yield return ShowBriefingAndAccept();
            yield return DirectorLeaves();
            yield return Disturbance();
            yield return FindWeapon();
            SetState("armed: waiting for the next beat (phone and flight ticket)");
        }

        void SetState(string s)
        {
            State = s;
            Debug.Log($"{Tag} state -> {s}");
        }

        // ------------------------------------------------------------------ 1. the Director arrives

        IEnumerator DirectorArrives()
        {
            SetState("director arrives");
            float floor = Room.FloorY;
            Vector3 player = PlayerLocal();
            var door = Room.WithLabel("DOOR").OrderBy(d => Flat(d.center - player).sqrMagnitude).FirstOrDefault();
            Vector3 start, end;
            if (door != null)
            {
                Vector3 inward = InwardNormal(door);
                Vector3 foot = new Vector3(door.center.x, floor, door.center.z);
                start = foot - inward * 0.8f;     // behind the wall: the occluder hides him
                end = foot + inward * 1.1f;
                Debug.Log($"{Tag} director enters through the DOOR at {Fmt(door.center)}");
            }
            else
            {
                var spot = HidingSpots.Find(Room, player).FirstOrDefault();
                if (spot != null)
                {
                    start = spot.Hide;
                    end = spot.StepOut;
                    Debug.Log($"{Tag} no DOOR in the room data: director steps out from behind the {spot.Cover.label}");
                }
                else
                {
                    start = end = player + Flat(Camera.main != null ? transform.InverseTransformDirection(Camera.main.transform.forward) : Vector3.forward).normalized * 2.2f;
                    start.y = end.y = floor;
                    Debug.LogWarning($"{Tag} no DOOR and no hiding spot: director appears in front of the player");
                }
            }
            _directorOut = start;
            _director = Props.Spawn("director", transform, start, Quaternion.LookRotation(DirOr(end - start, player - start)));
            yield return Walk(_director.transform, end, WalkSpeed);
            yield return Face(_director.transform, PlayerLocal(), 0.6f);
            PlacePanelBeside(DirectorPanel, _director.transform);
        }

        // ------------------------------------------------------------------ 2. greeting and questions

        IEnumerator Greeting()
        {
            SetState("greeting");
            foreach (var line in _script.greeting) yield return SayAndHold(DirectorPanel, Director, line);
        }

        IEnumerator Questions()
        {
            SetState("questions");
            foreach (var q in _script.questions)
            {
                if (q.options == null || q.options.Length == 0) continue;
                int pick = -1;
                PlacePanelBeside(DirectorPanel, _director.transform);
                yield return DirectorPanel.Ask(Director, q.ask, q.options, i => pick = i);
                while (pick < 0) yield return null;
                _asked.Add(q);
                _answers.Add(q.options[pick]);
                Debug.Log($"{Tag} answer {q.id} = '{q.options[pick]}'");
                yield return new WaitForSeconds(0.4f);
            }
        }

        // ------------------------------------------------------------------ 3. the briefing

        [Serializable] class AnswerDto { public string id; public string ask; public string answer; }
        [Serializable] class BriefingRequest { public string theme; public string player; public AnswerDto[] answers; public string[] room; }
        [Serializable] class BriefingReply { public MissionBriefing briefing; public string model; public float ms; public string error; }

        IEnumerator FetchBriefing()
        {
            SetState("fetching briefing");
            string codename = AnswerFor("codename") ?? _script.briefing.codename;
            var config = RelayConfig.Load();
            float started = Time.realtimeSinceStartup;
            StartCoroutine(DirectorPanel.Say(Director, _script.fetching_line));

            if (config != null && config.IsSet)
            {
                var req = new BriefingRequest
                {
                    theme = _script.theme,
                    player = codename,
                    answers = _asked.Select((q, i) => new AnswerDto { id = q.id, ask = q.ask, answer = _answers[i] }).ToArray(),
                    room = Room.entities.Select(e => e.label).Distinct().OrderBy(l => l).ToArray(),
                };
                yield return RelayClient.Post(config, "/api/briefing", JsonUtility.ToJson(req), r =>
                {
                    if (!r.Ok) { Debug.LogWarning($"{Tag} briefing relay failed: {r.Error}"); return; }
                    BriefingReply reply = null;
                    try { reply = JsonUtility.FromJson<BriefingReply>(r.Body); }
                    catch (Exception e) { Debug.LogWarning($"{Tag} briefing reply is not JSON: {e.Message}"); }
                    if (reply?.briefing != null && reply.briefing.IsValid)
                    {
                        _briefing = reply.briefing;
                        if (_briefing.lines.Length > 4) _briefing.lines = _briefing.lines.Take(4).ToArray();
                        _briefingSource = $"relay ({reply.model}, {reply.ms:F0} ms)";
                    }
                    else Debug.LogWarning($"{Tag} briefing reply missing fields ({reply?.error ?? "no briefing"}): using canned");
                }, BriefingTimeout);
            }
            else Debug.LogWarning($"{Tag} relay not set (Resources/RelayConfig): using the canned briefing");

            if (_briefing == null)
            {
                _briefing = _script.briefing;
                _briefing.codename = codename;
                _briefingSource = "canned";
            }
            float elapsed = Time.realtimeSinceStartup - started;
            Debug.Log($"{Tag} briefing from {_briefingSource} after {elapsed * 1000f:F0} ms: '{_briefing.mission_title}'");
            if (elapsed < 2.5f) yield return new WaitForSeconds(2.5f - elapsed);
        }

        IEnumerator ShowBriefingAndAccept()
        {
            SetState("briefing");
            var screen = Room.WithLabel("SCREEN").Concat(Room.WithLabel("TV")).OrderByDescending(e => e.size.x * e.size.y).FirstOrDefault();
            string sayWhere;
            if (screen != null && screen.size.x > 0.4f)
            {
                Vector3 inward = InwardNormal(screen);
                _board = BriefingBoard.Create(transform, "screen", screen.size.x * 0.96f);
                _board.transform.localPosition = screen.center + inward * 0.03f;
                _board.transform.localRotation = Quaternion.LookRotation(-inward, Vector3.up);
                _briefingSurface = screen;
                sayWhere = _script.briefing_on_screen;
                Debug.Log($"{Tag} briefing on the SCREEN at {Fmt(screen.center)}");
            }
            else
            {
                var table = Room.Largest("TABLE") ?? Room.Furniture.OrderByDescending(e => e.Footprint).FirstOrDefault();
                Vector3 player = PlayerLocal();
                Vector3 top = table != null ? new Vector3(table.center.x, table.TopY, table.center.z) : player + Vector3.forward;
                Vector3 toPlayer = DirOr(player - top, Vector3.back);
                Props.Spawn("dossier", transform, top, Quaternion.LookRotation(-toPlayer));
                _board = BriefingBoard.Create(transform, "paper", 0.75f);
                _board.transform.localPosition = top + Vector3.up * 0.75f;
                // Tilted back like a page held up to read, facing the player.
                _board.transform.localRotation = Quaternion.LookRotation(-toPlayer, Vector3.up) * Quaternion.Euler(20f, 0f, 0f);
                _briefingSurface = table;
                sayWhere = _script.briefing_on_table;
                Debug.Log($"{Tag} no SCREEN: briefing as a dossier on the {table?.label ?? "floor"}");
            }

            yield return SayAndHold(DirectorPanel, Director, sayWhere);
            yield return _board.Show(_briefing, 2.2f);

            int choice = -1;
            yield return DirectorPanel.Ask(Director, _briefing.accept_prompt, _script.accept_options, i => choice = i);
            while (choice < 0) yield return null;
            if (choice != 0)
            {
                _board.ShowThreat(_briefing.threat);
                yield return SayAndHold(DirectorPanel, Director, _briefing.threat);
                choice = -1;
                yield return DirectorPanel.Ask(Director, _briefing.accept_prompt, new[] { _script.accept_options[0] }, i => choice = i);
                while (choice < 0) yield return null;
            }
            _board.ShowThreat(_briefing.threat);
            _board.Stamp("MISSION ACCEPTED");
            Debug.Log($"{Tag} mission accepted: '{_briefing.mission_title}' ({_briefingSource})");
        }

        // ------------------------------------------------------------------ 4. he leaves; the room changes

        IEnumerator DirectorLeaves()
        {
            SetState("director leaves");
            yield return SayAndHold(DirectorPanel, Director, _script.accepted_line);
            DirectorPanel.Hide();
            yield return Walk(_director.transform, _directorOut, WalkSpeed * 1.2f);
            _director.SetActive(false);
        }

        IEnumerator Disturbance()
        {
            SetState("disturbance");
            yield return new WaitForSeconds(3f);
            PlayAt(StingClip, PlayerLocal() + Vector3.up * 0.2f, 0f, 0.5f);

            Vector3 player = PlayerLocal();
            var window = Room.WithLabel("WINDOW").OrderByDescending(e => e.size.x * e.size.y).FirstOrDefault();
            if (window != null) yield return ShadowAcross(window);
            else Debug.LogWarning($"{Tag} no WINDOW in the room data: skipping the shadow");

            yield return new WaitForSeconds(1.5f);
            var door = Room.WithLabel("DOOR").OrderBy(d => Flat(d.center - player).sqrMagnitude).FirstOrDefault();
            RoomEntity wall = door ?? FarthestWall(player);
            if (wall != null) yield return FootstepsBehind(wall);
            else Debug.LogWarning($"{Tag} no DOOR or WALL: skipping the footsteps");
        }

        IEnumerator ShadowAcross(RoomEntity window)
        {
            SetState("shadow at the window");
            Vector3 inward = InwardNormal(window);
            Vector3 along = Vector3.Cross(Vector3.up, inward).normalized;
            float half = Mathf.Max(0.3f, window.size.x * 0.5f);
            float baseY = window.center.y + window.size.y * 0.5f - 2.0f;   // head near the top of the glass
            Vector3 c = window.center + inward * 0.04f;
            c.y = baseY;
            var shadow = Props.Spawn("intruder_shadow", transform, c - along * half * 0.8f, Quaternion.LookRotation(-inward));
            var renderers = shadow.GetComponentsInChildren<Renderer>();
            var block = new MaterialPropertyBlock();
            int dissolveId = Shader.PropertyToID("_Dissolve");
            float dur = 3.2f;
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float u = t / dur;
                shadow.transform.localPosition = Vector3.Lerp(c - along * half * 0.8f, c + along * half * 0.8f, u);
                float d = 1f - Mathf.Clamp01(Mathf.Min(u, 1f - u) * 5f);   // dissolves in and out at the edges of the glass
                foreach (var r in renderers) { r.GetPropertyBlock(block); block.SetFloat(dissolveId, d); r.SetPropertyBlock(block); }
                yield return null;
            }
            Destroy(shadow);
            Debug.Log($"{Tag} shadow crossed the WINDOW at {Fmt(window.center)}");
        }

        IEnumerator FootstepsBehind(RoomEntity wall)
        {
            SetState("footsteps behind the " + wall.label);
            Vector3 inward = InwardNormal(wall);
            Vector3 along = Vector3.Cross(Vector3.up, inward).normalized;
            Vector3 behind = new Vector3(wall.center.x, Room.FloorY + 0.1f, wall.center.z) - inward * 1.6f;
            var src = NewSource("Footsteps", behind, 1f);
            for (int i = 0; i < 7; i++)
            {
                src.transform.localPosition = behind + along * (-1.5f + i * 0.5f);
                src.pitch = 0.92f + 0.12f * Mathf.PerlinNoise(i * 0.7f, 0.3f);
                src.PlayOneShot(FootstepClip, 0.9f);
                yield return new WaitForSeconds(0.58f);
            }
            yield return new WaitForSeconds(0.9f);
            src.transform.localPosition = behind + inward * 1.2f;
            src.pitch = 1f;
            src.PlayOneShot(ThudClip, 1f);
            Debug.Log($"{Tag} footsteps passed behind the {wall.label}, then a thud");
            Destroy(src.gameObject, 3f);
            yield return new WaitForSeconds(1.2f);
        }

        // ------------------------------------------------------------------ 5. find a weapon

        IEnumerator FindWeapon()
        {
            SetState("find a weapon");
            Vector3 player = PlayerLocal();
            var surface = WeaponSurface(player);
            Vector3 spot = surface != null
                ? new Vector3(surface.center.x, surface.TopY, surface.center.z) + Flat(player - surface.center).normalized * Mathf.Min(0.12f, surface.size.z * 0.25f)
                : player + Vector3.forward * 1.5f;
            if (surface == null) spot.y = Room.FloorY;
            var pistol = Props.Spawn("pistol", transform, spot, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), pickable: true);
            var glint = Props.Spawn("glint", pistol.transform, new Vector3(0f, 0.06f, 0f), Quaternion.identity);
            var choosable = pistol.AddComponent<Choosable>();
            choosable.PulseOnHover = pistol.transform.Find("Model");
            choosable.Chosen = () => TakeWeapon(pistol, glint);
            Debug.Log($"{Tag} weapon hidden on the {surface?.label ?? "floor"} at {Fmt(spot)}");

            yield return RadioSay(_script.warning_line);
            float since = 0f;
            bool hinted = false;
            while (!_weaponTaken)
            {
                since += Time.deltaTime;
                if (glint != null) glint.transform.localScale = Vector3.one * (0.6f + 0.6f * Mathf.Abs(Mathf.Sin(Time.time * 3f)));
                if (!hinted && since > WeaponHintAfter)
                {
                    hinted = true;
                    StartCoroutine(RadioSay($"Check the {(surface != null ? surface.label.ToLowerInvariant() : "floor")}."));
                }
                yield return null;
            }
            yield return RadioSay(_script.armed_line);
        }

        void TakeWeapon(GameObject pistol, GameObject glint)
        {
            if (_weaponTaken) return;
            _weaponTaken = true;
            if (glint != null) Destroy(glint);
            var col = pistol.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Transform hand = Core.XRRig.XRActive && RightHand != null ? RightHand : Camera.main != null ? Camera.main.transform : null;
            if (hand != null)
            {
                pistol.transform.SetParent(hand, false);
                bool xr = hand == RightHand;
                pistol.transform.localPosition = xr ? new Vector3(0f, -0.02f, 0.05f) : new Vector3(0.18f, -0.2f, 0.45f);
                pistol.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);   // placeholder lies on its side; stand it up
            }
            Debug.Log($"{Tag} weapon picked up");
        }

        RoomEntity WeaponSurface(Vector3 player)
        {
            float floor = Room.FloorY;
            var candidates = Room.Furniture
                .Where(e => e.TopY - floor > 0.35f && e.TopY - floor < 1.4f && e != _briefingSurface)
                .ToList();
            string[] preferred = { "CABINET", "TABLE", "SHELF", "DESK", "BED", "SOFA" };
            foreach (var label in preferred)
            {
                var hit = candidates.Where(e => string.Equals(e.label, label, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(e => Flat(e.center - player).sqrMagnitude).FirstOrDefault();
                if (hit != null) return hit;
            }
            return candidates.OrderByDescending(e => Flat(e.center - player).sqrMagnitude).FirstOrDefault();
        }

        // ------------------------------------------------------------------ helpers

        string AnswerFor(string id)
        {
            for (int i = 0; i < _asked.Count; i++) if (_asked[i].id == id) return _answers[i];
            return null;
        }

        IEnumerator SayAndHold(SpeechPanel panel, string speaker, string line)
        {
            if (panel == DirectorPanel && _director != null) PlacePanelBeside(panel, _director.transform);
            yield return panel.Say(speaker, line);
            yield return new WaitForSeconds(1.2f + (line?.Length ?? 0) * 0.025f);
        }

        IEnumerator RadioSay(string line)
        {
            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                RadioPanel.transform.position = cam.transform.position + fwd * 1.1f + Vector3.up * 0.25f;
                RadioPanel.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            }
            yield return SayAndHold(RadioPanel, Director + "  (radio)", line);
        }

        void PlacePanelBeside(SpeechPanel panel, Transform who)
        {
            var cam = Camera.main;
            Vector3 head = who.position + Vector3.up * 1.9f;
            Vector3 toCam = cam != null ? Vector3.ProjectOnPlane(cam.transform.position - who.position, Vector3.up).normalized : -who.forward;
            if (toCam.sqrMagnitude < 0.01f) toCam = who.forward;
            Vector3 side = Vector3.Cross(Vector3.up, toCam).normalized;   // the Director's right, seen by the player
            panel.transform.position = head - side * 0.75f + toCam * 0.15f;
            panel.transform.rotation = Quaternion.LookRotation(-toCam, Vector3.up);
        }

        IEnumerator Walk(Transform who, Vector3 to, float speed)
        {
            Vector3 from = who.localPosition;
            float dist = Flat(to - from).magnitude;
            if (dist < 0.01f) yield break;
            who.localRotation = Quaternion.LookRotation(Flat(to - from).normalized);
            float dur = dist / Mathf.Max(0.1f, speed);
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float u = t / dur;
                Vector3 p = Vector3.Lerp(from, to, u);
                p.y += Mathf.Abs(Mathf.Sin(u * dist * Mathf.PI / 0.7f)) * 0.025f;   // footfall bob
                who.localPosition = p;
                yield return null;
            }
            who.localPosition = to;
        }

        IEnumerator Face(Transform who, Vector3 target, float seconds)
        {
            Quaternion from = who.localRotation;
            Quaternion to = Quaternion.LookRotation(DirOr(target - who.localPosition, who.localRotation * Vector3.forward));
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                who.localRotation = Quaternion.Slerp(from, to, t / seconds);
                yield return null;
            }
            who.localRotation = to;
        }

        AudioSource NewSource(string name, Vector3 localPos, float spatial)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = spatial;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1f;
            src.maxDistance = 12f;
            src.dopplerLevel = 0f;
            return src;
        }

        void PlayAt(AudioClip clip, Vector3 localPos, float spatial, float volume)
        {
            var src = NewSource(clip.name, localPos, spatial);
            src.PlayOneShot(clip, volume);
            Destroy(src.gameObject, clip.length + 0.5f);
        }

        Vector3 PlayerLocal()
        {
            var cam = Camera.main;
            return cam != null ? transform.InverseTransformPoint(cam.transform.position) : Vector3.zero;
        }

        Vector3 RoomCentre()
        {
            var walls = Room.WithLabel("WALL").ToList();
            if (walls.Count >= 2)
            {
                Vector3 c = Vector3.zero;
                foreach (var w in walls) c += w.center;
                return c / walls.Count;
            }
            var floor = Room.WithLabel("FLOOR").FirstOrDefault();
            return floor != null ? floor.center : PlayerLocal();
        }

        /// <summary>
        /// Horizontal direction from a wall-mounted thing (door, window, screen) into the room. Taken
        /// from the nearest WALL's centre toward the room centre, not from the entity's rotation,
        /// because PICO Emulator 6.3.0 reports identity rotations for planes.
        /// </summary>
        Vector3 InwardNormal(RoomEntity e)
        {
            Vector3 centre = RoomCentre();
            bool isWall = string.Equals(e.label, "WALL", StringComparison.OrdinalIgnoreCase);
            var wall = isWall ? e : Room.WithLabel("WALL").OrderBy(w => DistanceToPlane(e.center, w)).FirstOrDefault();
            Vector3 dir = Flat(centre - (wall != null ? wall.center : e.center));
            if (dir.sqrMagnitude < 1e-4f) dir = Flat(PlayerLocal() - e.center);
            return dir.sqrMagnitude < 1e-4f ? Vector3.forward : dir.normalized;
        }

        float DistanceToPlane(Vector3 p, RoomEntity wall)
        {
            Vector3 centre = RoomCentre();
            Vector3 n = Flat(centre - wall.center);
            if (n.sqrMagnitude < 1e-4f) return Flat(p - wall.center).magnitude;
            n.Normalize();
            return Mathf.Abs(Vector3.Dot(p - wall.center, n)) + 0.1f * Flat(p - wall.center).magnitude;
        }

        RoomEntity FarthestWall(Vector3 player) =>
            Room.WithLabel("WALL").OrderByDescending(w => Flat(w.center - player).sqrMagnitude).FirstOrDefault();

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static Vector3 DirOr(Vector3 v, Vector3 fallback)
        {
            v = Flat(v);
            if (v.sqrMagnitude > 1e-4f) return v.normalized;
            fallback = Flat(fallback);
            return fallback.sqrMagnitude > 1e-4f ? fallback.normalized : Vector3.forward;
        }

        static string Fmt(Vector3 v) => $"({v.x:F2}, {v.y:F2}, {v.z:F2})";
    }
}

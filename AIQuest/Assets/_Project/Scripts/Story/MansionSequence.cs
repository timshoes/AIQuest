using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ri.AIQuest.Combat;
using Ri.AIQuest.Core;
using Ri.AIQuest.Room;
using Ri.AIQuest.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// SPAI 01, the mansion (story steps 26 onward). Each mansion room takes over the player's real room
    /// in turn: a door on a real wall, one view opening on another, real furniture under dust sheets,
    /// search by phone light. Everything comes from StreamingAssets/story/mansion.json and is placed by
    /// role from the room plan, so it fits any mapped room.
    ///
    ///   26 front door: headlights on a tall door in a real wall; touch the handle
    ///   27 study: moonlit garden window, the letter (the order) and a stopped clock at 7:00
    ///   28 gallery: four guards, then the crooked painting (MansionSequence.Rooms.cs)
    ///   29 basement: a plan of the player's home and the safe (MansionSequence.Rooms.cs, SafeDial.cs)
    ///   30 SPAI, the choice, home and the title (MansionSequence.Spai.cs)
    ///
    /// Sizes and timings are starting values [UNVERIFIED].
    /// </summary>
    public partial class MansionSequence : MonoBehaviour
    {
        const string Tag = "[Mansion]";

        [Header("Scene wiring (set by AIQuest > Setup All)")]
        public RoomBootstrap Rooms;
        public Placeholders Props;
        public WallBreacher Breacher;
        public MansionViews Views;
        public Material SheetMaterial;      // URP Lit, dust sheets (tinted)
        public Material GlowMaterial;       // URP Unlit (Glint): light under the door, SPAI's core
        public Material HaloMaterial;       // Ri/SoftParticle additive: SPAI's halo
        public Gun Gun;
        public Transform RightHand;
        public InfiltrationDirector Guards; // the same people as the home attack
        public PlayerHealth Player;
        public SpeechPanel Panel;           // SPAI's words

        [Header("Story data (swappable)")]
        public string DataFile = "mansion.json";
        public string Contact = "UNLISTED";
        public string Header = "KURODA RESIDENCE";

        [Header("Phone light")]
        public float LightAngle = 35f;
        public float LightRange = 6f;
        public float LitSeconds = 1f;       // a clue counts as found after being lit this long

        [Header("Sounds (empty = synthesised placeholder)")]
        public AudioClip FootstepClip, DoorClip, RattleClip, EngineIdleClip, PhotoClip;

        public bool Running { get; private set; }
        public string State { get; private set; } = "idle";

        IRoomProvider _provider;
        RoomModel Room => _provider?.Room;
        PhoneProp _phone;
        MansionData _data;
        string _startAt = "front_door";
        Light _torch;
        float _sinceProgress;
        int _hintsSent;
        int _hintsUsed;
        float _startedAt;
        RoomEntity _lastDoorWall;
        readonly List<GameObject> _pieces = new List<GameObject>();       // this room's pieces, cleared on each change
        readonly List<GameObject> _sheets = new List<GameObject>();       // dust sheets, kept until the end
        readonly List<(Vector3 p, float half, RoomEntity wall)> _taken = new List<(Vector3, float, RoomEntity)>();
        Door _exit;
        (Vector3 centre, Vector3 inward)? _view;                          // this room's view opening, if it has one
        int _galleryKnockdowns;
        Transform _safe;
        Vector3 _safeInward;

        // Saved scene lighting, restored at the end.
        Color _oldAmbient;
        AmbientMode _oldAmbientMode;
        Light _sun;
        float _oldSunIntensity;
        Color _oldSunColour;
        bool _lightingSaved;

        class Door
        {
            public GameObject Root;
            public Transform Handle;
            public bool Unlocked;
            public bool Opened;
            public RoomEntity Wall;
            public Vector3 Base, Inward;
        }

        void Awake()
        {
            if (Rooms != null) Rooms.ProviderChosen += p => _provider = p;
        }

        /// <summary>Starts the mansion. The screen may already be black (the drive fades out into it).</summary>
        public void Begin(PhoneProp phone, string startAt = "front_door")
        {
            if (Running) return;
            Running = true;
            _phone = phone;
            _startAt = string.IsNullOrEmpty(startAt) ? "front_door" : startAt;
            StartCoroutine(Run());
        }

        void SetState(string s)
        {
            State = s;
            Debug.Log($"{Tag} state -> {s}");
        }

        IEnumerator Run()
        {
            if (FootstepClip == null) FootstepClip = ProceduralSfx.Footstep(3);
            if (DoorClip == null) DoorClip = ProceduralSfx.Clunk();
            if (RattleClip == null) RattleClip = ProceduralSfx.Knock();
            if (EngineIdleClip == null) EngineIdleClip = ProceduralSfx.EngineIdle();
            if (PhotoClip == null) PhotoClip = ProceduralSfx.FobClick();
            while (Room == null) yield return null;

            yield return MansionData.Load(DataFile, d => _data = d);
            if (_data == null) { SetState("stopped: no mansion data"); Running = false; yield break; }

            _startedAt = Time.time;
            DimLights();
            BuildTorch();
            BuildSheets();
            EnsurePhone();
            _phone.Show(Contact, Header, "");

            var order = new[] { "front_door", "study", "gallery", "basement" };
            int from = System.Array.IndexOf(order, _startAt);
            if (from < 0) from = 0;
            var black = ScreenFx.Instance;
            if (from > 0 && black != null) yield return black.Fade(0f, 1f, 0.4f);   // Editor skip into a later room
            for (int i = from; i < order.Length; i++)
            {
                var room = _data.Room(order[i]);
                if (room == null) { Debug.LogWarning($"{Tag} no data for room '{order[i]}': skipped"); continue; }
                switch (room.id)
                {
                    case "front_door": yield return FrontDoor(room); break;
                    case "study": yield return Study(room); break;
                    case "gallery": yield return Gallery(room); break;
                    case "basement":
                        yield return Basement(room);
                        yield return Spai();
                        yield break;
                    default: Debug.LogWarning($"{Tag} unknown room '{room.id}': skipped"); continue;
                }
                yield return ChangeRoom(i + 1 < order.Length ? order[i + 1] : "the end");
            }
        }

        // ------------------------------------------------------------------ 26. the front door

        IEnumerator FrontDoor(MansionRoom room)
        {
            SetState("front door");
            Vector3 player = PlayerLocal();
            var piece = room.Piece("door");
            // The front door goes on the real door when there is one (role "entrance"), else on a clear stretch.
            _exit = PlaceDoor(piece, player, preferEntrance: true);

            // Headlights from behind the player, onto the door, then off.
            var lights = new List<Light>();
            Vector3 toDoor = RoomGeometry.DirOr(_exit.Base - player, Vector3.forward);
            foreach (float side in new[] { -0.7f, 0.7f })
            {
                var go = new GameObject("Headlight");
                go.transform.SetParent(transform, false);
                Vector3 from = new Vector3(player.x, Room.FloorY + 0.7f, player.z) - toDoor * 1.5f + RoomGeometry.Along(toDoor) * side;
                go.transform.localPosition = from;
                go.transform.localRotation = Quaternion.LookRotation((_exit.Base + Vector3.up * 1.1f) - from);
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.spotAngle = 40f;
                l.innerSpotAngle = 20f;
                l.range = 12f;
                l.intensity = 3f;
                l.color = new Color(1f, 0.93f, 0.8f);
                l.shadows = LightShadows.None;
                lights.Add(l);
                _pieces.Add(go);
            }
            var engine = NewSource("Car Engine", new Vector3(player.x, Room.FloorY + 0.5f, player.z) - toDoor * 2f, 0.9f);
            engine.clip = EngineIdleClip;
            engine.loop = true;
            engine.volume = 0.5f;
            engine.Play();

            var fx = ScreenFx.Instance;
            if (fx != null) yield return fx.Fade(1f, 0f, 1.5f);
            if (room.hints.Length > 0) _phone.AddMessage(Contact, room.hints[0]);
            yield return new WaitForSeconds(3f);
            // Engine off, headlights fade: only the phone light now.
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                foreach (var l in lights) l.intensity = Mathf.Lerp(3f, 0f, t / 1.5f);
                engine.volume = Mathf.Lerp(0.5f, 0f, t / 1.5f);
                yield return null;
            }
            engine.Stop();
            _phone.AddMessage(Contact, "Use your phone's light. Stay quiet.");
            Unlock(_exit);
            yield return WaitForExit(room);
        }

        // ------------------------------------------------------------------ 27. the study

        IEnumerator Study(MansionRoom room)
        {
            SetState("study");
            Vector3 player = PlayerLocal();
            _exit = PlaceDoor(room.Piece("door"), player, preferEntrance: false);
            OpenView(room, player, _exit.Wall);

            var clues = new List<(string name, Transform t, float lit)>();
            var clockPiece = room.Piece("clock");
            if (clockPiece != null)
            {
                var clock = PlaceClock(clockPiece, player);
                if (clock != null) clues.Add(("clock", clock, 0f));
            }
            var letterPiece = room.Piece("letter");
            if (letterPiece != null)
            {
                var letter = PlaceLetter(room.letter, player, out var text);
                if (letter != null) { clues.Add(("letter", letter, 0f)); _letterText = text; }
            }
            StartCoroutine(GuardsPassing(_exit, room));

            var fx = ScreenFx.Instance;
            if (fx != null) yield return fx.Fade(1f, 0f, 1f);

            // Search: each clue counts once it has been lit for a second. The door opens when all are found.
            ResetHints();
            var found = new HashSet<string>();
            while (found.Count < clues.Count)
            {
                for (int i = 0; i < clues.Count; i++)
                {
                    var c = clues[i];
                    if (c.t == null || found.Contains(c.name)) continue;
                    float lit = Lit(c.t.position);
                    if (c.name == "letter" && _letterText != null) _letterText.color = new Color(0.1f, 0.08f, 0.06f, Mathf.Clamp01(lit * 1.6f));
                    c.lit = lit > 0f ? c.lit + Time.deltaTime : 0f;
                    clues[i] = c;
                    if (c.lit >= LitSeconds)
                    {
                        found.Add(c.name);
                        Found(c.name);
                    }
                }
                Hints(room);
                yield return null;
            }
            _phone.AddMessage(Contact, "Good. The gallery is next. Through that door.");
            Unlock(_exit);
            yield return WaitForExit(room);
        }

        Text _letterText;

        IEnumerator GuardsPassing(Door door, MansionRoom room)
        {
            // Footsteps outside the study door and a light under it, about every 12 s.
            var steps = NewSource("Footsteps Outside", door.Base - door.Inward * 0.8f + Vector3.up * 0.2f, 1f);
            var glow = Box("Light Under Door", door.Base + door.Inward * 0.01f + Vector3.up * 0.01f, Quaternion.LookRotation(door.Inward), new Vector3(0.9f, 0.01f, 0.01f), GlowMaterial);
            _pieces.Add(steps.gameObject);
            var r = glow.GetComponent<MeshRenderer>();
            r.enabled = false;
            while (State == "study" && !door.Opened)
            {
                yield return new WaitForSeconds(12f);
                if (State != "study" || door.Opened) break;
                Debug.Log($"{Tag} a guard passes outside the study door");
                r.enabled = true;
                for (int i = 0; i < 6; i++)
                {
                    steps.PlayOneShot(FootstepClip, 0.6f);
                    glow.transform.localScale = new Vector3(0.9f * (0.4f + 0.6f * Mathf.Sin(i / 5f * Mathf.PI)), 0.01f, 0.01f);
                    yield return new WaitForSeconds(0.55f);
                }
                r.enabled = false;
            }
        }

        // ------------------------------------------------------------------ pieces

        Door PlaceDoor(MansionPiece piece, Vector3 player, bool preferEntrance)
        {
            float w = piece != null ? piece.Width(1.0f) : 1.0f, h = piece != null ? piece.Height(2.1f) : 2.1f;
            var d = new Door();
            var real = RoomPlan.Current != null ? RoomPlan.Current.Entrance() : Room.WithLabel("DOOR").FirstOrDefault();
            if (preferEntrance && real != null)
            {
                d.Wall = RoomGeometry.HostWall(Room, real, player);
                d.Inward = RoomGeometry.InwardNormal(Room, real, player);
                d.Base = new Vector3(real.center.x, Room.FloorY, real.center.z) + d.Inward * 0.01f;
                Debug.Log($"{Tag} front door on the real {real.label} {real.id} (role: entrance)");
            }
            else if (FindWallSpot(w, true, 0f, player, _lastDoorWall, out var spot, "door"))
            {
                d.Wall = spot.wall; d.Inward = spot.n; d.Base = spot.p + spot.n * 0.01f;
            }
            else
            {
                // Nothing fits: stand it in front of the player, facing them.
                InFront(player, out d.Base, out d.Inward);
                Debug.LogWarning($"{Tag} no wall with a clear {w:F1} m stretch for the door: standing it 1.5 m from the player");
            }
            d.Root = Props.Spawn("mansion_door", transform, d.Base, Quaternion.LookRotation(d.Inward));
            d.Root.transform.localScale = new Vector3(w / 1.0f, h / 2.1f, 1f);
            d.Handle = d.Root.transform.Find("Model/Handle");
            _pieces.Add(d.Root);
            _taken.Add((d.Base, w * 0.5f + 0.15f, d.Wall));
            if (d.Wall != null) _lastDoorWall = d.Wall;
            return d;
        }

        /// <summary>No wall fits: a spot on the floor 1.5 m in front of the player, facing them.</summary>
        void InFront(Vector3 player, out Vector3 at, out Vector3 inward)
        {
            var cam = Camera.main;
            Vector3 look = cam != null ? transform.InverseTransformDirection(cam.transform.forward) : Vector3.forward;
            inward = -RoomGeometry.DirOr(RoomGeometry.Flat(look), Vector3.forward);
            at = new Vector3(player.x, Room.FloorY, player.z) - inward * 1.5f;
        }

        void Unlock(Door d)
        {
            d.Unlocked = true;
            if (d.Handle != null)
            {
                var col = d.Handle.gameObject.AddComponent<SphereCollider>();
                col.radius = 1.2f;   // the handle is 7 cm: a generous click target
                var c = d.Handle.gameObject.AddComponent<Choosable>();
                c.PulseOnHover = d.Handle;
                c.Chosen = () => d.Opened = true;
            }
            Debug.Log($"{Tag} door unlocked");
        }

        IEnumerator WaitForExit(MansionRoom room)
        {
            // The room's clues are done, so its hints no longer apply: only nudge toward the handle.
            float waited = 0f;
            int nudges = 0;
            while (!_exit.Opened)
            {
                var grab = GrabInput.Instance;
                if (XRRig.XRActive && grab != null && _exit.Handle != null)
                    for (int i = 0; i < 2; i++)
                        if (Vector3.Distance(grab.Anchor((Hand)i).position, _exit.Handle.position) < 0.08f) _exit.Opened = true;
                waited += Time.deltaTime;
                if (nudges < 2 && waited > (nudges == 0 ? _data.hints.first_seconds : _data.hints.second_seconds))
                {
                    nudges++;
                    _hintsUsed++;
                    _phone.AddMessage(Contact, "The door. Touch the handle.");
                    Debug.Log($"{Tag} hint: {room.id} door handle");
                }
                yield return null;
            }
            Debug.Log($"{Tag} door opened");
        }

        /// <summary>Fade to black fast (nobody walks into the wall), clear this room's pieces, wait.</summary>
        IEnumerator ChangeRoom(string to)
        {
            var src = NewSource("Door", _exit.Base + Vector3.up * 1f, 1f);
            src.PlayOneShot(DoorClip, 0.8f);
            Destroy(src.gameObject, 2f);
            var fx = ScreenFx.Instance;
            if (fx != null) yield return fx.Fade(0f, 1f, 0.45f);
            foreach (var p in _pieces) if (p != null) Destroy(p);
            _pieces.Clear();
            _taken.Clear();
            _letterText = null;
            _view = null;
            if (Breacher != null) Breacher.ClearAll();
            if (Views != null) Views.ClearAll();
            if (Guards != null) Guards.ClearBodies();
            Debug.Log($"{Tag} into {to}");
            yield return new WaitForSeconds(0.8f);
        }

        /// <summary>One view opening on a wall other than the door's (brief: never more than two openings).</summary>
        void OpenView(MansionRoom room, Vector3 player, RoomEntity doorWall)
        {
            if (string.IsNullOrEmpty(room.view) || room.view == "none" || Breacher == null || Views == null) return;
            float w, h, sill;
            switch (room.view)
            {
                case "garden_window": w = 1.2f; h = 2.2f; sill = 0.25f; break;
                case "painting_hall": w = 2.4f; h = 2.3f; sill = 0f; break;
                default: w = 1.2f; h = 2.1f; sill = 0f; break;
            }
            // Widest clear stretch on another wall; narrower if need be; never the door's wall unless it is the only one.
            RoomEntity wall = null;
            Vector3 p = Vector3.zero, n = Vector3.forward;
            foreach (float width in new[] { w, w * 0.75f, Mathf.Max(0.9f, w * 0.5f) })
            {
                if (!FindWallSpot(width, false, sill, player, doorWall, out var spot, "view", strictAvoid: true)) continue;
                wall = spot.wall; p = spot.p; n = spot.n; w = width;
                break;
            }
            if (wall == null)
            {
                Debug.LogWarning($"{Tag} {room.id}: only the door's wall is usable, so no view (brief 3.3: keep the door, drop the view)");
                return;
            }
            Vector3 c = p + Vector3.up * (sill + h * 0.5f);
            Breacher.Open("glass", c, n, w, h, 1.2f);
            _pieces.Add(Views.Build(room.view, c, n, w, h, Room.FloorY));
            _taken.Add((p, w * 0.5f + 0.1f, wall));
            _view = (c, n);
            Debug.Log($"{Tag} {room.id}: view '{room.view}' on {wall.id}{(wall.standIn ? " [stand-in]" : "")}, {w:F1} x {h:F1} m");
        }

        Transform PlaceClock(MansionPiece piece, Vector3 player)
        {
            float size = piece.Width(0.35f), centre = piece.centre_height > 0f ? piece.centre_height : 1.6f;
            Vector3 p, n;
            if (FindWallSpot(size, false, centre - size * 0.5f, player, null, out var spot, "clock")) { p = spot.p; n = spot.n; }
            else if (_exit != null && _exit.Wall != null)
            {
                // Beside the door on the same wall (brief: failing a clear stretch).
                n = _exit.Inward;
                p = _exit.Base + RoomGeometry.Along(n) * 0.95f;
                Debug.Log($"{Tag} clock: no clear stretch, hung beside the door");
            }
            else return null;
            var go = Props.Spawn("wall_clock", transform, p + Vector3.up * centre + n * 0.01f, Quaternion.LookRotation(n));
            go.transform.localScale = Vector3.one * (size / 0.35f);
            // The face looks along +Z at the viewer, so clockwise is a positive turn about Z.
            // Stopped at the hour on the data ("7:00").
            int hour = 7, minute = 0;
            if (!string.IsNullOrEmpty(piece.shows))
            {
                var parts = piece.shows.Split(':');
                int.TryParse(parts[0], out hour);
                if (parts.Length > 1) int.TryParse(parts[1], out minute);
            }
            var hh = go.transform.Find("Model/HourHand");
            var mh = go.transform.Find("Model/MinuteHand");
            if (hh != null) hh.localRotation = Quaternion.Euler(0f, 0f, (hour % 12) * 30f + minute * 0.5f);
            if (mh != null) mh.localRotation = Quaternion.Euler(0f, 0f, minute * 6f);
            _pieces.Add(go);
            return go.transform;
        }

        Transform PlaceLetter(string text, Vector3 player, out Text label)
        {
            label = null;
            var surface = RoomPlan.Current != null ? RoomPlan.Current.MainSurface(player) : null;
            Vector3 spot = surface != null ? new Vector3(surface.center.x, surface.TopY + 0.002f, surface.center.z)
                                           : new Vector3(player.x, Room.FloorY + 0.002f, player.z) + Vector3.forward * 0.8f;
            Quaternion rot = Quaternion.LookRotation(RoomGeometry.DirOr(spot - player, Vector3.forward));
            var go = Props.Spawn("letter", transform, spot, rot);
            _pieces.Add(go);
            Debug.Log($"{Tag} letter on the {(surface != null ? surface.label + (surface.standIn ? " [stand-in]" : "") : "floor (no surface)")} (role: main surface)");

            // The words, readable only in the phone light.
            var canvasGo = new GameObject("Letter Text", typeof(RectTransform));
            canvasGo.transform.SetParent(go.transform, false);
            canvasGo.transform.localPosition = new Vector3(0f, 0.004f, 0f);
            canvasGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasGo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;
            var rt = (RectTransform)canvasGo.transform;
            rt.sizeDelta = new Vector2(1300f, 1900f);
            rt.localScale = Vector3.one * 0.0001f;
            var tgo = new GameObject("Text", typeof(RectTransform));
            tgo.transform.SetParent(canvasGo.transform, false);
            ((RectTransform)tgo.transform).sizeDelta = new Vector2(1150f, 1750f);
            label = tgo.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 84;
            label.fontStyle = FontStyle.Italic;
            label.alignment = TextAnchor.UpperLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = string.IsNullOrEmpty(text) ? "" : text;
            label.color = new Color(0.1f, 0.08f, 0.06f, 0f);
            return go.transform;
        }

        struct WallSpot { public RoomEntity wall; public Vector3 p, n; }

        /// <summary>
        /// A spot on a wall for something <paramref name="width"/> wide: inside the wall's ends, clear of
        /// real doors and windows and of pieces already placed; with open floor in front when
        /// <paramref name="needFloor"/>, else with no furniture in front reaching above <paramref name="bottom"/>.
        /// Prefers walls other than <paramref name="avoid"/> and walls farther from the player.
        /// </summary>
        bool FindWallSpot(float width, bool needFloor, float bottom, Vector3 player, RoomEntity avoid, out WallSpot best, string what, bool strictAvoid = false)
        {
            best = default;
            float bestScore = float.MaxValue;
            var fixtures = Room.WithLabel("DOOR").Concat(Room.WithLabel("WINDOW")).ToList();
            foreach (var wall in Room.WithLabel("WALL"))
            {
                bool avoided = avoid != null && wall == avoid;
                if (avoided && strictAvoid) continue;
                Vector3 n = RoomGeometry.InwardNormal(Room, wall, player);
                Vector3 along = RoomGeometry.Along(n);
                float half = RoomGeometry.HalfWidth(wall) - width * 0.5f - 0.05f;
                if (half < 0f) continue;
                for (float s = -half; s <= half + 1e-3f; s += 0.15f)
                {
                    Vector3 p = new Vector3(wall.center.x, Room.FloorY, wall.center.z) + along * s;
                    if (fixtures.Any(f => RoomGeometry.Flat(f.center - p).magnitude < width * 0.5f + RoomGeometry.HalfWidth(f) + 0.1f &&
                                          Mathf.Abs(Vector3.Dot(RoomGeometry.Flat(f.center - p), n)) < 0.3f)) continue;
                    if (_taken.Any(t => (t.wall == null || t.wall == wall) && RoomGeometry.Flat(t.p - p).magnitude < width * 0.5f + t.half)) continue;
                    if (needFloor)
                    {
                        if (!RoomGeometry.FloorClear(Room, p + n * 0.55f, Mathf.Max(0.4f, width * 0.4f))) continue;
                    }
                    else if (Room.Furniture.Any(f => f.TopY - Room.FloorY > bottom - 0.05f && !RoomGeometry.FloorClear(RoomOnly(f), p + n * 0.3f, width * 0.5f))) continue;
                    float score = -RoomGeometry.Flat(p - player).magnitude + Mathf.Abs(s) * 0.3f + (avoided ? 100f : 0f) + (wall.standIn ? 2f : 0f);
                    if (score < bestScore) { bestScore = score; best = new WallSpot { wall = wall, p = p, n = n }; }
                }
            }
            if (bestScore < float.MaxValue)
                Debug.Log($"{Tag} {what}: {best.wall.id}{(best.wall.standIn ? " [stand-in]" : "")}{(best.wall == avoid ? " (same wall as the last door: no other fits)" : "")}");
            return bestScore < float.MaxValue;
        }

        /// <summary>A room holding only one piece of furniture, for a per-piece clearance test.</summary>
        static RoomModel RoomOnly(RoomEntity f)
        {
            var m = new RoomModel();
            m.entities.Add(f);
            return m;
        }

        GameObject Box(string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            _pieces.Add(go);
            return go;
        }

        // ------------------------------------------------------------------ clues and hints

        void Found(string name)
        {
            Debug.Log($"{Tag} clue found: {name}");
            _phone.AddMessage("Photo", $"[ photo: the {name} ]");   // never the number as text: working it out is the puzzle
            if (_phone != null && PhotoClip != null)
            {
                var src = NewSource("Photo", PlayerLocal(), 0f);
                src.PlayOneShot(PhotoClip, 0.6f);
                Destroy(src.gameObject, 1f);
            }
            _sinceProgress = 0f;
        }

        void ResetHints() { _sinceProgress = 0f; _hintsSent = 0; }

        void Hints(MansionRoom room)
        {
            _sinceProgress += Time.deltaTime;
            if (room.hints == null || _hintsSent >= room.hints.Length || _hintsSent >= 2) return;
            float due = _hintsSent == 0 ? _data.hints.first_seconds : _data.hints.second_seconds;
            if (_sinceProgress < due) return;
            _phone.AddMessage(Contact, room.hints[_hintsSent]);
            Debug.Log($"{Tag} hint {_hintsSent + 1} sent in {room.id}: {room.hints[_hintsSent]}");
            _hintsSent++;
            _hintsUsed++;
        }

        // ------------------------------------------------------------------ phone light

        void BuildTorch()
        {
            if (_torch != null) return;
            var go = new GameObject("Phone Light");
            go.transform.SetParent(transform, false);
            _torch = go.AddComponent<Light>();
            _torch.type = LightType.Spot;
            _torch.spotAngle = LightAngle;
            _torch.innerSpotAngle = LightAngle * 0.5f;
            _torch.range = LightRange;
            _torch.intensity = 2.5f;
            _torch.color = new Color(1f, 0.97f, 0.9f);
            _torch.shadows = LightShadows.None;
        }

        void LateUpdate()
        {
            if (_torch == null) return;
            // Headset with the phone in hand: from the phone's back. Controllers alone: the left controller.
            // Editor: from just below the eyes, where the camera looks.
            var cam = Camera.main;
            if (XRRig.XRActive && _phone != null && _phone.Held)
            {
                _torch.transform.position = _phone.transform.position;
                _torch.transform.rotation = Quaternion.LookRotation(-_phone.transform.up, _phone.transform.forward);
            }
            else if (XRRig.XRActive && GrabInput.Instance != null)
            {
                var a = GrabInput.Instance.Anchor(Hand.Left);
                _torch.transform.SetPositionAndRotation(a.position, a.rotation);
            }
            else if (cam != null)
            {
                _torch.transform.SetPositionAndRotation(cam.transform.position - cam.transform.up * 0.12f, cam.transform.rotation);
            }
        }

        /// <summary>0 when outside the light, up to 1 in its centre.</summary>
        float Lit(Vector3 world)
        {
            if (_torch == null) return 0f;
            Vector3 to = world - _torch.transform.position;
            float dist = to.magnitude;
            if (dist > LightRange * 0.8f) return 0f;
            float angle = Vector3.Angle(_torch.transform.forward, to);
            float half = LightAngle * 0.5f;
            return angle < half ? 1f - angle / half * 0.7f : 0f;
        }

        // ------------------------------------------------------------------ dust sheets and darkness

        /// <summary>
        /// A sheet over every real piece of furniture. The main surface and the seat get only a skirt, so
        /// real cups and other things on top stay visible. Stand-ins are left alone.
        /// </summary>
        void BuildSheets()
        {
            foreach (var s in _sheets) if (s != null) Destroy(s);
            _sheets.Clear();
            if (SheetMaterial == null) return;
            Vector3 player = PlayerLocal();
            var plan = RoomPlan.Current;
            var surface = plan != null ? plan.MainSurface(player) : null;
            var seat = plan != null ? plan.Seat(player) : null;
            var block = new MaterialPropertyBlock();
            int skirts = 0, full = 0;
            foreach (var f in Room.Furniture.Where(e => !e.standIn).ToList())
            {
                var root = new GameObject($"Dust Sheet ({f.label} {f.id})").transform;
                root.SetParent(transform, false);
                root.localPosition = new Vector3(f.center.x, f.BottomY, f.center.z);
                root.localRotation = f.rotation;
                Vector3 s = f.size + new Vector3(0.03f, 0.015f, 0.03f);
                bool skirt = f == surface || f == seat;
                if (skirt)
                {
                    float h = f.size.y - 0.04f;
                    SheetPart(root, new Vector3(0f, h * 0.5f, s.z * 0.5f), new Vector3(s.x, h, 0.01f), block);
                    SheetPart(root, new Vector3(0f, h * 0.5f, -s.z * 0.5f), new Vector3(s.x, h, 0.01f), block);
                    SheetPart(root, new Vector3(s.x * 0.5f, h * 0.5f, 0f), new Vector3(0.01f, h, s.z), block);
                    SheetPart(root, new Vector3(-s.x * 0.5f, h * 0.5f, 0f), new Vector3(0.01f, h, s.z), block);
                    skirts++;
                }
                else
                {
                    SheetPart(root, new Vector3(0f, s.y * 0.5f, 0f), s, block);
                    SheetPart(root, new Vector3(0f, 0.06f, 0f), new Vector3(s.x + 0.06f, 0.12f, s.z + 0.06f), block);   // a little flare at the floor
                    full++;
                }
                _sheets.Add(root.gameObject);
            }
            Debug.Log($"{Tag} dust sheets: {full} covered, {skirts} skirted (main surface and seat keep their tops)");
        }

        void SheetPart(Transform root, Vector3 pos, Vector3 scale, MaterialPropertyBlock block)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Sheet";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = SheetMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.GetPropertyBlock(block);
            block.SetColor("_BaseColor", new Color(0.78f, 0.77f, 0.73f));
            r.SetPropertyBlock(block);
        }

        /// <summary>Night: the virtual world goes dark blue; the phone light does the rest. (Passthrough is not changed.)</summary>
        void DimLights()
        {
            if (_lightingSaved) return;
            _oldAmbient = RenderSettings.ambientLight;
            _oldAmbientMode = RenderSettings.ambientMode;
            _sun = RenderSettings.sun != null ? RenderSettings.sun
                 : FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
            if (_sun != null) { _oldSunIntensity = _sun.intensity; _oldSunColour = _sun.color; _sun.intensity = 0.12f; _sun.color = new Color(0.55f, 0.62f, 0.9f); }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.05f, 0.06f, 0.1f);
            _lightingSaved = true;
        }

        /// <summary>Back to normal light; sheets, views and pieces gone. (Used by the ending, and by Editor skips.)</summary>
        public void Restore()
        {
            StopAllCoroutines();
            CleanUp();
            Running = false;
        }

        /// <summary>Everything the mansion added goes away and the scene's light comes back. Safe to call from the running story.</summary>
        void CleanUp()
        {
            foreach (var p in _pieces) if (p != null) Destroy(p);
            foreach (var s in _sheets) if (s != null) Destroy(s);
            _pieces.Clear(); _sheets.Clear(); _taken.Clear();
            _view = null;
            if (Views != null) Views.ClearAll();
            if (Guards != null) Guards.ClearBodies();
            if (_torch != null) Destroy(_torch.gameObject);
            if (_lightingSaved)
            {
                RenderSettings.ambientLight = _oldAmbient;
                RenderSettings.ambientMode = _oldAmbientMode;
                if (_sun != null) { _sun.intensity = _oldSunIntensity; _sun.color = _oldSunColour; }
                _lightingSaved = false;
            }
        }

        // ------------------------------------------------------------------ helpers

        void EnsurePhone()
        {
            if (_phone != null) { _phone.Blocked = null; return; }
            Vector3 player = PlayerLocal();
            var table = RoomPlan.Current != null ? RoomPlan.Current.MainSurface(player) : null;
            Vector3 spot = table != null ? new Vector3(table.center.x, table.TopY, table.center.z) : new Vector3(player.x, Room.FloorY, player.z) + Vector3.forward;
            Quaternion rot = Quaternion.LookRotation(RoomGeometry.DirOr(spot - player, Vector3.forward));
            var go = Props.Spawn("phone", transform, spot, rot);
            _phone = go.AddComponent<PhoneProp>();
            _phone.RingClip = ProceduralSfx.PhoneRing();
            _phone.MessageClip = ProceduralSfx.MessageTone();
            _phone.Init(transform, spot, rot);
            Debug.Log($"{Tag} new phone on the {table?.label ?? "floor"} (Editor skip)");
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
            src.maxDistance = 15f;
            src.dopplerLevel = 0f;
            return src;
        }

        Vector3 PlayerLocal()
        {
            var cam = Camera.main;
            return cam != null ? transform.InverseTransformPoint(cam.transform.position) : Vector3.zero;
        }
    }
}

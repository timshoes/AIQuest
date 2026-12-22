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
        public Material BrassMaterial;      // the name plate
        public NightVeil Night;             // dims the real room in the headset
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
        public AudioClip FootstepClip, DoorClip, EngineIdleClip, PhotoClip, CreakClip, RustleClip, TickClip, SafeKnockClip;

        public bool Running { get; private set; }
        public string State { get; private set; } = "idle";

        IRoomProvider _provider;
        RoomModel Room => _provider?.Room;
        PhoneProp _phone;
        MansionData _data;
        string _startAt = "front_door";
        Light _torch;
        StuckHelp _stuck;
        int _helpedBefore;
        float _startedAt;
        readonly HashSet<string> _been = new HashSet<string>();           // rooms the player has been in
        readonly HashSet<string> _found = new HashSet<string>();          // clues lit so far, kept between rooms
        RoomEntity _lastDoorWall;
        readonly List<GameObject> _pieces = new List<GameObject>();       // this room's pieces, cleared on each change
        readonly List<GameObject> _sheets = new List<GameObject>();       // dust sheets, kept until the end
        readonly WallPicker _walls = new WallPicker();
        List<(Vector3 p, float half, RoomEntity wall)> _taken => _walls.Taken;
        readonly List<Door> _doors = new List<Door>();                    // this room's doors
        Door _exit;                                                       // the way on
        Door _opened;                                                     // the one the player opened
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
            public Transform Leaf, Handle;
            public string To;                 // the room behind it
            public GlowStrip Strip;           // light under it
            public GameObject Shine;          // the handle catching the light
            public float Width, Height;
            public bool Armed;                // opens to a touch only after the hands have been away from it
            public bool Unlocked;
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
            if (CreakClip == null) CreakClip = ProceduralSfx.Creak();
            if (RustleClip == null) RustleClip = ProceduralSfx.PaperSlide();
            if (TickClip == null) TickClip = ProceduralSfx.FobClick();
            if (SafeKnockClip == null) SafeKnockClip = ProceduralSfx.SafeKnock();
            if (EngineIdleClip == null) EngineIdleClip = ProceduralSfx.EngineIdle();
            if (PhotoClip == null) PhotoClip = ProceduralSfx.FobClick();
            while (Room == null) yield return null;

            yield return MansionData.Load(DataFile, d => _data = d);
            if (_data == null) { SetState("stopped: no mansion data"); Running = false; yield break; }

            _startedAt = Time.time;
            _helpedBefore = StuckHelp.Given;
            _stuck = StuckHelp.On(this);
            DimLights();
            BuildTorch();
            BuildSheets();
            EnsurePhone();
            _phone.Show(Contact, Header, "");
            _phone.AddLight(_startAt != "front_door");

            var black = ScreenFx.Instance;
            if (_startAt != "front_door" && black != null) yield return black.Fade(0f, 1f, 0.4f);   // Editor skip into a later room
            string at = _startAt;
            while (true)
            {
                var room = _data.Room(at);
                if (room == null) { Debug.LogError($"{Tag} no data for room '{at}': stopped"); yield break; }
                switch (room.id)
                {
                    case "front_door": yield return FrontDoor(room); break;
                    case "study": yield return Study(room); break;
                    case "gallery": yield return Gallery(room); break;
                    case "basement":
                        yield return Basement(room);
                        yield return Spai();
                        yield break;
                    default: Debug.LogError($"{Tag} unknown room '{room.id}': stopped"); yield break;
                }
                if (room.id == TurnAroundFrom && _opened.To == TurnAroundTo) yield return ThroughTheDoor(_opened);
                else yield return ChangeRoom(_opened.To);
                at = _opened.To;
                _opened = null;
            }
        }

        // The turn-around door is on this one door only until Tim has tried it (freer-story.md, section 2).
        const string TurnAroundFrom = "front_door", TurnAroundTo = "study";

        static readonly string[] Order = { "front_door", "study", "gallery", "basement" };
        static string After(string room) => Order[Mathf.Min(System.Array.IndexOf(Order, room) + 1, Order.Length - 1)];

        // ------------------------------------------------------------------ 26. the front door

        IEnumerator FrontDoor(MansionRoom room)
        {
            SetState("front door");
            Vector3 player = PlayerLocal();
            var piece = room.Piece("door");
            // The front door goes on the real door when there is one (role "entrance"), else on a clear stretch.
            _exit = PlaceDoor(piece, player, preferEntrance: true, After(room.id));
            NamePlate(_exit);
            var window = UpstairsWindow(_exit);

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
            bool back = !_been.Add(room.id);     // came back out of the house: the car is long dark
            if (back) foreach (var l in lights) l.enabled = false;
            else engine.Play();

            var fx = ScreenFx.Instance;
            if (fx != null) yield return fx.Fade(1f, 0f, 1.5f);
            if (!back) yield return new WaitForSeconds(3f);
            // Engine off, headlights fade: only the phone light now.
            for (float t = 0f; t < 1.5f && !back; t += Time.deltaTime)
            {
                foreach (var l in lights) l.intensity = Mathf.Lerp(3f, 0f, t / 1.5f);
                engine.volume = Mathf.Lerp(0.5f, 0f, t / 1.5f);
                yield return null;
            }
            engine.Stop();
            // The house is dark, except for one torch crossing a window upstairs. Someone is in there.
            if (window != null) StartCoroutine(TorchCrosses(window));
            _phone.GlowLight();
            Unlock(_exit);
            _stuck.Notice(window != null ? window.transform : null);
            _stuck.Watch(() => _phone != null && !_phone.LightOn ? (_phone.transform, PhotoClip) : (_exit.Handle, CreakClip));
            yield return UntilDoorOpens(null);
        }

        /// <summary>A brass plate beside the door: whose house this is.</summary>
        void NamePlate(Door door)
        {
            Vector3 along = RoomGeometry.Along(door.Inward);
            float side = 0.78f;
            if (door.Wall != null && Vector3.Dot(door.Base - door.Wall.center, along) + side > RoomGeometry.HalfWidth(door.Wall) - 0.15f) side = -side;
            Vector3 at = door.Base + along * side + Vector3.up * 1.5f + door.Inward * 0.012f;
            var plate = Box("Brass Plate", at, Quaternion.LookRotation(door.Inward), new Vector3(0.24f, 0.09f, 0.012f), BrassMaterial != null ? BrassMaterial : SheetMaterial);
            plate.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var canvas = WorldCanvas("Name", transform, at + door.Inward * 0.0075f, Quaternion.LookRotation(-door.Inward), new Vector2(2300f, 800f), 0.0001f, out _);
            var name = WorldText("KURODA", canvas, new Vector2(2300f, 800f), Vector2.zero, 420, new Color(0.1f, 0.07f, 0.03f));
            name.alignment = TextAnchor.MiddleCenter;
            name.fontStyle = FontStyle.Bold;
            _pieces.Add(canvas.gameObject);
        }

        /// <summary>
        /// A dark window high on the house wall, above and beside the door. It is a surface, not an opening:
        /// only the light behind it moves. Null if the wall is too low or too short for one.
        /// </summary>
        GlowStrip UpstairsWindow(Door door)
        {
            if (door.Wall == null) return null;
            float top = Mathf.Min(door.Wall.TopY, Room.FloorY + 3.2f);
            const float w = 0.8f, h = 0.42f;
            float centre = top - h * 0.5f - 0.08f;
            Vector3 along = RoomGeometry.Along(door.Inward);
            foreach (float side in new[] { -1.25f, 1.25f, -1.6f, 1.6f, 0f })
            {
                Vector3 p = door.Base + along * side;
                if (Mathf.Abs(Vector3.Dot(p - door.Wall.center, along)) > RoomGeometry.HalfWidth(door.Wall) - w * 0.5f - 0.05f) continue;
                if (Room.WithLabel("WINDOW").Any(f => RoomGeometry.Flat(f.center - p).magnitude < w * 0.5f + RoomGeometry.HalfWidth(f))) continue;
                if (side == 0f && centre - h * 0.5f < Room.FloorY + 2.4f) continue;   // it would sit on the door
                Vector3 at = p + Vector3.up * (centre - p.y);
                var face = Quaternion.LookRotation(door.Inward);
                var tint = new MaterialPropertyBlock();
                tint.SetColor("_BaseColor", new Color(0.02f, 0.025f, 0.04f));
                Box("Upstairs Pane", at + door.Inward * 0.004f, face, new Vector3(w, h, 0.006f), SheetMaterial).GetComponent<MeshRenderer>().SetPropertyBlock(tint);
                tint.SetColor("_BaseColor", new Color(0.3f, 0.28f, 0.25f));
                foreach (var (o, s) in new[] { (new Vector3(0f, h * 0.5f, 0f), new Vector3(w + 0.08f, 0.04f, 0.03f)), (new Vector3(0f, -h * 0.5f, 0f), new Vector3(w + 0.08f, 0.04f, 0.04f)),
                                               (new Vector3(-w * 0.5f, 0f, 0f), new Vector3(0.04f, h, 0.03f)), (new Vector3(w * 0.5f, 0f, 0f), new Vector3(0.04f, h, 0.03f)), (Vector3.zero, new Vector3(0.025f, h, 0.03f)) })
                    Box("Upstairs Frame", at + face * o + door.Inward * 0.015f, face, s, SheetMaterial).GetComponent<MeshRenderer>().SetPropertyBlock(tint);
                var glow = GlowStrip.Make("Upstairs Window", transform, at + door.Inward * 0.012f, Quaternion.LookRotation(-door.Inward), w - 0.05f, h - 0.04f, HaloMaterial, false);
                glow.Pool = -1f;
                _pieces.Add(glow.gameObject);
                return glow;
            }
            Debug.Log($"{Tag} no room on the wall for an upstairs window");
            return null;
        }

        IEnumerator TorchCrosses(GlowStrip window)
        {
            yield return new WaitForSeconds(1.5f);
            while (window != null && State == "front door")
            {
                Debug.Log($"{Tag} a torch crosses the upstairs window");
                window.Level = 0.85f;
                float dir = Random.value < 0.5f ? 1f : -1f;
                for (float t = 0f; t < 4.5f && window != null; t += Time.deltaTime)
                {
                    window.Pool = dir * (Mathf.Lerp(-0.75f, 0.75f, t / 4.5f) + 0.07f * Mathf.Sin(t * 3.1f));   // walking: the beam sways
                    yield return null;
                }
                if (window != null) window.Level = 0f;
                yield return new WaitForSeconds(14f);
            }
        }

        // ------------------------------------------------------------------ 27. the study

        IEnumerator Study(MansionRoom room)
        {
            SetState("study");
            Vector3 player = PlayerLocal();
            var came = _cameIn;
            _cameIn = null;
            if (came == null)
            {
                _exit = PlaceDoor(room.Piece("door"), player, preferEntrance: false, After(room.id));
                OpenView(room, player, _exit.Wall);
            }
            else ArrangeBehind(came, room, player);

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
            var talk = new[] { ProceduralSfx.Murmur(41, 1.9f), ProceduralSfx.Murmur(42, 0.7f), ProceduralSfx.Murmur(43, 2.4f), ProceduralSfx.Murmur(44, 1.4f) };
            int phrase = 0;
            FarSide(_exit, RoomPlan.ClearFloor(Room) < 4f, () => (talk[++phrase % talk.Length], phrase % 2 == 0 ? 0.3f : 1.1f));
            LabelUnderSheet(player);

            var fx = ScreenFx.Instance;
            if (fx != null) yield return fx.Fade(1f, 0f, came != null ? 0.4f : 1f);
            if (came != null) StartCoroutine(CallFromBehind(came));

            // The door is open from the start: what the player finds here is up to them. A clue counts once it
            // has been lit for a second.
            Unlock(_exit);
            foreach (var c in clues) _stuck.Notice(c.t);
            _stuck.Watch(() =>
            {
                if (_phone != null && !_phone.LightOn) return (_phone.transform, PhotoClip);
                var c = clues.Find(x => !_found.Contains(x.name));
                return c.t != null ? (c.t, c.name == "clock" ? TickClip : RustleClip) : (_exit.Handle, CreakClip);
            });
            yield return UntilDoorOpens(() =>
            {
                for (int i = 0; i < clues.Count; i++)
                {
                    var c = clues[i];
                    if (c.t == null) continue;
                    float lit = Lit(c.t.position);
                    if (c.name == "letter" && _letterText != null) _letterText.color = new Color(0.07f, 0.1f, 0.36f, Mathf.Clamp01(lit * 1.6f));   // blue ink
                    if (_found.Contains(c.name)) continue;
                    c.lit = lit > 0f ? c.lit + Time.deltaTime : 0f;
                    clues[i] = c;
                    if (c.lit < LitSeconds) continue;
                    Found(c.name, c.t.position, c.name == "clock" ? 0.4f : 0.25f);
                    if (clues.All(x => _found.Contains(x.name))) StartCoroutine(Beckon(_exit));
                }
            });
        }

        Text _letterText;

        IEnumerator GuardsPassing(Door door, MansionRoom room)
        {
            // Footsteps outside the study door and a light under it, about every 12 s.
            var steps = NewSource("Footsteps Outside", door.Base - door.Inward * 0.8f + Vector3.up * 0.2f, 1f);
            _pieces.Add(steps.gameObject);
            while (State == "study" && _opened == null)
            {
                yield return new WaitForSeconds(12f);
                if (State != "study" || _opened != null || steps == null) break;
                Debug.Log($"{Tag} a guard passes outside the study door");
                float rest = door.Strip.Level, nextStep = 0f;
                for (float t = 0f; t < 3.4f && door.Strip != null; t += Time.deltaTime)
                {
                    float u = t / 3.4f;
                    door.Strip.Level = Mathf.Max(rest, 0.7f * Mathf.Sin(u * Mathf.PI));
                    door.Strip.Feet = Mathf.Lerp(-0.7f, 0.7f, u);
                    if (t >= nextStep && steps != null) { nextStep = t + 0.55f; steps.PlayOneShot(FootstepClip, 0.6f); }
                    yield return null;
                }
                if (door.Strip != null) { door.Strip.Level = rest; door.Strip.Feet = null; }
            }
        }

        /// <summary>The way on shows itself: light under the door, a low voice behind it, and the handle catches the light.</summary>
        IEnumerator Beckon(Door door)
        {
            Debug.Log($"{Tag} light under the door to {door.To}, a voice behind it");
            var voice = NewSource("Voice Behind Door", door.Base - door.Inward * 1.2f + Vector3.up * 1.5f, 1f);
            _pieces.Add(voice.gameObject);
            if (door.Handle != null)
            {
                door.Shine = Props.Spawn("glint", transform, transform.InverseTransformPoint(door.Handle.position) + door.Inward * 0.03f, Quaternion.identity);
                _pieces.Add(door.Shine);
            }
            float next = 1f;
            for (float t = 0f; _opened == null && door.Strip != null; t += Time.deltaTime)
            {
                if (!door.Strip.Feet.HasValue) door.Strip.Level = Mathf.MoveTowards(door.Strip.Level, 0.6f, Time.deltaTime * 0.3f);
                // A slow glance of light on the brass, not a beacon.
                if (door.Shine != null) door.Shine.transform.localScale = Vector3.one * (0.75f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 1.1f)), 8f));
                next -= Time.deltaTime;
                if (next <= 0f && voice != null) { next = Random.Range(7f, 12f); voice.PlayOneShot(ProceduralSfx.Murmur(Random.Range(1, 99)), 0.7f); }
                yield return null;
            }
        }

        // ------------------------------------------------------------------ pieces

        Door PlaceDoor(MansionPiece piece, Vector3 player, bool preferEntrance, string to)
        {
            float w = piece != null ? piece.Width(1.0f) : 1.0f, h = piece != null ? piece.Height(2.1f) : 2.1f;
            var d = new Door { To = to };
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
            Stand(d, w, h);
            return d;
        }

        /// <summary>Puts the door there and marks its stretch of wall as taken.</summary>
        void Stand(Door d, float w, float h)
        {
            d.Width = w;
            d.Height = h;
            d.Root = Props.Spawn("mansion_door", transform, d.Base, Quaternion.LookRotation(d.Inward));
            d.Root.transform.localScale = new Vector3(w / 1.0f, h / 2.1f, 1f);
            d.Leaf = d.Root.transform.Find("Model/Leaf");
            d.Handle = d.Root.transform.Find("Model/Leaf/Handle") ?? d.Root.transform.Find("Model/Handle");
            d.Strip = GlowStrip.UnderDoor(transform, d.Base, d.Inward, w * 0.9f, HaloMaterial);
            _pieces.Add(d.Root);
            _pieces.Add(d.Strip.gameObject);
            _doors.Add(d);
            _taken.Add((d.Base, w * 0.5f + 0.15f, d.Wall));
            if (d.Wall != null) _lastDoorWall = d.Wall;
            Knockable(d);
        }

        /// <summary>There is something to hear on the other side of this door, for whoever puts an ear to it.</summary>
        void FarSide(Door d, bool small, System.Func<(AudioClip, float)> next)
        {
            var ear = d.Root.AddComponent<EarToDoor>();
            ear.Size = new Vector2(1f, 2.1f);          // the door's own space; its root is scaled to the real size
            if (small) ear.Near = 0.6f;                // little floor to step up on
            ear.Next = next;
        }

        /// <summary>
        /// One dust sheet in the study hides a label on the real furniture under it. The draught gives it away.
        /// The label is on the side that faces the player, near the top.
        /// </summary>
        void LabelUnderSheet(Vector3 player)
        {
            var plan = RoomPlan.Current;
            var surface = plan != null ? plan.MainSurface(player) : null;
            var seat = plan != null ? plan.Seat(player) : null;
            var f = Room.Furniture.Where(e => !e.standIn && e.size.y > 0.3f)
                .OrderBy(e => (e == surface || e == seat ? 10f : 0f) + (e.size.y < 0.5f ? 3f : 0f) + RoomGeometry.Flat(e.center - player).magnitude).FirstOrDefault();
            var sheet = f != null ? _sheets.FirstOrDefault(s => s != null && s.name == $"Dust Sheet ({f.label} {f.id})") : null;
            if (sheet == null) { Debug.Log($"{Tag} no covered furniture for the label"); return; }

            Vector3 best = Vector3.forward;
            float room = float.MinValue;
            foreach (var side in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left })
            {
                Vector3 dir = f.rotation * side, face = f.center + dir * (Mathf.Abs(Vector3.Dot(side, f.size)) * 0.5f);
                float score = Vector3.Dot(RoomGeometry.DirOr(player - face, dir), dir) + (RoomGeometry.FloorClear(Room, new Vector3(face.x, Room.FloorY, face.z) + dir * 0.4f, 0.3f) ? 2f : 0f);
                if (score > room) { room = score; best = side; }
            }
            Vector3 outward = f.rotation * best;
            Vector3 at = f.center + outward * (Mathf.Abs(Vector3.Dot(best, f.size)) * 0.5f + 0.008f);
            at.y = f.BottomY + f.size.y * 0.62f;
            var tag = WorldCanvas("Drawer Label", transform, at, Quaternion.LookRotation(-outward), new Vector2(1500f, 620f), 0.0001f, out _);
            _pieces.Add(tag.gameObject);
            Line(tag, new Vector2(-440f, 0f), new Vector2(440f, 0f), 620f, new Color(0.62f, 0.58f, 0.47f));
            var words = WorldText("K. Kuroda, his clock,\ndo not wind", tag, new Vector2(1400f, 520f), Vector2.zero, 130, new Color(0.16f, 0.12f, 0.08f));
            words.alignment = TextAnchor.MiddleCenter;
            words.fontStyle = FontStyle.Italic;

            var lift = sheet.AddComponent<SheetLift>();
            lift.Size = f.size;
            lift.Rustle = RustleClip;
            lift.Lifted += _stuck.Progress;
            _sheetLift = lift;
            Debug.Log($"{Tag} a label under the sheet on the {f.label}");
        }
        SheetLift _sheetLift;

        /// <summary>A knock on the leaf of a door. Someone outside hears it: two feet stop in the light under it.</summary>
        void Knockable(Door d)
        {
            var k = d.Root.AddComponent<KnockSurface>();
            k.Size = new Vector2(0.96f, 2f);
            k.Centre = new Vector3(0f, 1.05f, 0f);
            k.Front = 0.035f;
            k.Clip = _knockOnce != null ? _knockOnce : _knockOnce = ProceduralSfx.KnockOnce();
            k.Busy = h => d.Handle != null && HandTo(d.Handle.position, h) < 0.16f;
            k.Knocked += () => { if (!_feetStop) StartCoroutine(FeetStop(d, k)); };
        }
        AudioClip _knockOnce;
        bool _feetStop;

        IEnumerator FeetStop(Door d, KnockSurface k)
        {
            _feetStop = true;
            yield return new WaitForSeconds(0.9f);
            if (State == "study" && d.Strip != null && _opened == null)
            {
                Staging.PlayOnce(transform, FootstepClip, d.Base - d.Inward * 0.8f, 0.6f);
                for (float t = 0f; t < 3f && d.Strip != null; t += Time.deltaTime)
                {
                    d.Strip.Level = 0.7f * Mathf.Clamp01(Mathf.Min(t, 3f - t) * 3f);
                    d.Strip.Feet = 0.05f;
                    yield return null;
                }
                if (d.Strip != null) d.Strip.Feet = null;
            }
            _feetStop = false;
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
                c.Chosen = () => _opened = _opened ?? d;
            }
            Debug.Log($"{Tag} door unlocked");
        }

        /// <summary>Waits until the player opens one of this room's doors, running <paramref name="tick"/> every frame.</summary>
        IEnumerator UntilDoorOpens(System.Action tick)
        {
            _opened = null;
            while (_opened == null)
            {
                tick?.Invoke();
                foreach (var d in _doors)
                {
                    if (!d.Unlocked || d.Handle == null || !XRRig.XRActive || GrabInput.Instance == null) continue;
                    float near = Mathf.Min(HandTo(d.Handle.position, Hand.Left), HandTo(d.Handle.position, Hand.Right));
                    if (near > 0.25f) d.Armed = true;
                    if (d.Armed && near < 0.08f) _opened = d;
                }
                yield return null;
            }
            _stuck.Stop();
            Debug.Log($"{Tag} door to {_opened.To} opened");
        }

        static float HandTo(Vector3 world, Hand h)
        {
            var grab = GrabInput.Instance;
            return Mathf.Min(Vector3.Distance(grab.Anchor(h).position, world), Vector3.Distance(grab.Fingertip(h), world));
        }

        /// <summary>Fade to black fast (nobody walks into the wall), clear this room's pieces, wait.</summary>
        IEnumerator ChangeRoom(string to)
        {
            var src = NewSource("Door", _opened.Base + Vector3.up * 1f, 1f);
            src.PlayOneShot(DoorClip, 0.8f);
            Destroy(src.gameObject, 2f);
            var fx = ScreenFx.Instance;
            if (fx != null) yield return fx.Fade(0f, 1f, 0.45f);
            ClearRoom();
            Debug.Log($"{Tag} into {to}");
            yield return new WaitForSeconds(0.8f);
        }

        void ClearRoom()
        {
            foreach (var p in _pieces) if (p != null) Destroy(p);
            _pieces.Clear();
            _doors.Clear();
            _taken.Clear();
            if (_sheetLift != null) Destroy(_sheetLift);
            _feetStop = false;
            _letterText = null;
            _view = null;
            if (Breacher != null) Breacher.ClearAll();
            if (Views != null) Views.ClearAll();
            if (Guards != null) Guards.ClearBodies();
        }

        /// <summary>One view opening on a wall other than the door's (brief: never more than two openings).</summary>
        void OpenView(MansionRoom room, Vector3 player, RoomEntity doorWall)
        {
            if (string.IsNullOrEmpty(room.view) || room.view == "none" || Breacher == null || Views == null) return;
            ViewSize(room.view, out float w, out float h, out float sill);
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
            _taken.Add((p, w * 0.5f + 0.1f, wall));
            CutView(room, wall, p, n, w, h, sill);
        }

        void CutView(MansionRoom room, RoomEntity wall, Vector3 p, Vector3 n, float w, float h, float sill)
        {
            Vector3 c = p + Vector3.up * (sill + h * 0.5f);
            Breacher.Open("glass", c, n, w, h, 1.2f);
            _pieces.Add(Views.Build(room.view, c, n, w, h, Room.FloorY));
            _view = (c, n);
            Debug.Log($"{Tag} {room.id}: view '{room.view}' on {wall.id}{(wall.standIn ? " [stand-in]" : "")}, {w:F1} x {h:F1} m");
        }

        static void ViewSize(string view, out float w, out float h, out float sill)
        {
            switch (view)
            {
                case "garden_window": w = 1.2f; h = 2.2f; sill = 0.25f; break;
                case "painting_hall": w = 2.4f; h = 2.3f; sill = 0f; break;
                default: w = 1.2f; h = 2.1f; sill = 0f; break;
            }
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
            var back = Staging.Back("Letter Back", go.transform, 0.0012f, new Vector2(1300f, 1900f), 0.0001f);
            var words = WorldText(FreerStory.Current.letter_back, back, new Vector2(1100f, 700f), new Vector2(0f, 250f), 92, new Color(0.07f, 0.1f, 0.36f));   // the crew's blue ink
            words.fontStyle = FontStyle.Italic;
            words.alignment = TextAnchor.MiddleCenter;
            var hold = go.AddComponent<HandProp>();
            hold.Init(transform, spot, rot);
            hold.HalfWidth = 0.075f;
            hold.EditorHoldPos = new Vector3(0f, -0.02f, 0.34f);
            hold.ClickedWhileHeld += hold.PutDown;
            return go.transform;
        }

        /// <summary>A free spot on a real wall: see <see cref="WallPicker.Find"/>.</summary>
        bool FindWallSpot(float width, bool needFloor, float bottom, Vector3 player, RoomEntity avoid, out WallPicker.Spot best, string what, bool strictAvoid = false)
        {
            _walls.Room = Room;
            return _walls.Find(width, needFloor, bottom, player, avoid, out best, what, strictAvoid);
        }

        static RoomModel RoomOnly(RoomEntity f) => WallPicker.Only(f);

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

        // ------------------------------------------------------------------ clues

        /// <summary>A clue was lit for long enough: the phone keeps a photo of it. The meaning is never written down.</summary>
        void Found(string name, Vector3 world, float size)
        {
            if (!_found.Add(name)) return;
            Debug.Log($"{Tag} clue found: {name}");
            Staging.PlayOnce(transform, PhotoClip, PlayerLocal(), 0.6f);
            StartCoroutine(Staging.Photo(world, size, picture => { if (_phone != null) _phone.AddPhoto(picture, "the " + name); }));
            _stuck.Progress();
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
            _torch.enabled = false;
        }

        void LateUpdate()
        {
            if (_torch == null) return;
            _torch.enabled = _phone != null && _phone.LightOn;
            if (Night != null) Night.Torch = _torch;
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
            if (_torch == null || !_torch.enabled) return 0f;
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

        /// <summary>Night: the virtual world goes dark blue, the real room dims in the headset, and the phone light does the rest.</summary>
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
            if (Night != null) Night.Show(true);
        }

        /// <summary>Back to normal light; sheets, views and pieces gone. (Used by the ending, and by Editor skips.)</summary>
        public void Restore()
        {
            StopAllCoroutines();
            EndVisit();
            CleanUp();
            Running = false;
        }

        /// <summary>Everything the mansion added goes away and the scene's light comes back. Safe to call from the running story.</summary>
        void CleanUp()
        {
            foreach (var p in _pieces) if (p != null) Destroy(p);
            foreach (var s in _sheets) if (s != null) Destroy(s);
            if (_stuck != null) _stuck.Stop();
            _doors.Clear(); _found.Clear(); _been.Clear();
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
                if (Night != null) Night.Show(false);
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

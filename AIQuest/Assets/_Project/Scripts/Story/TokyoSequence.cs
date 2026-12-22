using System.Collections;
using System.Linq;
using Ri.AIQuest.Combat;
using Ri.AIQuest.Core;
using Ri.AIQuest.Room;
using Ri.AIQuest.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// SPAI, first story, steps 15-21 (Tim, 22 Dec): Tokyo, in the evening.
    ///   15-16 the boarding pass is accepted on the phone (end of <see cref="HomeAttackSequence"/>)
    ///   17 the view fades out and in: the damage at home is gone, and the room is now a hotel room on
    ///      the 25th floor. Two walls (a corner if there is one) turn into floor-to-ceiling glass, one
    ///      at a time, onto Tokyo at night; the street is ~78 m below, so leaning in shows it far down
    ///   18 a knock at the door (the real door if mapped, else a hotel door placed on a clear wall), feet in
    ///      the light under it, and a courier who answers too fast
    ///   19 an envelope slides under it   20 inside: a photo of a mansion, its address, and a car key;
    ///      on the back: "Basement. Open the safe." (no code: the player works it out at the mansion)
    ///   21 pressing the key: a car chirps somewhere far below; a lift bell and light at the door. Going to
    ///      the door leads down
    ///   22-23 fade: the open walls now look into a dim parking garage, and an open-top car stands
    ///      around the player's chair (else sofa, else bed, else where they stand)
    ///   24-25 sit down (headset) or press START: the engine starts, soft light bands pass overhead
    ///      for ~10 s while nothing moves (no driving scene), then a fade: arrival at the mansion
    /// The phone says nothing in Tokyo: the room, the door and the car lead the player.
    /// The photo, address and note are data (fields below), so the destination can change.
    /// Positions are local to this object, which sits at the room root (tracking space).
    /// </summary>
    public class TokyoSequence : MonoBehaviour
    {
        const string Tag = "[Tokyo]";

        [Header("Scene wiring (set by AIQuest > Setup All)")]
        public RoomBootstrap Rooms;
        public Placeholders Props;
        public WallBreacher Breacher;
        public TokyoCity City;
        public Gun Gun;
        public InfiltrationDirector Infiltration;
        public Material BandMaterial;      // Ri/SoftParticle additive: the soft light bands while "driving"
        public MansionSequence Mansion;    // steps 26 onward
        public SpeechPanel Panel;          // the voice behind the door

        [Header("Story data (swappable)")]
        public string Contact = "UNLISTED";
        public string LocalTime = "TOKYO  21:40";
        public string RoomNumber = "2507";
        public string PhotoTitle = "THE HOUSE";
        public string PhotoLabel = "[ photo ]\na mansion\nat night";
        [TextArea] public string Address = "Kuroda residence\nMinato hills, Tokyo";
        public string BackTitle = "ON THE BACK";
        [TextArea] public string BackNote = "Basement.\nOpen the safe.";

        [Header("Timing")]
        public float LookAroundSeconds = 25f;

        [Header("Sounds (empty = synthesised placeholder)")]
        public AudioClip WhooshClip, KnockClip, SlideClip, FobClip, ChirpClip, EngineStartClip, EngineIdleClip;

        [Header("Garage and car (steps 22-25)")]
        public float DriveSeconds = 10f;

        public string State { get; private set; } = "idle";
        public bool Running { get; private set; }

        IRoomProvider _provider;
        RoomModel Room => _provider?.Room;
        PhoneProp _phone;
        Vector3 _doorBase, _doorInward;   // floor point at the door, and into the room
        GameObject _virtualDoor;
        readonly System.Collections.Generic.List<GameObject> _tokyoProps = new System.Collections.Generic.List<GameObject>();
        InputAction _leftTrigger, _rightTrigger;

        void Awake()
        {
            if (Rooms != null) Rooms.ProviderChosen += p => _provider = p;
            _leftTrigger = new InputAction("FobLeft", InputActionType.Button, "<XRController>{LeftHand}/triggerPressed");
            _rightTrigger = new InputAction("FobRight", InputActionType.Button, "<XRController>{RightHand}/triggerPressed");
            _leftTrigger.Enable();
            _rightTrigger.Enable();
        }

        void OnDestroy() { _leftTrigger?.Dispose(); _rightTrigger?.Dispose(); }

        /// <summary>Starts Tokyo. Pass the phone from the home attack, or null to place a new one.</summary>
        public void Begin(PhoneProp phone) => Begin(phone, false);

        /// <summary>atGarage (Editor shortcut G): open the walls at once and go straight to the garage.</summary>
        public void Begin(PhoneProp phone, bool atGarage)
        {
            _atGarage = atGarage;
            if (Running) return;
            Running = true;
            _phone = phone;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            if (WhooshClip == null) WhooshClip = ProceduralSfx.Whoosh();
            if (KnockClip == null) KnockClip = ProceduralSfx.Knock();
            if (SlideClip == null) SlideClip = ProceduralSfx.PaperSlide();
            if (FobClip == null) FobClip = ProceduralSfx.FobClick();
            if (ChirpClip == null) ChirpClip = ProceduralSfx.CarChirp();
            if (EngineStartClip == null) EngineStartClip = ProceduralSfx.EngineStart();
            if (EngineIdleClip == null) EngineIdleClip = ProceduralSfx.EngineIdle();
            while (Room == null) yield return null;

            yield return Travel();
            if (_atGarage)
            {
                Debug.Log($"{Tag} Editor shortcut G: straight to the garage");
                if (City.Built) yield return City.OpenGlass(Room, PlayerLocal(), 0.5f);
                _phone.Show(Contact, LocalTime, "");
            }
            else
            {
                yield return Arrive();
                yield return Knock();
                yield return Envelope();
            }
            yield return Garage();
            yield return Drive();
            SetState(Mansion != null ? "done: handed over to the mansion" : "done: arrived at the mansion (no mansion in this scene)");
        }

        void SetState(string s)
        {
            State = s;
            Debug.Log($"{Tag} state -> {s}");
        }

        // ------------------------------------------------------------------ 17. travel and arrival

        IEnumerator Travel()
        {
            SetState("travel");
            var fx = ScreenFx.Instance;
            var src = NewSource("Jet", Vector3.up * 2f, 0f);
            src.PlayOneShot(WhooshClip, 0.8f);
            if (fx != null) yield return fx.Fade(0f, 1f, 1.4f);

            // In the dark: the home is whole again, the gun goes in the case, the hotel is built.
            if (Infiltration != null) Infiltration.Abort();
            Breacher.ClearAll();
            if (Gun != null) Gun.Holster();
            Vector3 player = PlayerLocal();
            PickDoor(player, out var doorWall);
            var glass = City.PickGlassWalls(Room, doorWall, player);
            if (glass.Count == 0) Debug.LogWarning($"{Tag} no wall wide enough for glass: Tokyo stays behind closed walls");
            else City.Build(Room, glass, player);
            EnsurePhone(player);
            yield return new WaitForSeconds(1.6f);
            if (fx != null) yield return fx.Fade(1f, 0f, 1.6f);
            Destroy(src.gameObject, 1f);
        }

        IEnumerator Arrive()
        {
            SetState("arrive: hotel room, 25th floor");
            Vector3 player = PlayerLocal();
            KnockableDoor();
            if (City.Built) yield return City.OpenGlass(Room, player, 3f);
            _phone.Show(Contact, LocalTime, "");
            RoomCard(player);

            // Time to take in the view. Moves on sooner once the player has stood at the glass.
            float atGlassFor = 0f;
            for (float t = 0f; t < LookAroundSeconds && atGlassFor < 6f; t += Time.deltaTime)
            {
                if (NearGlass(PlayerLocal(), 1.3f)) atGlassFor += Time.deltaTime;
                if (!XRRig.XRActive && Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame) break;   // Editor: skip the wait
                yield return null;
            }
            Debug.Log($"{Tag} looked around ({(atGlassFor >= 6f ? "stood at the glass" : "time up")})");
        }

        /// <summary>A folded card on the main surface, beside the phone: where the player is. The city is the rest.</summary>
        void RoomCard(Vector3 player)
        {
            var surface = RoomPlan.Current != null ? RoomPlan.Current.MainSurface(player) : null;
            Vector3 at = surface != null ? Staging.OnSurface(surface, player, 0.2f, 0f)
                                         : new Vector3(player.x + 0.25f, Room.FloorY, player.z) + Vector3.forward;
            Vector3 away = RoomGeometry.DirOr(at - player, Vector3.forward);
            var card = MansionSequence.WorldCanvas("Room Card", transform, at + Vector3.up * 0.042f, Quaternion.LookRotation(away) * Quaternion.Euler(18f, 0f, 0f), new Vector2(1300f, 850f), 0.0001f, out _);
            var back = UiChild<Image>("Paper", card, new Vector2(1300f, 850f), Vector2.zero);
            back.color = new Color(0.95f, 0.94f, 0.9f, 1f);
            var number = MansionSequence.WorldText(RoomNumber, card, new Vector2(1200f, 420f), new Vector2(0f, 90f), 330, new Color(0.12f, 0.12f, 0.14f));
            number.alignment = TextAnchor.MiddleCenter;
            var floor = MansionSequence.WorldText("25th floor", card, new Vector2(1200f, 160f), new Vector2(0f, -240f), 110, new Color(0.45f, 0.38f, 0.22f));
            floor.alignment = TextAnchor.MiddleCenter;
            _tokyoProps.Add(card.gameObject);
            Debug.Log($"{Tag} room card on the {(surface != null ? surface.label : "floor")}");
        }

        bool NearGlass(Vector3 player, float within)
        {
            foreach (var w in City.GlassWalls)
            {
                Vector3 n = RoomGeometry.InwardNormal(Room, w, player);
                float d = Vector3.Dot(player - w.center, n);
                if (d < within) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ 18. the knock

        void PickDoor(Vector3 player, out RoomEntity doorWall)
        {
            float floor = Room.FloorY;
            var door = Room.WithLabel("DOOR").OrderByDescending(e => e.size.x * e.size.y).FirstOrDefault();
            if (door != null)
            {
                doorWall = RoomGeometry.HostWall(Room, door, player);
                _doorInward = RoomGeometry.InwardNormal(Room, door, player);
                _doorBase = new Vector3(door.center.x, floor, door.center.z);
                Debug.Log($"{Tag} using the real DOOR {door.id}");
                return;
            }
            // No door in the room data: a hotel door goes on the narrowest wall with clear floor in
            // front, leaving the wider walls for the glass.
            var walls = Room.WithLabel("WALL").Where(w => RoomGeometry.HalfWidth(w) * 2f > 1.2f).OrderBy(RoomGeometry.HalfWidth).ToList();
            doorWall = null;
            foreach (var w in walls)
            {
                Vector3 n = RoomGeometry.InwardNormal(Room, w, player);
                Vector3 along = RoomGeometry.Along(n);
                float room = RoomGeometry.HalfWidth(w) - 0.6f;
                foreach (float o in new[] { 0f, 0.5f, -0.5f, 0.9f, -0.9f })
                {
                    Vector3 p = new Vector3(w.center.x, floor, w.center.z) + along * (o * Mathf.Max(0f, room));
                    if (!RoomGeometry.FloorClear(Room, p + n * 0.6f, 0.45f)) continue;
                    doorWall = w; _doorBase = p; _doorInward = n;
                    break;
                }
                if (doorWall != null) break;
            }
            if (doorWall == null && walls.Count > 0)
            {
                doorWall = walls[0];
                _doorInward = RoomGeometry.InwardNormal(Room, doorWall, player);
                _doorBase = new Vector3(doorWall.center.x, floor, doorWall.center.z);
            }
            if (doorWall == null) { _doorBase = new Vector3(player.x, floor, player.z) + Vector3.forward * 2f; _doorInward = Vector3.back; return; }
            _virtualDoor = Props.Spawn("hotel_door", transform, _doorBase + _doorInward * 0.005f, Quaternion.LookRotation(_doorInward));
            Debug.Log($"{Tag} no DOOR in the room data: hotel door placed on {doorWall.label} {doorWall.id}");
        }

        GlowStrip _underDoor;
        float _doorWidth = 0.85f;

        /// <summary>The hotel door can be knocked on from this side. It only sounds.</summary>
        void KnockableDoor()
        {
            if (_doorInward.sqrMagnitude < 0.5f) return;
            var go = new GameObject("Hotel Door Knock");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = _doorBase;
            go.transform.localRotation = Quaternion.LookRotation(_doorInward);
            var k = go.AddComponent<KnockSurface>();
            k.Size = new Vector2(0.9f, 1.9f);
            k.Centre = new Vector3(0f, 1f, 0f);
            k.Clip = ProceduralSfx.KnockOnce();
            _tokyoProps.Add(go);
        }

        IEnumerator Knock()
        {
            SetState("knock at the door");
            // Someone stops outside: the light under the door comes up with two feet in it.
            _underDoor = GlowStrip.UnderDoor(transform, _doorBase, _doorInward, _doorWidth, BandMaterial);
            _tokyoProps.Add(_underDoor.gameObject);
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                _underDoor.Level = 0.55f * t / 1.2f;
                _underDoor.Feet = Mathf.Lerp(0.6f, 0f, t / 1.2f);
                yield return null;
            }
            yield return new WaitForSeconds(0.6f);
            var src = NewSource("Knock", _doorBase - _doorInward * 0.15f + Vector3.up * 1.3f, 1f);
            src.PlayOneShot(KnockClip, 1f);
            Destroy(src.gameObject, KnockClip.length + 1f);
            yield return new WaitForSeconds(KnockClip.length + 0.8f);
            yield return Courier();
        }

        /// <summary>
        /// A line through the door and two ways to answer it, or none. The envelope comes whatever the player
        /// says: what they get is how he answers.
        /// </summary>
        IEnumerator Courier()
        {
            var data = FreerStory.Current.courier;
            if (Panel == null) yield break;
            var voice = NewSource("Courier", _doorBase - _doorInward * 0.3f + Vector3.up * 1.5f, 1f);
            _tokyoProps.Add(voice.gameObject);
            voice.PlayOneShot(ProceduralSfx.Murmur(5, 1.1f), 1f);
            PlacePanel();
            int pick = -1;
            StartCoroutine(Panel.Ask("BEHIND THE DOOR", data.opens, new[] { data.replies.who, data.replies.leave }, i => pick = i));
            for (float t = 0f; t < data.silence_seconds + 1f && pick < 0; t += Time.deltaTime) yield return null;
            Debug.Log($"{Tag} courier: {(pick == 0 ? "asked who sent it" : pick == 1 ? "told to leave it" : "the player said nothing")}");
            if (pick == 0)
            {
                // No pause to think: he had this ready, and he is already turning away as he says it.
                voice.PlayOneShot(ProceduralSfx.Murmur(8, 1.4f), 1f);
                StartCoroutine(Panel.Say("BEHIND THE DOOR", data.answers.who));
                _courierHurry = false;
                _panelUntil = Time.time + 5f;
                PlayerDeeds.Set("ticket_date");
            }
            else { Panel.Hide(); _courierHurry = pick == 1; }
        }

        bool _courierHurry;
        float _panelUntil;

        void PlacePanel()
        {
            var cam = Camera.main;
            Vector3 eyes = cam != null ? cam.transform.position : transform.position;
            Vector3 beside = _doorBase + _doorInward * 0.25f + RoomGeometry.Along(_doorInward) * 0.75f + Vector3.up * 1.6f;
            Panel.transform.position = transform.TransformPoint(beside);
            Panel.transform.rotation = Quaternion.LookRotation(RoomGeometry.DirOr(Panel.transform.position - eyes, Vector3.forward), Vector3.up);
        }

        /// <summary>His shadow leaves the light and his steps go off along the corridor.</summary>
        IEnumerator CourierLeaves()
        {
            var steps = NewSource("Courier Steps", _doorBase - _doorInward * 0.6f + Vector3.up * 0.1f, 1f);
            var clip = ProceduralSfx.Footstep(9);
            float gap = _courierHurry ? 0.27f : 0.45f;
            for (int i = 0; i < 9; i++)
            {
                steps.transform.localPosition += RoomGeometry.Along(_doorInward) * (_courierHurry ? 0.9f : 0.6f);
                steps.PlayOneShot(clip, 0.7f * (1f - i / 10f));
                for (float t = 0f; t < gap; t += Time.deltaTime)
                {
                    if (_underDoor != null && _underDoor.Feet.HasValue)
                    {
                        _underDoor.Feet += Time.deltaTime * (_courierHurry ? 1.6f : 0.8f);
                        if (_underDoor.Feet > 0.7f) _underDoor.Feet = null;
                    }
                    yield return null;
                }
            }
            Destroy(steps.gameObject, 1f);
            for (float t = 0f; t < 1f && _underDoor != null; t += Time.deltaTime) { _underDoor.Level = 0.55f * (1f - t); yield return null; }
            while (Time.time < _panelUntil) yield return null;
            if (Panel != null) Panel.Hide();
        }

        // ------------------------------------------------------------------ 19-21. the envelope and the key

        IEnumerator Envelope()
        {
            SetState("envelope under the door");
            Vector3 along = RoomGeometry.Along(_doorInward);
            Quaternion lying = Quaternion.LookRotation(along);   // long side along the door
            Vector3 from = _doorBase + Vector3.up * 0.003f - _doorInward * 0.12f, to = _doorBase + Vector3.up * 0.003f + _doorInward * 0.65f;
            var env = Props.Spawn("envelope", transform, from, lying);
            var slide = NewSource("Slide", _doorBase + _doorInward * 0.2f + Vector3.up * 0.05f, 1f);
            slide.PlayOneShot(SlideClip, 0.9f);
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                env.transform.localPosition = Vector3.Lerp(from, to, 1f - Mathf.Pow(1f - t / 0.8f, 2f));
                yield return null;
            }
            env.transform.localPosition = to;
            Destroy(slide.gameObject, 2f);
            StartCoroutine(CourierLeaves());
            var glint = Props.Spawn("glint", env.transform, Vector3.up * 0.02f, Quaternion.identity);
            Debug.Log($"{Tag} envelope under the door");

            var prop = env.AddComponent<HandProp>();
            prop.Init(transform, to, lying);
            var stuck = StuckHelp.On(this);
            stuck.Watch(() => (env != null && !prop.Held ? env.transform : null, SlideClip));
            while (!prop.Held) { Pulse(glint); yield return null; }
            Destroy(glint);

            // It opens in the hand: the flap lifts, two cards slide out, the key drops to the floor.
            SetState("envelope opened");
            var flap = env.transform.Find("Model/Flap");
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                if (flap != null) flap.localRotation = Quaternion.Euler(-160f * t / 0.5f, 0f, 0f);
                yield return null;
            }
            var reveal = new GameObject("Envelope Cards").transform;
            reveal.SetParent(transform, false);
            _tokyoProps.Add(reveal.gameObject);
            _tokyoProps.Add(env);
            Card(reveal, PhotoTitle, Address, new Vector3(-0.068f, 0f, 0f), PhotoLabel);
            Card(reveal, BackTitle, BackNote, new Vector3(0.068f, 0f, 0f), null, pencil: true);
            StartCoroutine(FollowEnvelope(reveal, env.transform));
            StartCoroutine(PrintInThePaper(env.transform, prop));
            string addr = Address.Replace("\n", ", "), note = BackNote.Replace("\n", " ");
            Debug.Log($"{Tag} envelope: photo of the house, address '{addr}', note '{note}', car key");

            var keyRest = to + Vector3.up * 0.01f;
            var keys = Props.Spawn("car_keys", transform, keyRest, Quaternion.LookRotation(along));
            var keyGlint = Props.Spawn("glint", keys.transform, Vector3.up * 0.02f, Quaternion.identity);
            var drop = NewSource("Keys", keyRest, 1f);
            drop.PlayOneShot(ProceduralSfx.Clunk(), 0.25f);
            Destroy(drop.gameObject, 2f);
            _tokyoProps.Add(keys);
            var keyProp = keys.AddComponent<HandProp>();
            keyProp.Init(transform, keyRest, Quaternion.LookRotation(along));
            keyProp.Blocked = prop.HeldBy;           // the other hand takes the key
            keyProp.HalfWidth = 0.02f;
            keyProp.EditorHoldPos = new Vector3(0.17f, -0.14f, 0.3f);
            keyProp.EditorHoldEuler = new Vector3(-60f, 0f, 0f);
            bool pressed = false, buttonGlows = false;
            keyProp.ClickedWhileHeld += () => pressed = true;
            KeyTag(keys.transform);
            var jingle = ProceduralSfx.Casing();
            stuck.Watch(() => (keys != null ? keys.transform : null, jingle));

            while (!pressed)
            {
                // On the floor the whole key catches the light; in the hand its one button glows softly.
                if (keyProp.Held && !buttonGlows)
                {
                    buttonGlows = true;
                    var at = keys.transform.Find("Model/Button");
                    keyGlint.transform.position = at != null ? at.position : keys.transform.position;
                }
                if (!buttonGlows) Pulse(keyGlint);
                else keyGlint.transform.localScale = Vector3.one * (0.32f + 0.1f * Mathf.Sin(Time.time * 2.5f));
                if (keyProp.Held && XRRig.XRActive)
                {
                    var trigger = keyProp.HeldBy == Hand.Left ? _leftTrigger : _rightTrigger;
                    if (trigger.WasPressedThisFrame()) pressed = true;
                    var grab = GrabInput.Instance;
                    var button = keys.transform.Find("Model/Button");
                    if (grab != null && button != null)
                    {
                        var other = keyProp.HeldBy == Hand.Left ? Hand.Right : Hand.Left;
                        if (Vector3.Distance(grab.Fingertip(other), button.position) < 0.025f) pressed = true;   // thumb or fingertip of the other hand
                    }
                }
                yield return null;
            }
            if (keyGlint != null) Destroy(keyGlint);
            stuck.Stop();

            // 21: the fob clicks, and a car answers from somewhere far below.
            SetState("car key pressed");
            var fob = NewSource("Fob", PlayerLocal(), 0f);
            fob.PlayOneShot(FobClip, 0.8f);
            Haptics.Pulse(keyProp.HeldBy, 0.4f, 0.05f);
            yield return new WaitForSeconds(0.5f);
            var car = NewSource("Car Below", _doorBase - _doorInward * 9f + Vector3.down * 5f, 1f);
            car.maxDistance = 40f;
            var muffle = car.gameObject.AddComponent<AudioLowPassFilter>();
            muffle.cutoffFrequency = 2200f;   // through the building
            car.PlayOneShot(ChirpClip, 1f);
            Debug.Log($"{Tag} car chirped below, beyond the door");
            Destroy(car.gameObject, 3f);
            Destroy(fob.gameObject, 1f);
            yield return new WaitForSeconds(2f);
            yield return ToTheLift();
        }

        /// <summary>A small tag on the key ring: the level the car is on.</summary>
        void KeyTag(Transform keys)
        {
            var tag = MansionSequence.WorldCanvas("Key Tag", keys, new Vector3(0f, 0.004f, -0.066f), Quaternion.Euler(90f, 0f, 0f), new Vector2(300f, 300f), 0.0001f, out _);
            UiChild<Image>("Tag", tag, new Vector2(300f, 300f), Vector2.zero).color = new Color(0.93f, 0.9f, 0.8f, 1f);
            var t = MansionSequence.WorldText("B2", tag, new Vector2(300f, 300f), Vector2.zero, 190, new Color(0.1f, 0.1f, 0.12f));
            t.alignment = TextAnchor.MiddleCenter;
            t.fontStyle = FontStyle.Bold;
        }

        /// <summary>
        /// The lift arrives outside: its bell, and a line of light at the door. The player goes when they like,
        /// by walking up to the door, touching it, or pointing at it.
        /// </summary>
        IEnumerator ToTheLift()
        {
            SetState("lift at the door");
            var bell = ProceduralSfx.LiftBell();
            Vector3 middle = _doorBase + Vector3.up * 1.0f;
            Staging.PlayOnce(transform, bell, middle - _doorInward * 2f, 0.9f);
            if (_underDoor == null)
            {
                _underDoor = GlowStrip.UnderDoor(transform, _doorBase, _doorInward, _doorWidth, BandMaterial);
                _tokyoProps.Add(_underDoor.gameObject);
            }
            foreach (var p in _tokyoProps) if (p != null && p.name == "Hotel Door Knock") Destroy(p);   // now a touch opens it
            var touch = new GameObject("Hotel Door Touch");
            touch.transform.SetParent(transform, false);
            touch.transform.localPosition = middle;
            touch.transform.localRotation = Quaternion.LookRotation(_doorInward);
            _tokyoProps.Add(touch);
            var box = touch.AddComponent<BoxCollider>();
            box.size = new Vector3(0.95f, 2f, 0.14f);
            box.isTrigger = true;
            bool go = false;
            touch.AddComponent<Choosable>().Chosen = () => go = true;
            var stuck = StuckHelp.On(this);
            stuck.Watch(() => (touch != null ? touch.transform : null, bell));

            float at = 0f, level = 0f;
            while (!go)
            {
                _underDoor.Feet = null;
                _underDoor.Level = level = Mathf.MoveTowards(level, 0.8f, Time.deltaTime * 0.8f);
                Vector3 d = PlayerLocal() - _doorBase;
                var cam = Camera.main;
                bool facing = cam != null && Vector3.Dot(transform.InverseTransformDirection(cam.transform.forward), -_doorInward) > 0.6f;
                bool near = Mathf.Abs(Vector3.Dot(d, _doorInward)) < 0.9f && Mathf.Abs(Vector3.Dot(d, RoomGeometry.Along(_doorInward))) < 0.6f && facing;
                at = near ? at + Time.deltaTime : 0f;
                if (at > 1f) go = true;
                var grab = GrabInput.Instance;
                if (XRRig.XRActive && grab != null)
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 h = transform.InverseTransformPoint(grab.Fingertip((Hand)i)) - middle;
                        if (Mathf.Abs(Vector3.Dot(h, _doorInward)) < 0.1f && Mathf.Abs(Vector3.Dot(h, RoomGeometry.Along(_doorInward))) < 0.45f && Mathf.Abs(h.y) < 1f) go = true;
                    }
                yield return null;
            }
            stuck.Stop();
            Debug.Log($"{Tag} to the lift");
        }

        // ------------------------------------------------------------------ 22-25. the garage and the car

        bool _atGarage;
        GameObject _car;
        Vector3 _seat;
        bool _seatIsReal;

        IEnumerator Garage()
        {
            SetState("garage, level B2");
            var fx = ScreenFx.Instance;
            if (fx != null) yield return fx.Fade(0f, 1f, 1.2f);

            foreach (var p in _tokyoProps) if (p != null) Destroy(p);
            _tokyoProps.Clear();
            if (_virtualDoor != null) Destroy(_virtualDoor);
            if (City.Built) City.BuildGarage();
            PlaceCar(PlayerLocal());
            yield return new WaitForSeconds(1.2f);
            if (fx != null) yield return fx.Fade(1f, 0f, 1.4f);

            // The car answers the key again, right here this time: two flashes and a chirp.
            var chirp = NewSource("Car", _car.transform.localPosition + Vector3.up * 0.6f, 1f);
            chirp.PlayOneShot(ChirpClip, 1f);
            var lights = _car.GetComponentsInChildren<Transform>().Where(t => t.name == "Headlight").ToList();
            for (int i = 0; i < 2; i++)
            {
                foreach (var l in lights) l.localScale *= 1.8f;
                yield return new WaitForSeconds(0.18f);
                foreach (var l in lights) l.localScale /= 1.8f;
                yield return new WaitForSeconds(0.2f);
            }
            Destroy(chirp.gameObject, 2f);
            WakeDashboard();
        }

        /// <summary>
        /// Car around the player's seat (brief 3.3: a chair, else the sofa, else the bed; never a virtual
        /// seat: with none, the car goes where the player stands and they drive standing). It faces out
        /// through the first opened wall, toward the garage.
        /// </summary>
        void PlaceCar(Vector3 player)
        {
            RoomEntity seat = null;
            foreach (var label in new[] { "CHAIR", "SOFA", "BED" })
            {
                seat = Room.WithLabel(label).OrderBy(e => RoomGeometry.Flat(e.center - player).sqrMagnitude).FirstOrDefault();
                if (seat != null) break;
            }
            _seatIsReal = seat != null;
            _seat = seat != null ? new Vector3(seat.center.x, Room.FloorY, seat.center.z) : new Vector3(player.x, Room.FloorY, player.z);
            Vector3 fwd = City.Built ? RoomGeometry.DirOr(City.FrameRight, Vector3.forward) : RoomGeometry.DirOr(_seat - player, Vector3.forward);
            _car = Props.Spawn("open_car", transform, _seat, Quaternion.LookRotation(fwd));
            var button = _car.transform.Find("Model/StartButton");
            if (button != null)
            {
                var col = button.gameObject.AddComponent<SphereCollider>();
                col.radius = 1.5f;   // the button is 4 cm: a generous click target
                var c = button.gameObject.AddComponent<Choosable>();
                c.PulseOnHover = button;
                c.Chosen = () => _startPressed = true;
            }
            Debug.Log($"{Tag} car placed at the {(seat != null ? seat.label + " " + seat.id : "player (no chair, sofa or bed)")}, facing ({fwd.x:F2}, {fwd.z:F2})");
        }

        /// <summary>The dashboard lights up and START glows: the car says what it wants.</summary>
        void WakeDashboard()
        {
            var button = _car.transform.Find("Model/StartButton");
            Vector3 at = button != null ? button.position : _car.transform.TransformPoint(new Vector3(0f, 0.9f, 0.7f));
            var glow = new GameObject("Dashboard Light").AddComponent<Light>();
            glow.transform.SetParent(_car.transform, false);
            glow.transform.position = at + Vector3.up * 0.08f - _car.transform.forward * 0.12f;
            glow.type = LightType.Point;
            glow.range = 1.1f;
            glow.intensity = 0.9f;
            glow.color = new Color(0.55f, 0.8f, 1f);
            glow.shadows = LightShadows.None;
            _startGlow = Props.Spawn("glint", _car.transform, _car.transform.InverseTransformPoint(at), Quaternion.identity);
            var label = MansionSequence.WorldCanvas("Start Label", _car.transform, _car.transform.InverseTransformPoint(at) + new Vector3(0f, 0.045f, 0.01f), Quaternion.Euler(20f, 0f, 0f), new Vector2(900f, 300f), 0.0001f, out _);
            var t = MansionSequence.WorldText("START", label, new Vector2(900f, 300f), Vector2.zero, 200, new Color(1f, 0.45f, 0.3f));
            t.alignment = TextAnchor.MiddleCenter;
            t.fontStyle = FontStyle.Bold;
            StuckHelp.On(this).Watch(() => (_startGlow != null ? _startGlow.transform : null, FobClip));
        }

        GameObject _startGlow;
        bool _startPressed;

        IEnumerator Drive()
        {
            SetState("in the car: sit or press START");
            float standing = 0f, seatedFor = 0f, waited = 0f;
            var button = _car.transform.Find("Model/StartButton");
            while (!_startPressed)
            {
                Vector3 head = PlayerLocal();
                float h = head.y - Room.FloorY;
                standing = Mathf.Max(standing, h);
                bool near = RoomGeometry.Flat(head - _seat).magnitude < 0.7f;
                // Sitting: the head drops well below standing height, at the seat.
                if (XRRig.XRActive && _seatIsReal && near && standing > 1.3f && h < standing - 0.35f) seatedFor += Time.deltaTime; else seatedFor = 0f;
                if (seatedFor > 0.8f) { Debug.Log($"{Tag} player sat down ({h:F2} m, standing {standing:F2} m)"); break; }
                var grab = GrabInput.Instance;
                if (XRRig.XRActive && grab != null && button != null)
                    for (int i = 0; i < 2; i++)
                        if (Vector3.Distance(grab.Fingertip((Hand)i), button.position) < 0.04f) _startPressed = true;
                if (!XRRig.XRActive && Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame) _startPressed = true;
                Pulse(_startGlow);
                waited += Time.deltaTime;
                if (button == null && waited > 8f) { Debug.Log($"{Tag} car model has no StartButton: starting after 8 s"); _startPressed = true; }
                yield return null;
            }

            SetState("engine on");
            StuckHelp.On(this).Stop();
            var engine = NewSource("Engine", _seat + Vector3.up * 0.6f + _car.transform.localRotation * Vector3.forward * 1.6f, 0.8f);
            engine.PlayOneShot(EngineStartClip, 1f);
            Haptics.Pulse(Hand.Left, 0.5f, 0.4f);
            Haptics.Pulse(Hand.Right, 0.5f, 0.4f);
            yield return new WaitForSeconds(1.4f);
            engine.clip = EngineIdleClip;
            engine.loop = true;
            engine.volume = 0.7f;
            engine.Play();

            // "Driving": soft light bands slide overhead from front to back. Nothing else moves:
            // no world motion, no strobing (about one band a second, slow fade in and out).
            SetState("driving (light bands only)");
            Vector3 fwd = _car.transform.localRotation * Vector3.forward;
            var bands = new System.Collections.Generic.List<Transform>();
            var block = new MaterialPropertyBlock();
            int colourId = Shader.PropertyToID("_BaseColor");
            float next = 0f;
            for (float t = 0f; t < DriveSeconds; t += Time.deltaTime)
            {
                if (t >= next && t < DriveSeconds - 1.5f)
                {
                    bands.Add(Band(_seat + Vector3.up * 2.15f + fwd * 3f, fwd));
                    next = t + 1.1f;
                }
                for (int i = bands.Count - 1; i >= 0; i--)
                {
                    var b = bands[i];
                    b.localPosition -= fwd * 4.5f * Time.deltaTime;
                    float along = Vector3.Dot(b.localPosition - (_seat + Vector3.up * 2.15f), fwd);   // +3 .. -3
                    float a = Mathf.Clamp01(1f - Mathf.Abs(along) / 3f) * 0.22f;
                    var r = b.GetComponent<MeshRenderer>();
                    r.GetPropertyBlock(block);
                    block.SetColor(colourId, new Color(1f, 0.85f, 0.6f, a));
                    r.SetPropertyBlock(block);
                    if (along < -3f) { Destroy(b.gameObject); bands.RemoveAt(i); }
                }
                engine.pitch = 1f + 0.08f * Mathf.Sin(t * 0.7f);
                yield return null;
            }
            foreach (var b in bands) if (b != null) Destroy(b.gameObject);

            var fx = ScreenFx.Instance;
            if (fx != null) yield return fx.Fade(0f, 1f, 1.5f);
            engine.Stop();
            Destroy(engine.gameObject);
            Debug.Log($"{Tag} arrived at the mansion");
            yield return new WaitForSeconds(1f);
            if (Mansion != null)
            {
                // Still dark: the garage and car go, the mansion takes over (it fades in itself).
                if (_car != null) Destroy(_car);
                City.Teardown();
                Breacher.ClearAll();
                Mansion.Begin(_phone);
                yield break;
            }
            if (fx != null) yield return fx.Fade(1f, 0f, 1.5f);
        }

        /// <summary>A soft band of light, 2.6 x 0.5 m, lying flat overhead across the car.</summary>
        Transform Band(Vector3 localPos, Vector3 fwd)
        {
            var go = new GameObject("Light Band");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.LookRotation(Vector3.down, fwd);   // faces down at the driver
            var mesh = new Mesh { name = "Band" };
            mesh.vertices = new[] { new Vector3(-1.3f, -0.25f, 0f), new Vector3(1.3f, -0.25f, 0f), new Vector3(1.3f, 0.25f, 0f), new Vector3(-1.3f, 0.25f, 0f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = BandMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        /// <summary>
        /// Held up against the lit city, the envelope's paper shows a faint print of what was lying on it: the
        /// plan of the player's own room. Editor: hold H with the envelope in hand.
        /// </summary>
        IEnumerator PrintInThePaper(Transform envelope, HandProp prop)
        {
            var size = new Vector2(1500f, 1050f);
            var canvas = MansionSequence.WorldCanvas("Print", envelope, new Vector3(0f, 0.0062f, 0f), Quaternion.Euler(90f, 0f, 0f), size, 0.0001f, out var group);
            var ink = new Color(0.2f, 0.17f, 0.12f, 0.9f);
            Staging.DrawRoom(canvas, Room, PlayerLocal(), size, ink, ink, ink);
            group.alpha = 0f;
            bool told = false;
            float level = 0f;
            while (envelope != null)
            {
                bool lit = prop.Held && AgainstTheCity(envelope);
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (!XRRig.XRActive) lit = prop.Held && kb != null && kb.hKey.isPressed;
                level = Mathf.MoveTowards(level, lit ? 0.55f : 0f, Time.deltaTime * 0.7f);
                group.alpha = level;
                if (level > 0.5f && !told) { told = true; Debug.Log($"{Tag} envelope held to the light: the print shows"); }
                yield return null;
            }
        }

        /// <summary>Is this between the player's eyes and one of the open glass walls, near the eyes?</summary>
        bool AgainstTheCity(Transform paper)
        {
            var cam = Camera.main;
            if (cam == null || Breacher == null || Vector3.Distance(cam.transform.position, paper.position) > 0.7f) return false;
            Vector3 eye = transform.InverseTransformPoint(cam.transform.position), dir = (transform.InverseTransformPoint(paper.position) - eye).normalized;
            foreach (var o in Breacher.Openings)
            {
                float into = Vector3.Dot(dir, -o.Inward);
                if (o.Kind != "glass" || into < 0.2f) continue;
                Vector3 d = eye + dir * (Vector3.Dot(eye - o.Centre, o.Inward) / into) - o.Centre;
                if (Mathf.Abs(Vector3.Dot(d, RoomGeometry.Along(o.Inward))) < o.Width * 0.5f && Mathf.Abs(d.y) < o.Height * 0.5f) return true;
            }
            return false;
        }

        IEnumerator FollowEnvelope(Transform cards, Transform envelope)
        {
            while (cards != null && envelope != null)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    Vector3 up = Vector3.up;
                    cards.position = envelope.position + up * 0.12f;
                    Vector3 look = cards.position - cam.transform.position;
                    if (look.sqrMagnitude > 1e-4f) cards.rotation = Quaternion.LookRotation(look, up);
                }
                yield return null;
            }
        }

        static void Pulse(GameObject glint)
        {
            if (glint != null) glint.transform.localScale = Vector3.one * (0.6f + 0.7f * Mathf.Abs(Mathf.Sin(Time.time * 4f)));
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>A small printed card (12 x 16 cm) with a title, an optional photo box, and text.</summary>
        void Card(Transform parent, string title, string body, Vector3 offset, string photoLabel, bool pencil = false)
        {
            var go = new GameObject($"Card {title}", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = offset;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(1200f, 1600f);
            rt.localScale = Vector3.one * 0.0001f;
            var bg = UiChild<Image>("Paper", go.transform, new Vector2(1200f, 1600f), Vector2.zero);
            bg.color = new Color(0.93f, 0.91f, 0.86f, 1f);
            var head = UiChild<Text>("Title", go.transform, new Vector2(1080f, 180f), new Vector2(0f, 660f));
            Style(head, 120, FontStyle.Bold, new Color(0.6f, 0.05f, 0.05f));
            head.text = title;
            bool photo = photoLabel != null;
            float textY = 250f;
            if (photo)
            {
                var pic = UiChild<Image>("Photo", go.transform, new Vector2(700f, 620f), new Vector2(0f, 220f));
                pic.color = new Color(0.12f, 0.13f, 0.16f, 1f);
                var label = UiChild<Text>("Photo Label", pic.transform, new Vector2(680f, 600f), Vector2.zero);
                Style(label, 70, FontStyle.Italic, new Color(0.55f, 0.75f, 0.9f));
                label.alignment = TextAnchor.MiddleCenter;
                label.text = photoLabel;
                textY = -330f;
            }
            var text = UiChild<Text>("Body", go.transform, new Vector2(1080f, photo ? 560f : 1200f), new Vector2(0f, photo ? textY : -40f));
            Style(text, 88, FontStyle.Normal, new Color(0.08f, 0.08f, 0.1f));
            if (!pencil) { text.text = body; return; }
            text.enabled = false;
            Staging.RedPencil(go.transform, body, new Vector2(-520f, 420f), 1040f, 190);
            StartCoroutine(Staging.WhenRead(go.transform, () => PlayerDeeds.Handwriting("the envelope"), 0.9f));
        }

        static T UiChild<T>(string name, Transform parent, Vector2 size, Vector2 pos) where T : Graphic
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            var g = go.AddComponent<T>();
            g.raycastTarget = false;
            return g;
        }

        static void Style(Text t, int size, FontStyle style, Color colour)
        {
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size;
            t.fontStyle = style;
            t.color = colour;
            t.alignment = TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
        }

        void EnsurePhone(Vector3 player)
        {
            if (_phone != null) { _phone.Blocked = null; return; }
            var table = RoomPlan.Current != null && RoomPlan.Current.Room == Room ? RoomPlan.Current.MainSurface(PlayerLocal())
                : Room.Largest("TABLE") ?? Room.Furniture.Where(f => f.TopY - Room.FloorY < 1.2f).OrderByDescending(f => f.Footprint).FirstOrDefault();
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

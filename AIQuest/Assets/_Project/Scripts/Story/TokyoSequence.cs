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
    ///   18 a knock at the door (the real door if mapped, else a hotel door placed on a clear wall)
    ///   19 an envelope slides under it   20 inside: a photo of a mansion, its address, and a car key;
    ///      on the back: "Basement. Open the safe." (no code: the player works it out at the mansion)
    ///   21 pressing the key: a car chirps somewhere far below (the garage comes next)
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
        public AudioClip WhooshClip, KnockClip, SlideClip, FobClip, ChirpClip;

        public string State { get; private set; } = "idle";
        public bool Running { get; private set; }

        IRoomProvider _provider;
        RoomModel Room => _provider?.Room;
        PhoneProp _phone;
        Vector3 _doorBase, _doorInward;   // floor point at the door, and into the room
        GameObject _virtualDoor;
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
        public void Begin(PhoneProp phone)
        {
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
            while (Room == null) yield return null;

            yield return Travel();
            yield return Arrive();
            yield return Knock();
            yield return Envelope();
            SetState("done: car key pressed, the parking garage comes next (step 22, not built yet)");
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
            if (City.Built) yield return City.OpenGlass(Room, player, 3f);
            _phone.Show(Contact, LocalTime, "");
            _phone.AddMessage(Contact, $"Welcome to Tokyo. Room {RoomNumber}.");
            yield return new WaitForSeconds(2.5f);
            _phone.AddMessage(Contact, "Stay in the room. Someone will bring you what you need.");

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

        IEnumerator Knock()
        {
            SetState("knock at the door");
            var src = NewSource("Knock", _doorBase - _doorInward * 0.15f + Vector3.up * 1.3f, 1f);
            src.PlayOneShot(KnockClip, 1f);
            yield return new WaitForSeconds(KnockClip.length + 0.8f);
            _phone.AddMessage(Contact, "That's your contact. Don't open the door.");
            yield return new WaitForSeconds(2f);
            var steps = ProceduralSfx.Footstep(9);
            for (int i = 0; i < 3; i++)   // the contact bends down outside
            {
                src.transform.localPosition = _doorBase - _doorInward * 0.4f + Vector3.up * 0.1f;
                src.PlayOneShot(steps, 0.5f);
                yield return new WaitForSeconds(0.35f);
            }
            Destroy(src.gameObject, 2f);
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
            var glint = Props.Spawn("glint", env.transform, Vector3.up * 0.02f, Quaternion.identity);
            Debug.Log($"{Tag} envelope under the door");

            var prop = env.AddComponent<HandProp>();
            prop.Init(transform, to, lying);
            yield return new WaitForSeconds(1.5f);
            _phone.AddMessage(Contact, "Open it.");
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
            Card(reveal, PhotoTitle, Address, new Vector3(-0.068f, 0f, 0f), PhotoLabel);
            Card(reveal, BackTitle, BackNote, new Vector3(0.068f, 0f, 0f), null);
            StartCoroutine(FollowEnvelope(reveal, env.transform));
            string addr = Address.Replace("\n", ", "), note = BackNote.Replace("\n", " ");
            Debug.Log($"{Tag} envelope: photo of the house, address '{addr}', note '{note}', car key");

            var keyRest = to + Vector3.up * 0.01f;
            var keys = Props.Spawn("car_keys", transform, keyRest, Quaternion.LookRotation(along));
            var keyGlint = Props.Spawn("glint", keys.transform, Vector3.up * 0.02f, Quaternion.identity);
            var drop = NewSource("Keys", keyRest, 1f);
            drop.PlayOneShot(ProceduralSfx.Clunk(), 0.25f);
            Destroy(drop.gameObject, 2f);
            var keyProp = keys.AddComponent<HandProp>();
            keyProp.Init(transform, keyRest, Quaternion.LookRotation(along));
            keyProp.Blocked = prop.HeldBy;           // the other hand takes the key
            keyProp.EditorHoldPos = new Vector3(0.17f, -0.14f, 0.3f);
            keyProp.EditorHoldEuler = new Vector3(-60f, 0f, 0f);
            bool pressed = false;
            keyProp.ClickedWhileHeld += () => pressed = true;
            yield return new WaitForSeconds(2.5f);
            _phone.AddMessage(Contact, "The key is for your car. Press it.");

            while (!pressed)
            {
                if (!keyProp.Held) Pulse(keyGlint);
                else if (keyGlint != null) { Destroy(keyGlint); keyGlint = null; }
                if (keyProp.Held && XRRig.XRActive)
                {
                    var trigger = keyProp.HeldBy == Hand.Left ? _leftTrigger : _rightTrigger;
                    if (trigger.WasPressedThisFrame()) pressed = true;
                    var grab = GrabInput.Instance;
                    var button = keys.transform.Find("Model/Button");
                    if (grab != null && button != null)
                    {
                        var other = keyProp.HeldBy == Hand.Left ? Hand.Right : Hand.Left;
                        if (Vector3.Distance(grab.Anchor(other).position, button.position) < 0.03f) pressed = true;   // thumb or fingertip of the other hand
                    }
                }
                yield return null;
            }
            if (keyGlint != null) Destroy(keyGlint);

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
            yield return new WaitForSeconds(1.6f);
            _phone.AddMessage(Contact, "Your car is in the garage. Level B2. Go.");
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
        void Card(Transform parent, string title, string body, Vector3 offset, string photoLabel)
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
            text.text = body;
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
            var table = Room.Largest("TABLE") ?? Room.Furniture.Where(f => f.TopY - Room.FloorY < 1.2f).OrderByDescending(f => f.Footprint).FirstOrDefault();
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

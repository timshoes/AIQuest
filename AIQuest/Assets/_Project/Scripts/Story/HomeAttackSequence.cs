using System.Collections;
using System.Linq;
using Ri.AIQuest.Combat;
using Ri.AIQuest.Core;
using Ri.AIQuest.Room;
using Ri.AIQuest.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// SPAI, first story, steps 3-14 (Tim, 22 Dec): the home attack, in the player's real room.
    ///   3  the room is mapped; the player confirms it
    ///   4  the phone on the table rings          5  the player picks it up (hand or controller)
    ///   6  unlisted number: "Take cover."       7  someone runs past the window
    ///   8  a device clamps onto the farthest wall outside: three beeps, the blast, a hole, smoke,
    ///      ringing ears
    ///   9  the right controller flashes (or a gun glows on a surface): picking it up arms the player
    ///   10-11 ten infiltrators through the hole, the window and the door; gun and fists
    ///   13 "Are you alive?"  14 thumbs up -> "Get to Tokyo." with the boarding pass -> TokyoSequence
    /// Editor: T skips straight to Tokyo.
    /// Positions are local to this object, which sits at the room root (tracking space).
    /// </summary>
    public class HomeAttackSequence : MonoBehaviour
    {
        const string Tag = "[HomeAttack]";

        [Header("Scene wiring (set by AIQuest > Setup All)")]
        public RoomBootstrap Rooms;
        public Placeholders Props;
        public SpeechPanel Panel;
        public WallBreacher Breacher;
        public InfiltrationDirector Infiltration;
        public Gun Gun;
        public PlayerHealth Player;
        public Transform RightHand;
        public TokyoSequence Tokyo;
        public MansionSequence Mansion;

        [Header("Story")]
        public string Contact = "UNLISTED";
        public float BreachWidth = 1.1f;
        public float BreachHeight = 2.0f;

        [Header("Sounds (empty = synthesised placeholder)")]
        public AudioClip RingClip, MessageClip, FootstepClip, ClunkClip, BeepClip, ExplosionClip, RingingClip;

        public string State { get; private set; } = "loading";

        IRoomProvider _provider;
        RoomModel Room => _provider?.Room;
        PhoneProp _phone;
        RoomEntity _phoneTable;
        AudioClip _clatter;

        void Awake()
        {
            if (Rooms != null) Rooms.ProviderChosen += p => _provider = p;
        }

        IEnumerator Start()
        {
            if (RingClip == null) RingClip = ProceduralSfx.PhoneRing();
            if (MessageClip == null) MessageClip = ProceduralSfx.MessageTone();
            if (FootstepClip == null) FootstepClip = ProceduralSfx.Footstep(3);
            if (ClunkClip == null) ClunkClip = ProceduralSfx.Clunk();
            if (BeepClip == null) BeepClip = ProceduralSfx.Beep();
            if (ExplosionClip == null) ExplosionClip = ProceduralSfx.Explosion();
            if (RingingClip == null) RingingClip = ProceduralSfx.EarRinging();
            if (Panel != null) Panel.gameObject.SetActive(false);

            PlayerDeeds.Reset();
            yield return FreerStory.Load();
            SetState("waiting for room");
            while (Room == null) yield return null;
            Debug.Log($"{Tag} room ready: {Room.Summary()}");

            yield return ConfirmRoom();
            yield return PhoneRings();
            yield return TakeCover();
            yield return RunnerAtWindow();
            yield return Breach();
            yield return FindTheGun();
            yield return Fight();
            yield return AreYouAlive();
            SetState("done: boarding pass accepted, on to Tokyo");
            if (Tokyo != null) Tokyo.Begin(_phone);
        }

        /// <summary>Editor only: T jumps straight to Tokyo, G to the Tokyo garage, M, K and B to the mansion's front door, gallery and basement, from any point of the home attack.</summary>
        void Update()
        {
            if (XRRig.XRActive || Keyboard.current == null) return;
            bool toTokyo = Keyboard.current.tKey.wasPressedThisFrame, toGarage = Keyboard.current.gKey.wasPressedThisFrame;
            var kb = Keyboard.current;
            string mansionRoom = kb.mKey.wasPressedThisFrame ? "front_door" : kb.kKey.wasPressedThisFrame ? "gallery" : kb.bKey.wasPressedThisFrame ? "basement" : null;
            bool toMansion = mansionRoom != null;
            if (toMansion && Mansion != null && !Mansion.Running && Room != null)
            {
                Debug.Log($"{Tag} Editor shortcut: skipping to the mansion ({mansionRoom}) from '{State}'");
                StopAllCoroutines();
                StuckHelp.On(this).Stop();
                if (Panel != null) Panel.Hide();
                if (_phone != null) { _phone.Ring(false); _phone.ClearButtons(); }
                if (Infiltration != null) Infiltration.Abort();
                if (Breacher != null) Breacher.ClearAll();
                if (Gun != null) Gun.Holster();
                if (Tokyo != null) { Tokyo.StopAllCoroutines(); StuckHelp.On(Tokyo).Stop(); if (Tokyo.City != null) Tokyo.City.Teardown(); }
                SetState("skipped to the mansion");
                Mansion.Begin(_phone, mansionRoom);
                return;
            }
            if (!toTokyo && !toGarage) return;
            if (Tokyo == null || Tokyo.Running || Room == null) return;
            Debug.Log($"{Tag} Editor shortcut {(toGarage ? "G" : "T")}: skipping to {(toGarage ? "the Tokyo garage" : "Tokyo")} from '{State}'");
            StopAllCoroutines();
            StuckHelp.On(this).Stop();
            if (Panel != null) Panel.Hide();
            if (_phone != null) { _phone.Ring(false); _phone.ClearButtons(); }
            SetState("skipped to Tokyo");
            Tokyo.Begin(_phone, toGarage);
        }

        void SetState(string s)
        {
            State = s;
            Debug.Log($"{Tag} state -> {s}");
        }

        // ------------------------------------------------------------------ 3. the room

        IEnumerator ConfirmRoom()
        {
            SetState("confirm room");
            int walls = Room.WithLabel("WALL").Count();
            int furniture = Room.Furniture.Count();
            bool door = Room.WithLabel("DOOR").Any(), window = Room.WithLabel("WINDOW").Any();
            string line = $"Your room is mapped: {walls} walls and {furniture} pieces of furniture" +
                          (door ? ", a door" : "") + (window ? ", a window" : "") +
                          (Room.simulated ? ". (Simulated room.)" : ".") + " Is this the room you are standing in?";
            PlaceInFront(Panel.transform, 1.3f, -0.05f);
            int pick = -1;
            yield return Panel.Ask("SPAI", line, new[] { "Yes, start", "No, this is not my room" }, i => pick = i);
            while (pick < 0) yield return null;
            if (pick == 1)
            {
                Debug.Log($"{Tag} player says the room is wrong");
                pick = -1;
                yield return Panel.Ask("SPAI", "Run the headset's space setup again (PICO: Settings > Boundary / Space), then come back and start.", new[] { "Start anyway" }, i => pick = i);
                while (pick < 0) yield return null;
            }
            Panel.Hide();
            yield return new WaitForSeconds(2f);
        }

        // ------------------------------------------------------------------ 4-6. the phone

        IEnumerator PhoneRings()
        {
            SetState("phone rings");
            Vector3 player = PlayerLocal();
            _phoneTable = RoomPlan.Current != null && RoomPlan.Current.Room == Room ? RoomPlan.Current.MainSurface(player)
                : Room.Largest("TABLE") ?? Room.Furniture.Where(f => f.TopY - Room.FloorY < 1.2f).OrderByDescending(f => f.Footprint).FirstOrDefault();
            Vector3 spot = _phoneTable != null
                ? new Vector3(_phoneTable.center.x, _phoneTable.TopY, _phoneTable.center.z) + RoomGeometry.DirOr(player - _phoneTable.center, Vector3.back) * Mathf.Min(0.15f, _phoneTable.size.z * 0.25f)
                : new Vector3(player.x, Room.FloorY, player.z) + Vector3.forward;
            // Lying with its top pointing away from the player, so the screen reads the right way up.
            Quaternion rot = Quaternion.LookRotation(RoomGeometry.DirOr(spot - player, Vector3.forward));
            var go = Props.Spawn("phone", transform, spot, rot);
            _phone = go.AddComponent<PhoneProp>();
            _phone.RingClip = RingClip;
            _phone.MessageClip = MessageClip;
            _phone.Init(transform, spot, rot);
            _phone.Show(Contact, "INCOMING", "");
            _phone.Moment(1, Contact);
            _phone.Ring(true);
            Debug.Log($"{Tag} phone ringing on the {_phoneTable?.label ?? "floor"}");
            while (!_phone.Held) yield return null;
        }

        IEnumerator TakeCover()
        {
            SetState("take cover");
            _phone.Show(Contact, "", "");
            yield return new WaitForSeconds(0.6f);
            _phone.Continue(Contact, "Take cover.");
            yield return new WaitForSeconds(3f);
        }

        // ------------------------------------------------------------------ 7. someone at the window

        IEnumerator RunnerAtWindow()
        {
            SetState("runner at the window");
            Vector3 player = PlayerLocal();
            var window = Room.WithLabel("WINDOW").OrderByDescending(e => e.size.x * e.size.y).FirstOrDefault();
            if (window == null)
            {
                var wall = Room.WithLabel("WALL").OrderByDescending(w => RoomGeometry.Flat(w.center - player).sqrMagnitude).FirstOrDefault();
                if (wall != null) yield return RunningFootstepsBehind(wall, 2.2f);
                Debug.LogWarning($"{Tag} no WINDOW in the room data: footsteps run past outside instead");
                yield return new WaitForSeconds(1.5f);
                yield break;
            }
            Vector3 inward = RoomGeometry.InwardNormal(Room, window, player);
            Vector3 along = RoomGeometry.Along(inward);
            float half = Mathf.Max(0.3f, Mathf.Max(window.size.x, window.size.z) * 0.5f);
            Vector3 c = window.center + inward * 0.04f;
            c.y = window.center.y + window.size.y * 0.5f - 2.0f;
            var shadow = Props.Spawn("intruder_shadow", transform, c - along * half, Quaternion.LookRotation(-inward));
            var renderers = shadow.GetComponentsInChildren<Renderer>();
            var block = new MaterialPropertyBlock();
            int dissolveId = Shader.PropertyToID("_Dissolve");
            StartCoroutine(RunningFootstepsBehind(window, 1.3f));
            float dur = 1.3f;   // running, not walking
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float u = t / dur;
                shadow.transform.localPosition = Vector3.Lerp(c - along * half * 0.85f, c + along * half * 0.85f, u) + Vector3.up * Mathf.Abs(Mathf.Sin(u * 14f)) * 0.04f;
                float d = 1f - Mathf.Clamp01(Mathf.Min(u, 1f - u) * 6f);
                foreach (var r in renderers) { r.GetPropertyBlock(block); block.SetFloat(dissolveId, d); r.SetPropertyBlock(block); }
                yield return null;
            }
            Destroy(shadow);
            Debug.Log($"{Tag} runner crossed the WINDOW");
            yield return new WaitForSeconds(2f);
        }

        IEnumerator RunningFootstepsBehind(RoomEntity onWall, float seconds)
        {
            Vector3 inward = RoomGeometry.InwardNormal(Room, onWall, PlayerLocal());
            Vector3 along = RoomGeometry.Along(inward);
            Vector3 behind = new Vector3(onWall.center.x, Room.FloorY + 0.1f, onWall.center.z) - inward * 1.2f;
            var src = NewSource("Running", behind);
            int steps = Mathf.Max(4, Mathf.RoundToInt(seconds / 0.3f));
            for (int i = 0; i < steps; i++)
            {
                src.transform.localPosition = behind + along * Mathf.Lerp(-2f, 2f, i / (float)(steps - 1));
                src.pitch = 1.05f + 0.1f * Mathf.PerlinNoise(i * 0.9f, 0.1f);
                src.PlayOneShot(FootstepClip, 0.8f);
                yield return new WaitForSeconds(seconds / steps);
            }
            Destroy(src.gameObject, 1f);
        }

        // ------------------------------------------------------------------ 8. the breach

        IEnumerator Breach()
        {
            SetState("breach");
            Vector3 player = PlayerLocal();
            if (!PickBreach(player, out var wall, out var centre, out var inward))
            {
                Debug.LogWarning($"{Tag} no WALL in the room data: no breach");
                yield break;
            }
            Vector3 outside = centre - inward * 0.3f;
            var src = NewSource("Device", outside);
            src.PlayOneShot(ClunkClip, 1f);
            Debug.Log($"{Tag} device placed on the far side of the wall at ({centre.x:F2}, {centre.y:F2}, {centre.z:F2})");
            yield return new WaitForSeconds(1.6f);
            for (int i = 0; i < 3; i++)
            {
                src.pitch = 1f + i * 0.08f;
                src.PlayOneShot(BeepClip, 0.9f);
                yield return new WaitForSeconds(i < 2 ? 0.9f : 0.6f);
            }
            src.pitch = 1f;
            src.PlayOneShot(ExplosionClip, 1f);
            Breacher.Blast(centre, inward, BreachWidth, BreachHeight, Room.FloorY);
            var fx = ScreenFx.Instance;
            if (fx != null) { fx.BlastFlash(); fx.Deafen(RingingClip, 6f); }
            Haptics.Pulse(Hand.Left, 1f, 0.5f);
            Haptics.Pulse(Hand.Right, 1f, 0.5f);
            Destroy(src.gameObject, ExplosionClip.length + 0.5f);
            Debug.Log($"{Tag} BREACH in the {wall.label} {RoomGeometry.Flat(wall.center - player).magnitude:F1} m from the player");
            yield return new WaitForSeconds(2.5f);
        }

        /// <summary>
        /// The farthest wall with a clear stretch about 1 m wide and open floor in front of it,
        /// away from doors, windows and the TV; otherwise the next farthest; otherwise the farthest.
        /// </summary>
        bool PickBreach(Vector3 player, out RoomEntity wall, out Vector3 centre, out Vector3 inward)
        {
            float floor = Room.FloorY;
            var walls = Room.WithLabel("WALL").OrderByDescending(w => RoomGeometry.Flat(w.center - player).sqrMagnitude).ToList();
            var fixtures = Room.entities.Where(e => e.IsVertical && e.label != "WALL").ToList();
            wall = null; centre = Vector3.zero; inward = Vector3.forward;
            if (walls.Count == 0) return false;
            float[] offsets = { 0f, 0.25f, -0.25f, 0.5f, -0.5f, 0.75f, -0.75f, 1f, -1f };
            foreach (var w in walls)
            {
                Vector3 n = RoomGeometry.InwardNormal(Room, w, player);
                Vector3 along = RoomGeometry.Along(n);
                float room = RoomGeometry.HalfWidth(w) - BreachWidth * 0.5f - 0.2f;
                if (room < 0f) continue;
                foreach (var o in offsets)
                {
                    Vector3 p = w.center + along * (o * room);
                    p.y = floor + BreachHeight * 0.5f - 0.08f;
                    Vector3 front = new Vector3(p.x, floor, p.z) + n * 0.8f;
                    if (!RoomGeometry.FloorClear(Room, front, 0.5f)) continue;
                    if (!RoomGeometry.FloorClear(Room, new Vector3(p.x, floor, p.z) + n * 0.3f, 0.35f)) continue;
                    bool nearFixture = fixtures.Any(f => RoomGeometry.HostWall(Room, f, player) == w &&
                        Mathf.Abs(Vector3.Dot(f.center - p, along)) < Mathf.Max(f.size.x, f.size.z) * 0.5f + BreachWidth * 0.5f + 0.15f);
                    if (nearFixture) continue;
                    wall = w; centre = p; inward = n;
                    return true;
                }
            }
            wall = walls[0];
            inward = RoomGeometry.InwardNormal(Room, wall, player);
            centre = wall.center;
            centre.y = floor + BreachHeight * 0.5f - 0.08f;
            Debug.LogWarning($"{Tag} no clear stretch on any wall: breaching the middle of the farthest wall");
            return true;
        }

        // ------------------------------------------------------------------ 9. the gun

        IEnumerator FindTheGun()
        {
            SetState("find the gun");
            _phone.Blocked = Hand.Right;
            Vector3 player = PlayerLocal();
            bool xr = XRRig.XRActive;
            var grab = GrabInput.Instance;

            // The virtual gun glows on a surface (always in the Editor; in the headset it is the
            // fallback when the right controller is not being tracked where it lies).
            var surface = GunSurface(player);
            Vector3 spot = surface != null ? new Vector3(surface.center.x, surface.TopY + 0.02f, surface.center.z) : new Vector3(player.x, Room.FloorY + 0.02f, player.z) + Vector3.forward;
            var gun = Props.Spawn("pistol", transform, spot, Quaternion.Euler(0f, Random.Range(0f, 360f), 90f), pickable: true);
            // The room shows it, not the phone: the smoke draws back from it, it rocks to rest with a
            // clatter, and then it catches the light.
            Breacher.ThinSmoke(spot, 0.6f, 14f);
            Staging.PlayOnce(transform, _clatter = _clatter != null ? _clatter : ProceduralSfx.Clatter(), spot, 1f);
            GameObject glint = null;
            float since = 0f;
            bool taken = false;
            var pick = gun.AddComponent<Choosable>();
            pick.PulseOnHover = gun.transform.Find("Model");
            pick.Chosen = () => taken = true;
            Debug.Log($"{Tag} gun glowing on the {surface?.label ?? "floor"}");

            // The right controller itself flashes: picking it up (grip) makes it the gun.
            GameObject beacon = null;
            if (xr && RightHand != null) beacon = Props.Spawn("glint", RightHand, Vector3.zero, Quaternion.identity);

            bool viaController = false;
            var stuck = StuckHelp.On(this);
            stuck.Watch(() => (gun != null ? gun.transform : null, _clatter));
            while (!taken)
            {
                since += Time.deltaTime;
                if (glint == null && since > 1.6f) glint = Props.Spawn("glint", gun.transform, Vector3.zero, Quaternion.identity);
                float s = 0.6f + 0.7f * Mathf.Abs(Mathf.Sin(Time.time * 4f));
                if (glint != null) glint.transform.localScale = Vector3.one * s;
                if (beacon != null)
                {
                    bool tracked = grab != null && grab.ControllerTracked(Hand.Right);
                    beacon.SetActive(tracked);
                    beacon.transform.localScale = Vector3.one * s * 1.4f;
                }
                if (xr && grab != null)
                {
                    bool phoneInRight = _phone.Held && _phone.HeldBy == Hand.Right;
                    if (grab.GrabStarted(Hand.Right) && !phoneInRight)
                    {
                        float d = Vector3.Distance(grab.Anchor(Hand.Right).position, gun.transform.position);
                        if (d < 0.25f) taken = true;                                       // grabbed the glowing gun
                        else if (grab.ControllerTracked(Hand.Right)) { taken = true; viaController = true; }   // picked up the flashing controller
                    }
                }
                yield return null;
            }
            stuck.Stop();
            if (beacon != null) Destroy(beacon);
            if (glint != null) Destroy(glint);

            Transform hand = xr && RightHand != null ? RightHand : Camera.main.transform;
            Gun.Arm(gun, hand, xr);
            var marker = RightHand != null ? RightHand.Find("Marker") : null;
            if (marker != null) marker.gameObject.SetActive(false);
            Debug.Log($"{Tag} armed via {(xr ? (viaController ? "the flashing controller" : "the glowing gun") : "Editor click")}");
            yield return new WaitForSeconds(1f);
        }

        RoomEntity GunSurface(Vector3 player)
        {
            float floor = Room.FloorY;
            var candidates = Room.Furniture.Where(e => e.TopY - floor > 0.35f && e.TopY - floor < 1.3f && e != _phoneTable).ToList();
            string[] preferred = { "CABINET", "TABLE", "SHELF", "DESK", "BED", "SOFA" };
            foreach (var label in preferred)
            {
                var hit = candidates.Where(e => e.label == label).OrderBy(e => RoomGeometry.Flat(e.center - player).sqrMagnitude).FirstOrDefault();
                if (hit != null) return hit;
            }
            return candidates.OrderBy(e => RoomGeometry.Flat(e.center - player).sqrMagnitude).FirstOrDefault() ?? _phoneTable;
        }

        // ------------------------------------------------------------------ 10-11. the fight

        IEnumerator Fight()
        {
            SetState("infiltration");
            var tenth = FreerStory.Current.tenth_man;
            Infiltration.TenthWave = tenth.wave;
            Infiltration.TenthLeaveSeconds = tenth.leave_seconds;
            Infiltration.TenthDistance = tenth.min_distance;
            Infiltration.TenthSpared += () => { if (PlayerDeeds.TenthMan == "") PlayerDeeds.SetTenthMan("spared"); };
            Infiltration.TenthDown += body => { PlayerDeeds.SetTenthMan("shot"); StartCoroutine(OrderCard(body)); };
            yield return Infiltration.Run(Room);
            Debug.Log($"{Tag} room cleared: {Infiltration.Defeated} infiltrators, {Gun.Shots} shots, {Player?.Knockdowns ?? 0} knockdowns");
            StartCoroutine(EmptyRadios());
            yield return new WaitForSeconds(5f);   // quiet, before anything asks for the player
        }

        /// <summary>The others can be searched too: each has a radio, and there is nobody on it.</summary>
        IEnumerator EmptyRadios()
        {
            var hiss = ProceduralSfx.EmptyRadio();
            var chests = new System.Collections.Generic.List<(Transform t, System.Action search)>();
            foreach (var body in Infiltration.Bodies)
            {
                if (body == null || body.HoldsFire) continue;
                while (body != null && !body.AtRest) yield return null;
                if (body == null) continue;
                var chest = new GameObject("Radio").transform;
                chest.SetParent(Infiltration.transform, false);
                chest.position = body.ChestPosition;
                Infiltration.Extras.Add(chest.gameObject);
                float next = 0f;
                System.Action search = () =>
                {
                    if (Time.time < next) return;
                    next = Time.time + 2.5f;
                    Staging.PlayOnce(chest, hiss, Vector3.zero, 0.6f);
                    Debug.Log($"{Tag} searched one of them: an empty radio");
                };
                chests.Add((chest, search));
                if (XRRig.XRActive) continue;
                var ball = chest.gameObject.AddComponent<SphereCollider>();
                ball.radius = 0.2f;
                ball.isTrigger = true;
                chest.gameObject.AddComponent<Choosable>().Chosen = search;
            }
            var grab = GrabInput.Instance;
            while (XRRig.XRActive && grab != null && chests.Exists(c => c.t != null))
            {
                foreach (var c in chests)
                    for (int i = 0; i < 2 && c.t != null; i++)
                        if (Vector3.Distance(grab.Anchor((Hand)i).position, c.t.position) < 0.2f) c.search();
                yield return null;
            }
        }

        /// <summary>
        /// The man with the red tape carries a folded card. Once nobody is standing, a corner of it shows at his
        /// chest: reach there (Editor: click him) and it comes out. Nothing points the player to it.
        /// </summary>
        IEnumerator OrderCard(Infiltrator body)
        {
            while (body != null && !(body.AtRest && Infiltration.Quiet)) yield return null;
            if (body == null) yield break;
            var space = Infiltration.transform;
            Vector3 chest = space.InverseTransformPoint(body.ChestPosition), player = PlayerLocal();
            Vector3 spot = chest + Vector3.up * 0.15f;
            Quaternion lying = Quaternion.LookRotation(RoomGeometry.DirOr(chest - player, Vector3.forward));   // reads from where the player is

            var corner = Props.Spawn("order_card", space, chest + Vector3.up * 0.1f, lying * Quaternion.Euler(-35f, 20f, 0f));
            var box = corner.AddComponent<SphereCollider>();
            box.radius = 0.22f;
            box.isTrigger = true;
            bool found = false;
            corner.AddComponent<Choosable>().Chosen = () => found = true;
            Infiltration.Extras.Add(corner);
            Debug.Log($"{Tag} something at his chest: a folded card can be found");
            while (!found && corner != null)
            {
                var grab = GrabInput.Instance;
                if (XRRig.XRActive && grab != null)
                    for (int i = 0; i < 2; i++)
                        if (Vector3.Distance(grab.Fingertip((Hand)i), corner.transform.position) < 0.14f || Vector3.Distance(grab.Anchor((Hand)i).position, corner.transform.position) < 0.14f) found = true;
                yield return null;
            }
            if (corner == null) yield break;
            Destroy(corner);
            Staging.PlayOnce(space, ProceduralSfx.PaperSlide(), spot, 0.8f);
            var card = Props.Spawn("order_card", space, spot, lying);
            Infiltration.Extras.Add(card);
            // Text reads from the canvas's -forward side, so forward points down into the card.
            var canvas = MansionSequence.WorldCanvas("Order", card.transform, new Vector3(0f, 0.003f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector2(1200f, 850f), 0.000125f, out _);
            Staging.RedPencil(canvas, FreerStory.Current.tenth_man.order_card, new Vector2(-530f, 370f), 1060f, 125);
            // Someone counted the men, and wondered about the tenth.
            Staging.RedCount(Staging.Back("Order Back", card.transform, 0.0025f, new Vector2(1200f, 850f), 0.000125f), FreerStory.Current.tenth_man.order_card_strokes, 170f);
            var prop = card.AddComponent<HandProp>();
            prop.Init(space, spot, lying);
            prop.HalfWidth = 0.075f;
            if (Gun != null && Gun.Armed) prop.Blocked = Hand.Right;
            prop.ClickedWhileHeld += prop.PutDown;
            Debug.Log($"{Tag} order card found");
        }

        // ------------------------------------------------------------------ 13-14. are you alive?

        IEnumerator AreYouAlive()
        {
            SetState("are you alive");
            _phone.Blocked = null;   // either hand may pick it up now (the gun hand can hold it too)
            _phone.Moment(2, Contact, "Are you alive?");
            if (!_phone.Held) _phone.Ring(true);
            bool ok = false;
            _phone.AddButton("THUMBS UP", "button", () => ok = true);
            while (!ok) yield return null;
            _phone.Ring(false);
            _phone.ClearButtons();
            _phone.Echo("(thumbs up)");
            yield return new WaitForSeconds(1.2f);

            SetState("get to Tokyo");
            _phone.Moment(3, Contact, "Get to Tokyo.");
            bool ticket = false;
            // The booking date is on the ticket for anyone who looks: from the device's own calendar.
            string issued = System.DateTime.Now.AddDays(-FreerStory.Current.ticket.issued_days_before).ToString("dd MMM yyyy", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
            string pass = $"BOARDING PASS\nTOKYO HANEDA  ·  SP 025\nSEAT 2A  ·  TONIGHT 23:40\nISSUED {issued}";
            _phone.AddButton(pass, "ticket", () => ticket = true);
            while (!ticket) yield return null;
            _phone.ClearButtons();
            _phone.TicketOpened += () => PlayerDeeds.Set("ticket_date");
            _phone.KeepTicket(pass.Replace("\n", "\n\n"), ProceduralSfx.Stamp());
            Debug.Log($"{Tag} ticket accepted (issued {issued})");
            yield return new WaitForSeconds(2.4f);
        }

        // ------------------------------------------------------------------ helpers

        void PlaceInFront(Transform t, float distance, float drop)
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            t.position = cam.transform.position + fwd * distance + Vector3.up * (0.35f + drop);
            t.rotation = Quaternion.LookRotation(fwd, Vector3.up);
        }

        AudioSource NewSource(string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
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

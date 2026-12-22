using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ri.AIQuest.Room;
using Ri.AIQuest.Story;
using Ri.AIQuest.World;
using UnityEngine;

namespace Ri.AIQuest.Combat
{
    /// <summary>
    /// Runs the infiltration in waves (default 2, 3, 3, 2 = 10), at most three standing at once.
    /// Each wave names its entrances: "breach", "window", "door". A window or door opens the first
    /// time someone comes through it (glass breaks, door bursts). With no WINDOW or DOOR in the room
    /// data, they come through the breach, or step out from behind the largest furniture.
    /// The game owns the count and the win; nothing here is decided by the LLM.
    /// </summary>
    public class InfiltrationDirector : MonoBehaviour
    {
        const string Tag = "[Combat]";

        [Serializable]
        public class Wave
        {
            public string[] Entrances = { "breach" };
            public int Count = 2;
            [Tooltip("How many of this wave fight hand to hand (the rest shoot from cover).")]
            public int Melee = 0;
        }

        public Wave[] Waves =
        {
            new Wave { Entrances = new[] { "breach" }, Count = 2 },
            new Wave { Entrances = new[] { "breach", "window" }, Count = 3 },
            new Wave { Entrances = new[] { "door", "window" }, Count = 3, Melee = 1 },
            new Wave { Entrances = new[] { "door", "breach" }, Count = 2, Melee = 2 },
        };
        public int MaxStanding = 3;
        public float SpawnGap = 1.6f;
        public float WaveGap = 3f;

        [Header("The one who doesn't fire: first man of this wave (0 = nobody)")]
        public int TenthWave = 3;
        public float TenthLeaveSeconds = 12f;
        public float TenthDistance = 2.5f;

        public Placeholders Props;
        public WallBreacher Breacher;
        public Material ProjectileMaterial;
        public AudioClip GlassClip, DoorClip, HitClip, FireClip, SwingClip, WarnClip, StepClip;

        public int Defeated { get; private set; }
        public int Total => Waves.Sum(w => w.Count);
        public bool Done { get; private set; }
        public event Action<int, int> Progress;   // defeated, total

        /// <summary>He was shot or knocked down (his body), or he got out.</summary>
        public event Action<Infiltrator> TenthDown;
        public event Action TenthSpared;
        /// <summary>Everyone who fell and still lies here.</summary>
        public IReadOnlyList<Infiltrator> Bodies => _bodies;
        /// <summary>Things that belong with the bodies and go when they go.</summary>
        public readonly List<GameObject> Extras = new List<GameObject>();
        public bool Quiet => _alive.Count == 0;   // nobody standing
        Infiltrator _tenth, _visitor;

        // How the home fight went (SPAI talks about it later). Furniture the attackers hid behind, by label.
        public int Hits { get; private set; }
        public int Punches { get; private set; }
        public float FightSeconds { get; private set; }
        public readonly List<string> CoverUsed = new List<string>();

        // A side fight (the mansion guards): own entrances and count; never touches the home numbers above.
        bool _side, _noCover;
        int _sideDefeated;
        Dictionary<string, KeyValuePair<Vector3, Vector3>> _custom;   // kind -> outside, inside

        RoomModel _room;
        FightField _field;
        List<Infiltrator> _alive = new List<Infiltrator>();
        readonly List<Infiltrator> _bodies = new List<Infiltrator>();   // stay where they fell until the scene changes

        /// <summary>Where each infiltrator came in (room-local, inside point), for the room miniature later in the story.</summary>
        public readonly List<KeyValuePair<string, Vector3>> Entries = new List<KeyValuePair<string, Vector3>>();
        readonly List<Vector3> _taken = new List<Vector3>();   // hide points in use (spots are recomputed each time)
        readonly Dictionary<Infiltrator, Vector3> _coverOf = new Dictionary<Infiltrator, Vector3>();
        readonly Dictionary<string, WallBreacher.Opening> _opened = new Dictionary<string, WallBreacher.Opening>();
        int _spawned;

        void Awake()
        {
            if (GlassClip == null) GlassClip = ProceduralSfx.GlassShatter();
            if (DoorClip == null) DoorClip = ProceduralSfx.Thud();
            if (HitClip == null) HitClip = ProceduralSfx.Hit();
            if (StepClip == null) StepClip = ProceduralSfx.Footstep(5);
            if (FireClip == null) FireClip = ProceduralSfx.Gunshot();
            if (SwingClip == null) SwingClip = ProceduralSfx.Punch();
            if (WarnClip == null) WarnClip = ProceduralSfx.FobClick();
        }

        /// <summary>Removes everyone still standing (used when the Editor skips ahead to Tokyo).</summary>
        public void Abort()
        {
            foreach (var inf in _alive) if (inf != null) Destroy(inf.gameObject);
            _alive.Clear();
            ClearBodies();
            _side = false;
            _custom = null;
            Done = true;
            Debug.Log("[Combat] infiltration aborted");
        }

        /// <summary>Takes the fallen away. Call it while the screen is dark, between scenes.</summary>
        public void ClearBodies()
        {
            if (_bodies.Count > 0) Debug.Log($"{Tag} {_bodies.Count} bodies cleared");
            foreach (var b in _bodies) if (b != null) Destroy(b.gameObject);
            _bodies.Clear();
            foreach (var x in Extras) if (x != null) Destroy(x);
            Extras.Clear();
            if (_tenth != null) Destroy(_tenth.gameObject);
            if (_visitor != null) Destroy(_visitor.gameObject);
            if (RoomFx.Instance != null) RoomFx.Instance.Clear();
        }

        void PrepareField(RoomModel room, bool handToHand)
        {
            _field = new FightField
            {
                Room = room,
                Path = new RoomPath(room),
                Fall = new FallSpace(room, InOpening),
                HandToHand = handToHand,
                Cover = CoverFor,
            };
            _alive = _field.Standing;
            _taken.Clear();
            _coverOf.Clear();
        }

        /// <summary>Is this point (room space) in a hole, window or door that is open? Falling bodies pass through there.</summary>
        bool InOpening(Vector3 p)
        {
            foreach (var o in Breacher.Openings)
            {
                Vector3 d = p - o.Centre;
                if (Mathf.Abs(Vector3.Dot(d, RoomGeometry.Along(o.Inward))) < o.Width * 0.5f && Mathf.Abs(d.y) < o.Height * 0.5f && Mathf.Abs(Vector3.Dot(d, o.Inward)) < 1f) return true;
            }
            return false;
        }

        /// <summary>Where someone should hide now that the player may have moved: the same place if it still hides him, else the nearest free one.</summary>
        HidingSpot CoverFor(Infiltrator who, bool change)
        {
            if (_side && _noCover) return null;
            Vector3 player = PlayerLocal();
            if (_coverOf.TryGetValue(who, out var mine)) { _taken.Remove(mine); _coverOf.Remove(who); }
            var spots = HidingSpots.Find(_room, player).Where(s => !Taken(s.Hide) && RoomGeometry.Flat(s.Hide - player).magnitude > 1.8f).ToList();
            bool Same(HidingSpot s) => who.CoverSpot != null && RoomGeometry.Flat(s.Hide - who.CoverSpot.Hide).magnitude < 0.3f;
            var pick = change ? null : spots.FirstOrDefault(Same);
            if (pick == null) pick = spots.Where(s => !Same(s)).OrderBy(s => RoomGeometry.Flat(s.Hide - who.Feet).magnitude).FirstOrDefault() ?? spots.FirstOrDefault();
            if (pick == null) return null;
            if (!Same(pick)) Debug.Log($"{Tag} {who.name} moves to cover behind {pick.Cover.label}");
            _taken.Add(pick.Hide);
            _coverOf[who] = pick.Hide;
            return pick;
        }

        public IEnumerator Run(RoomModel room)
        {
            _room = room;
            float started = Time.time;
            // Room size rule (brief 3.3): a small room (under about 4 m2 of clear floor) gets at most
            // two standing at once and no hand-to-hand; the total stays the same.
            float clear = RoomPlan.ClearFloor(room);
            bool small = clear < 4f;
            PrepareField(room, !small);
            int maxStanding = small ? Mathf.Min(2, MaxStanding) : MaxStanding;
            Debug.Log($"{Tag} infiltration: {Waves.Length} waves, {Total} infiltrators, max {maxStanding} standing; clear floor {clear:F1} m2{(small ? " (small room: no hand-to-hand)" : "")}");
            for (int w = 0; w < Waves.Length; w++)
            {
                var wave = Waves[w];
                Debug.Log($"{Tag} wave {w + 1}: {wave.Count} through {string.Join(", ", wave.Entrances)}");
                for (int i = 0; i < wave.Count; i++)
                {
                    while (_alive.Count >= maxStanding) yield return null;
                    string kind = wave.Entrances[i % wave.Entrances.Length];
                    bool melee = !small && i >= wave.Count - wave.Melee;
                    bool tenth = w + 1 == TenthWave && i == 0;
                    yield return SpawnThrough(tenth ? DoorOrBreach() : kind, melee && !tenth ? "melee" : "gunner", tenth);
                    yield return new WaitForSeconds(tenth ? SpawnGap + 3f : SpawnGap);   // a moment alone with him
                }
                while (_alive.Count > 0) yield return null;
                if (w < Waves.Length - 1) yield return new WaitForSeconds(WaveGap);
            }
            Done = true;
            FightSeconds = Time.time - started;
            Debug.Log($"{Tag} infiltration over: {Defeated}/{Total} defeated");
        }

        /// <summary>
        /// A smaller fight later in the story (the mansion gallery), with the same people and safety rules.
        /// <paramref name="entrances"/> maps extra entrance names to an outside and an inside point.
        /// </summary>
        public IEnumerator Fight(RoomModel room, Wave[] waves, int maxStanding, Dictionary<string, KeyValuePair<Vector3, Vector3>> entrances, bool noCover)
        {
            _room = room;
            _side = true;
            _noCover = noCover;
            _sideDefeated = 0;
            _custom = entrances;
            PrepareField(room, !noCover);
            Debug.Log($"{Tag} side fight: {waves.Sum(w => w.Count)} guards in {waves.Length} waves, max {maxStanding} standing");
            foreach (var wave in waves)
            {
                for (int i = 0; i < wave.Count; i++)
                {
                    while (_alive.Count >= maxStanding) yield return null;
                    yield return SpawnThrough(wave.Entrances[i % wave.Entrances.Length], i >= wave.Count - wave.Melee ? "melee" : "gunner");
                    yield return new WaitForSeconds(SpawnGap);
                }
                while (_alive.Count > 0) yield return null;
            }
            Debug.Log($"{Tag} side fight over: {_sideDefeated} down");
            _side = false;
            _custom = null;
        }

        /// <summary>
        /// One guard comes to an opening, looks the room over with the light on his gun for
        /// <paramref name="seconds"/> and goes, unless he hears <paramref name="noise"/> or finds the player in
        /// his light. Then it is a fight; <paramref name="noticed"/> is called once.
        /// </summary>
        public IEnumerator LookIn(RoomModel room, Vector3 from, Vector3 opening, Vector3 enterTo, float seconds, Func<bool> noise, Action<Infiltrator, Light> ready, Action noticed)
        {
            _room = room;
            _side = true;
            _noCover = RoomPlan.ClearFloor(room) < 4f;
            _sideDefeated = 0;
            _custom = new Dictionary<string, KeyValuePair<Vector3, Vector3>> { ["look"] = new KeyValuePair<Vector3, Vector3>(from, opening) };
            PrepareField(room, !_noCover);
            Infiltrator who = null;
            yield return SpawnThrough("look", "gunner", before: inf =>
            {
                who = inf;
                inf.WatchSeconds = seconds;
                inf.EnterTo = _noCover ? opening : _field.Path.NearestFree(enterTo);
                inf.Noise = noise;
                var torch = new GameObject("Guard's Light").AddComponent<Light>();
                torch.transform.SetParent(inf.transform, false);
                torch.type = LightType.Spot;
                torch.spotAngle = 26f;
                torch.innerSpotAngle = 14f;
                torch.range = 7f;
                torch.intensity = 3f;
                torch.color = new Color(1f, 0.96f, 0.85f);
                torch.shadows = LightShadows.None;
                inf.Torch = torch;
                inf.Left += gone => _alive.Remove(gone);
                ready?.Invoke(inf, torch);
            });
            bool told = false;
            while (_alive.Count > 0)
            {
                if (!told && who != null && who.Alerted) { told = true; noticed?.Invoke(); }
                yield return null;
            }
            Debug.Log($"{Tag} the guard who looked in: {(told ? "fought" : "left")}");
            _side = false;
            _custom = null;
        }

        /// <summary>
        /// The man who didn't fire at home comes back to talk: through the hall behind <paramref name="opening"/>
        /// (a point on the floor in an opened wall), or without one from behind furniture. He is not part of any
        /// fight and is never counted. <paramref name="came"/> gets him, or null if there is nowhere to come from.
        /// </summary>
        public IEnumerator Visit(RoomModel room, Vector3? opening, Vector3 inward, bool stayOut, Func<Infiltrator, bool> pointedAt, Action<Infiltrator> came, Infiltrator.DoorPlan door = null)
        {
            _room = room;
            if (_field == null || _field.Room != room) PrepareField(room, true);
            var plan = new Infiltrator.VisitPlan { Hall = opening.HasValue, StayOut = stayOut, TalkDistance = TenthDistance, PointedAt = pointedAt };
            if (door != null)
            {
                plan.Hall = false;
                plan.Door = door;
                plan.Dark = door.Dark;
                plan.Stand = door.Peek();
                plan.TalkDistance = 0.5f;            // the door is between them
                plan.Light = _ => 0.6f;
            }
            else if (opening.HasValue)
            {
                Vector3 foot = opening.Value;
                plan.Dark = foot - inward * 9.5f;
                plan.Stand = foot - inward * 6.5f;
                plan.Doorway = foot - inward * 0.4f;
                plan.Inside = _field.Path.NearestFree(foot + inward * 0.7f);
                plan.Exit = foot - inward * 11.3f;
                // The far end of the hall is dark: he comes out of it and goes back into it.
                plan.Light = p => Mathf.Lerp(1f, 0.03f, Mathf.InverseLerp(6f, 9.2f, Vector3.Dot(foot - p, inward)));
            }
            else
            {
                var spot = VisitSpot(room, _field.Path);
                if (spot == null) { Debug.Log($"{Tag} nowhere for the tenth man to come from: he stays away"); came(null); yield break; }
                plan.Dark = spot.Hide;
                plan.Stand = spot.StepOut;
                plan.TalkDistance = Mathf.Min(TenthDistance, RoomGeometry.Flat(spot.StepOut - PlayerLocal()).magnitude);
            }
            _side = true;
            _custom = new Dictionary<string, KeyValuePair<Vector3, Vector3>> { ["visit"] = new KeyValuePair<Vector3, Vector3>(plan.Dark, plan.Stand) };
            Infiltrator who = null;
            yield return SpawnThrough("visit", "visitor", before: inf =>
            {
                who = inf;
                inf.Visit = plan;
                inf.HoldsFire = true;
                inf.Health = 20f;
                inf.TapeMaterial = Props.Accent;
            });
            _side = false;
            _custom = null;
            _alive.Remove(who);
            _visitor = who;
            came(who);
        }

        /// <summary>Furniture he could come from behind: as far off as the room allows, in a small one as close as the others would stand.</summary>
        HidingSpot VisitSpot(RoomModel room, RoomPath path)
        {
            float Away(HidingSpot s) => RoomGeometry.Flat(s.StepOut - PlayerLocal()).magnitude;
            return HidingSpots.Find(room, PlayerLocal()).Where(s => Away(s) > 1.6f && path.Free(s.StepOut)).OrderByDescending(Away).FirstOrDefault();
        }

        /// <summary>Is there furniture the tenth man could come from behind, from where the player stands now?</summary>
        public bool CanVisitFromFurniture(RoomModel room) => VisitSpot(room, new RoomPath(room)) != null;

        IEnumerator SpawnThrough(string kind, string role, bool tenth = false, Action<Infiltrator> before = null)
        {
            Vector3 player = PlayerLocal();
            if (!TryEntrance(kind, player, out var outside, out var inside, out var how))
            {
                if (!TryEntrance("breach", player, out outside, out inside, out how) &&
                    !TryEntrance("furniture", player, out outside, out inside, out how))
                {
                    // Nothing to come through or hide behind (an open room with no walls mapped):
                    // walk in from the edge of the mapped floor, in front of the player.
                    Vector3 fwd = RoomGeometry.DirOr(transform.InverseTransformDirection(Camera.main != null ? Camera.main.transform.forward : Vector3.forward), Vector3.forward);
                    Vector3 side = Vector3.Cross(Vector3.up, fwd) * UnityEngine.Random.Range(-1.5f, 1.5f);
                    Vector3 feet = new Vector3(player.x, _room.FloorY, player.z);
                    outside = feet + fwd * 5f + side;
                    inside = feet + fwd * 2.6f + side * 0.6f;
                    how = "floor-edge";
                    Debug.LogWarning($"{Tag} no entrance for '{kind}': coming in from the edge of the mapped floor");
                }
            }
            // Furniture under a window: he climbs over it and lands on clear floor.
            inside = _field.Path.NearestFree(inside);
            if (how == "window-new") { PlayAt(GlassClip, inside, 1f); yield return new WaitForSeconds(0.25f); }
            if (how == "door-new") { PlayAt(DoorClip, inside, 1f); yield return new WaitForSeconds(0.25f); }

            var cover = role == "gunner" && !tenth && !(_side && _noCover) ? PickCover(player) : null;
            _spawned++;
            var go = Props.Spawn("infiltrator", transform, outside, Quaternion.identity);
            var rig = BodyRig.Build(go.transform, out string problem);
            if (rig == null)
            {
                Debug.LogError($"{Tag} the infiltrator model can't be moved ({problem}). Using the stand-in body");
                Destroy(go);
                go = Props.Spawn("infiltrator", transform, outside, Quaternion.identity, standIn: true);
                rig = BodyRig.Build(go.transform, out _);
            }
            go.name = $"Infiltrator {_spawned} ({role}, via {kind})";
            var inf = go.AddComponent<Infiltrator>();
            inf.ProjectileMaterial = ProjectileMaterial;
            inf.HitClip = HitClip;
            inf.FireClip = FireClip;
            inf.StepClip = StepClip;
            inf.SwingClip = SwingClip;
            inf.WarnClip = WarnClip;
            inf.Died += OnDied;
            if (tenth)
            {
                _tenth = inf;
                inf.HoldsFire = true;
                inf.Health = 20f;                     // any shot, or a good punch, and he is down
                inf.LeaveSeconds = TenthLeaveSeconds;
                inf.StopDistance = TenthDistance;
                inf.TapeMaterial = Props.Accent;
                Vector3 cameFrom = outside, cameTo = inside;
                inf.WayOut = (who, at) => WayOut(cameTo, cameFrom, at, who.StopDistance);
                inf.Left += OnLeft;
            }
            before?.Invoke(inf);
            if (!_side) inf.WasHit += how => { if (how == "gunshot" || how == "headshot") Hits++; else Punches++; };
            if (!_side && cover != null && !cover.Cover.standIn && !CoverUsed.Contains(cover.Cover.label)) CoverUsed.Add(cover.Cover.label);
            var gun = Props.Spawn("pistol", go.transform, Vector3.zero, Quaternion.identity);
            inf.Init(transform, outside, inside, cover, role, rig, gun, _field);
            _alive.Add(inf);
            if (cover != null) _coverOf[inf] = cover.Hide;
            if (!_side) Entries.Add(new KeyValuePair<string, Vector3>(how, inside));
            Debug.Log($"{Tag} spawned {go.name}{(cover != null ? $", cover {cover.Cover.label}" : "")}; entry {how} at ({inside.x:F2}, {inside.y:F2}, {inside.z:F2})");
        }

        /// <summary>For the man who doesn't fire: whichever is farther from the player, so he has room to stop and to leave.</summary>
        string DoorOrBreach()
        {
            Vector3 player = PlayerLocal();
            var door = _room.WithLabel("DOOR").OrderByDescending(x => x.size.x * x.size.y).FirstOrDefault();
            var hole = Breacher.Openings.FirstOrDefault(o => o.Kind == "blast");
            if (door == null || hole == null) return door == null ? "breach" : "door";
            return RoomGeometry.Flat(door.center - player).magnitude >= RoomGeometry.Flat(hole.Centre - player).magnitude ? "door" : "breach";
        }

        /// <summary>The opening he came by, unless the player stands there; then the one farthest from them.</summary>
        KeyValuePair<Vector3, Vector3> WayOut(Vector3 inside, Vector3 outside, Vector3 player, float keep)
        {
            var best = new KeyValuePair<Vector3, Vector3>(inside, outside);
            float far = RoomGeometry.Flat(inside - player).magnitude;
            if (far > keep + 0.1f) return best;
            foreach (var o in Breacher.Openings.Where(o => o.Kind == "blast" || o.Kind == "door"))
            {
                Vector3 foot = new Vector3(o.Centre.x, _room.FloorY, o.Centre.z), at = _field.Path.NearestFree(foot + o.Inward * 0.9f);
                float d = RoomGeometry.Flat(at - player).magnitude;
                if (d <= far + 0.2f) continue;
                far = d;
                best = new KeyValuePair<Vector3, Vector3>(at, foot - o.Inward * 1.1f);
            }
            return best;
        }

        void OnLeft(Infiltrator inf)
        {
            if (!_alive.Remove(inf)) return;
            Defeated++;
            Progress?.Invoke(Defeated, Total);
            Debug.Log($"{Tag} cleared {Defeated}/{Total}: the one who didn't fire is going");
            TenthSpared?.Invoke();
        }

        void OnDied(Infiltrator inf)
        {
            if (inf == _tenth) { _tenth = null; TenthDown?.Invoke(inf); }
            bool counted = !_alive.Remove(inf);      // the tenth man, shot on his way out after his time was up
            if (counted) { _bodies.Add(inf); return; }
            _bodies.Add(inf);
            if (_coverOf.TryGetValue(inf, out var hide)) { _taken.Remove(hide); _coverOf.Remove(inf); }
            if (_side) { _sideDefeated++; return; }
            Defeated++;
            Progress?.Invoke(Defeated, Total);
            Debug.Log($"{Tag} defeated {Defeated}/{Total}");
        }

        HidingSpot PickCover(Vector3 player)
        {
            var spots = HidingSpots.Find(_room, player);
            var free = spots.Where(s => !Taken(s.Hide) && RoomGeometry.Flat(s.StepOut - player).magnitude > 1.8f).ToList();
            var pick = free.FirstOrDefault();
            if (pick != null) _taken.Add(pick.Hide);
            return pick;
        }

        /// <summary>Outside and inside points for one way in. Opens windows and doors on first use.</summary>
        bool TryEntrance(string kind, Vector3 player, out Vector3 outside, out Vector3 inside, out string how)
        {
            outside = inside = Vector3.zero;
            how = kind;
            float floor = _room.FloorY;
            if (_custom != null && _custom.TryGetValue(kind, out var points))
            {
                Vector3 across = Vector3.Cross(Vector3.up, (points.Value - points.Key).normalized) * UnityEngine.Random.Range(-0.35f, 0.35f);
                outside = points.Key + across;
                inside = points.Value + across;
                return true;
            }
            switch (kind)
            {
                case "breach":
                {
                    var hole = Breacher.Openings.FirstOrDefault(o => o.Kind == "blast");
                    if (hole == null) return false;
                    Vector3 foot = new Vector3(hole.Centre.x, floor, hole.Centre.z);
                    Vector3 side = RoomGeometry.Along(hole.Inward) * UnityEngine.Random.Range(-0.2f, 0.2f);
                    outside = foot - hole.Inward * 1.1f + side;
                    inside = foot + hole.Inward * 0.9f + side;
                    return true;
                }
                case "window":
                case "door":
                {
                    string label = kind == "window" ? "WINDOW" : "DOOR";
                    var e = _room.WithLabel(label).OrderByDescending(x => x.size.x * x.size.y).FirstOrDefault();
                    if (e == null) return false;
                    Vector3 inward = RoomGeometry.InwardNormal(_room, e, player);
                    float w = Mathf.Max(e.size.x, e.size.z);
                    if (!_opened.ContainsKey(kind))
                    {
                        _opened[kind] = Breacher.Open(kind, e.center, inward, w * 0.95f, e.size.y * 0.95f, 0.12f);
                        how = kind + "-new";
                    }
                    Vector3 foot = new Vector3(e.center.x, floor, e.center.z);
                    outside = foot - inward * 1.0f;
                    inside = foot + inward * 0.9f;
                    return true;
                }
                case "furniture":
                {
                    var spot = HidingSpots.Find(_room, player).FirstOrDefault(s => !Taken(s.Hide));
                    if (spot == null) return false;
                    outside = spot.Hide;
                    inside = spot.StepOut;
                    return true;
                }
            }
            return false;
        }

        bool Taken(Vector3 hide) => _taken.Any(t => RoomGeometry.Flat(t - hide).magnitude < 0.5f);

        void PlayAt(AudioClip clip, Vector3 local, float volume)
        {
            if (clip == null) return;
            var go = new GameObject(clip.name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            var src = go.AddComponent<AudioSource>();
            src.spatialBlend = 1f;
            src.minDistance = 1f;
            src.maxDistance = 14f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.PlayOneShot(clip, volume);
            Destroy(go, clip.length + 0.5f);
        }

        Vector3 PlayerLocal()
        {
            var cam = Camera.main;
            return cam != null ? transform.InverseTransformPoint(cam.transform.position) : Vector3.zero;
        }
    }
}

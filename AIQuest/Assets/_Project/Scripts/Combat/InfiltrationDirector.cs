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

        public Placeholders Props;
        public WallBreacher Breacher;
        public Material FadeMaterial;
        public Material ProjectileMaterial;
        public AudioClip GlassClip, DoorClip, HitClip, FireClip, SwingClip;

        public int Defeated { get; private set; }
        public int Total => Waves.Sum(w => w.Count);
        public bool Done { get; private set; }
        public event Action<int, int> Progress;   // defeated, total

        RoomModel _room;
        readonly List<Infiltrator> _alive = new List<Infiltrator>();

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
            if (FireClip == null) FireClip = ProceduralSfx.Gunshot();
            if (SwingClip == null) SwingClip = ProceduralSfx.Punch();
        }

        /// <summary>Floor area minus what furniture stands on (from the FLOOR entity, else the wall extents).</summary>
        static float ClearFloor(RoomModel room)
        {
            var floor = room.WithLabel("FLOOR").FirstOrDefault();
            float area;
            if (floor != null && floor.size.x > 0f) area = floor.size.x * Mathf.Max(floor.size.y, floor.size.z);
            else
            {
                var walls = room.WithLabel("WALL").ToList();
                if (walls.Count == 0) return 16f;
                float minX = walls.Min(w => w.center.x), maxX = walls.Max(w => w.center.x);
                float minZ = walls.Min(w => w.center.z), maxZ = walls.Max(w => w.center.z);
                area = Mathf.Max(1f, maxX - minX) * Mathf.Max(1f, maxZ - minZ);
            }
            return area - room.Furniture.Sum(f => f.Footprint);
        }

        /// <summary>Removes everyone still standing (used when the Editor skips ahead to Tokyo).</summary>
        public void Abort()
        {
            foreach (var inf in _alive) if (inf != null) Destroy(inf.gameObject);
            _alive.Clear();
            Done = true;
            Debug.Log("[Combat] infiltration aborted");
        }

        public IEnumerator Run(RoomModel room)
        {
            _room = room;
            // Room size rule (brief 3.3): a small room (under about 4 m2 of clear floor) gets at most
            // two standing at once and no hand-to-hand; the total stays the same.
            float clear = ClearFloor(room);
            bool small = clear < 4f;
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
                    yield return SpawnThrough(kind, melee ? "melee" : "gunner");
                    yield return new WaitForSeconds(SpawnGap);
                }
                while (_alive.Count > 0) yield return null;
                if (w < Waves.Length - 1) yield return new WaitForSeconds(WaveGap);
            }
            Done = true;
            Debug.Log($"{Tag} infiltration over: {Defeated}/{Total} defeated");
        }

        IEnumerator SpawnThrough(string kind, string role)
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
            if (how == "window-new") { PlayAt(GlassClip, inside, 1f); yield return new WaitForSeconds(0.25f); }
            if (how == "door-new") { PlayAt(DoorClip, inside, 1f); yield return new WaitForSeconds(0.25f); }

            var cover = role == "gunner" ? PickCover(player) : null;
            _spawned++;
            var go = Props.Spawn("infiltrator", transform, outside, Quaternion.identity);
            go.name = $"Infiltrator {_spawned} ({role}, via {kind})";
            var inf = go.AddComponent<Infiltrator>();
            inf.FadeMaterial = FadeMaterial;
            inf.ProjectileMaterial = ProjectileMaterial;
            inf.HitClip = HitClip;
            inf.FireClip = FireClip;
            inf.SwingClip = SwingClip;
            inf.Died += OnDied;
            inf.Init(transform, outside, inside, cover, role);
            _alive.Add(inf);
            if (cover != null) _coverOf[inf] = cover.Hide;
            Entries.Add(new KeyValuePair<string, Vector3>(how, inside));
            Debug.Log($"{Tag} spawned {go.name}{(cover != null ? $", cover {cover.Cover.label}" : "")}; entry {how} at ({inside.x:F2}, {inside.y:F2}, {inside.z:F2})");
        }

        void OnDied(Infiltrator inf)
        {
            _alive.Remove(inf);
            if (_coverOf.TryGetValue(inf, out var hide)) { _taken.Remove(hide); _coverOf.Remove(inf); }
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

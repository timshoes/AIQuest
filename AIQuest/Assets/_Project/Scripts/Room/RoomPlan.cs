using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ri.AIQuest.Room
{
    /// <summary>
    /// One plan per mapped room (brief 3.3). Made each time the room data arrives, before anything else
    /// sees it. It does two things:
    ///
    /// 1. Fills gaps with stand-ins, added to the room as entities marked <see cref="RoomEntity.standIn"/>
    ///    so every scene treats them like real pieces:
    ///    - too few walls with a clear stretch (open plan, no walls): stand-in wall sections on the open
    ///      edges of the mapped floor, drawn as plaster (an opening in one still works: same stencil rule);
    ///    - no table and no surface under 1.2 m: a small stand by a wall;
    ///    - fewer than two pieces of furniture to hide behind: covered crates near the walls, which fade
    ///      away as the player comes close (never something to trip over).
    ///    Never a virtual seat.
    /// 2. Answers role questions (main surface, seat, entrance, view walls, clear floor, size class).
    ///    Every pick and every stand-in is logged with its reason.
    ///
    /// All sizes and distances are starting values [UNVERIFIED].
    /// </summary>
    public class RoomPlan : MonoBehaviour
    {
        const string Tag = "[RoomPlan]";

        public static RoomPlan Current { get; private set; }

        [Tooltip("Stand-in walls, table stand and crates (Ri/RoomVisible, so wall openings cut through them). Tinted per piece.")]
        public Material StandInMaterial;
        [Tooltip("Ri/Dissolve: crates switch to it and dissolve as the player comes close.")]
        public Material FadeMaterial;

        [Header("Rules (starting values)")]
        public float MinClearStretch = 1.6f;
        public float StandInWallHeight = 2.4f;
        public float MaxStandInWall = 4f;
        public float SurfaceMaxHeight = 1.2f;
        public int MinCover = 2;
        public float CrateFadeStart = 1.4f, CrateFadeEnd = 0.6f;
        public float SmallBelow = 4f, LargeAbove = 16f;

        public string SizeClass { get; private set; } = "standard";
        public float ClearFloorArea { get; private set; }
        public RoomModel Room { get; private set; }
        public bool Ready => Room != null;

        IRoomProvider _provider;
        readonly List<GameObject> _visuals = new List<GameObject>();
        readonly List<(Transform t, RoomEntity e, MeshRenderer[] r, Color c)> _crates = new List<(Transform, RoomEntity, MeshRenderer[], Color)>();
        MaterialPropertyBlock _block;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

        void Awake() { Current = this; _block = new MaterialPropertyBlock(); }
        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_provider != null) _provider.RoomChanged -= Plan;
        }

        /// <summary>Bind before any other system, so the stand-ins are in the room when they look.</summary>
        public void Bind(IRoomProvider provider)
        {
            if (_provider != null) _provider.RoomChanged -= Plan;
            _provider = provider;
            _provider.RoomChanged += Plan;
        }

        // ------------------------------------------------------------------ planning

        public void Plan(RoomModel room)
        {
            if (room == null) return;
            Room = room;
            room.entities.RemoveAll(e => e.standIn);
            foreach (var v in _visuals) if (v != null) Destroy(v);
            _visuals.Clear();
            _crates.Clear();

            ClearFloorArea = ClearFloor(room);
            SizeClass = ClearFloorArea < SmallBelow ? "small" : ClearFloorArea > LargeAbove ? "large" : "standard";
            Debug.Log($"{Tag} {room.Summary()}");
            Debug.Log($"{Tag} clear floor {ClearFloorArea:F1} m2 -> {SizeClass} room");

            AddStandInWalls(room);
            AddTableStand(room);
            AddCrates(room);

            var centre = FloorCentre(room);
            var surface = MainSurface(centre);
            var seat = Seat(centre);
            var door = Entrance();
            Debug.Log($"{Tag} roles: main surface {Describe(surface)}; seat {(seat != null ? Describe(seat) : "none (stand and press START)")}; " +
                      $"entrance {(door != null ? Describe(door) : "none (placed on a clear stretch when needed)")}; " +
                      $"walls with a clear stretch {UsableWalls(room).Count()}; cover pieces {CoverPieces(room).Count()}");
        }

        static string Describe(RoomEntity e) => e == null ? "none" : $"{e.label} {e.id}{(e.standIn ? " [stand-in]" : "")}";

        // ------------------------------------------------------------------ roles

        /// <summary>Where small objects go: the biggest TABLE, else the biggest surface under 1.2 m, else the stand-in.</summary>
        public RoomEntity MainSurface(Vector3 player)
        {
            if (Room == null) return null;
            var table = Room.WithLabel("TABLE").Where(e => e.IsFurniture && !e.standIn).OrderByDescending(e => e.Footprint).FirstOrDefault();
            if (table != null) return table;
            var surface = Room.Furniture.Where(f => !f.standIn && f.TopY - Room.FloorY < SurfaceMaxHeight && f.Footprint > 0.12f)
                                        .OrderByDescending(f => f.Footprint).FirstOrDefault();
            return surface ?? Room.entities.FirstOrDefault(e => e.standIn && e.label == "TABLE");
        }

        /// <summary>Chair, then sofa, then bed, nearest the player. Null means stand (never a virtual seat).</summary>
        public RoomEntity Seat(Vector3 player)
        {
            if (Room == null) return null;
            foreach (var label in new[] { "CHAIR", "SOFA", "BED" })
            {
                var s = Room.WithLabel(label).Where(e => !e.standIn).OrderBy(e => RoomGeometry.Flat(e.center - player).sqrMagnitude).FirstOrDefault();
                if (s != null) return s;
            }
            return null;
        }

        /// <summary>The biggest real DOOR, or null.</summary>
        public RoomEntity Entrance() =>
            Room?.WithLabel("DOOR").OrderByDescending(e => e.size.x * e.size.y).FirstOrDefault();

        /// <summary>Walls long enough for an opening, with clear floor in front somewhere along them. Longest first.</summary>
        public IEnumerable<RoomEntity> ViewWalls(Vector3 player) =>
            Room == null ? Enumerable.Empty<RoomEntity>() : UsableWalls(Room).OrderByDescending(RoomGeometry.HalfWidth);

        /// <summary>
        /// A free spot on a wall for something wall-mounted (a door, a safe): the centre of the widest clear
        /// stretch, at least <paramref name="width"/> wide, away from doors and windows. False if none.
        /// </summary>
        public bool ClearStretch(RoomEntity wall, float width, Vector3 player, out Vector3 point)
        {
            point = wall.center;
            if (Room == null) return false;
            Vector3 n = RoomGeometry.InwardNormal(Room, wall, player);
            Vector3 along = RoomGeometry.Along(n);
            float half = RoomGeometry.HalfWidth(wall);
            var fixtures = Room.WithLabel("DOOR").Concat(Room.WithLabel("WINDOW")).ToList();
            float best = float.MaxValue;
            bool found = false;
            for (float s = -half + width * 0.5f; s <= half - width * 0.5f + 1e-3f; s += 0.2f)
            {
                Vector3 p = new Vector3(wall.center.x, Room.FloorY, wall.center.z) + along * s;
                if (!RoomGeometry.FloorClear(Room, p + n * 0.5f, Mathf.Max(0.4f, width * 0.4f))) continue;
                if (fixtures.Any(f => RoomGeometry.Flat(f.center - p).magnitude < width * 0.5f + RoomGeometry.HalfWidth(f) + 0.1f)) continue;
                float score = Mathf.Abs(s);   // nearer the middle of the wall is better
                if (score < best) { best = score; point = p; found = true; }
            }
            return found;
        }

        // ------------------------------------------------------------------ size

        /// <summary>Floor area minus what furniture stands on (FLOOR entity, else the extent of walls and furniture).</summary>
        public static float ClearFloor(RoomModel room)
        {
            var floor = room.WithLabel("FLOOR").FirstOrDefault();
            float area;
            if (floor != null && floor.size.x > 0f) area = floor.size.x * Mathf.Max(floor.size.y, floor.size.z);
            else
            {
                var b = Extent(room, Vector3.right, Vector3.forward);
                area = b.width * b.depth;
            }
            return area - room.Furniture.Where(f => !f.standIn).Sum(f => f.Footprint);
        }

        // ------------------------------------------------------------------ stand-in walls

        IEnumerable<RoomEntity> UsableWalls(RoomModel room)
        {
            Vector3 c = FloorCentre(room);
            foreach (var w in room.WithLabel("WALL"))
                if (RoomGeometry.HalfWidth(w) * 2f >= MinClearStretch && ClearStretch(w, Mathf.Min(MinClearStretch, 1.2f), c, out _)) yield return w;
        }

        void AddStandInWalls(RoomModel room)
        {
            int usable = UsableWalls(room).Count();
            if (usable >= 2) return;

            // A frame along the longest wall (or the world axes), and the extent of everything mapped in it.
            var longest = room.WithLabel("WALL").OrderByDescending(RoomGeometry.HalfWidth).FirstOrDefault();
            Vector3 v = longest != null ? RoomGeometry.WallAxis(room, longest, FloorCentre(room)) : Vector3.forward;
            Vector3 u = Vector3.Cross(Vector3.up, v).normalized;
            var b = Extent(room, u, v);
            float ceiling = room.WithLabel("CEILING").Select(e => e.center.y - room.FloorY).DefaultIfEmpty(StandInWallHeight).First();
            float height = Mathf.Clamp(ceiling, 2f, StandInWallHeight);

            var sides = new List<(Vector3 mid, Vector3 inward, float length)>
            {
                (b.origin + u * b.minU + v * (b.minV + b.maxV) * 0.5f, u, b.depth),
                (b.origin + u * b.maxU + v * (b.minV + b.maxV) * 0.5f, -u, b.depth),
                (b.origin + v * b.minV + u * (b.minU + b.maxU) * 0.5f, v, b.width),
                (b.origin + v * b.maxV + u * (b.minU + b.maxU) * 0.5f, -v, b.width),
            };
            var walls = room.WithLabel("WALL").ToList();
            int added = 0;
            foreach (var side in sides.OrderByDescending(s => s.length))
            {
                if (usable + added >= 2) break;
                bool taken = walls.Any(w => Mathf.Abs(Vector3.Dot(RoomGeometry.Flat(w.center - side.mid), side.inward)) < 0.5f &&
                                            Mathf.Abs(Vector3.Dot(RoomGeometry.WallAxis(room, w, side.mid + side.inward), side.inward)) > 0.8f);
                if (taken || side.length < MinClearStretch) continue;
                float len = Mathf.Min(side.length, MaxStandInWall);
                var e = new RoomEntity
                {
                    id = "standin_wall_" + added, label = "WALL", shape = "plane", standIn = true,
                    center = new Vector3(side.mid.x, room.FloorY + height * 0.5f, side.mid.z),
                    rotation = Quaternion.LookRotation(side.inward, Vector3.up),
                    size = new Vector3(len, height, 0f), raw = "stand-in: open edge of the mapped floor",
                };
                room.entities.Add(e);
                Visual(e, new Vector3(len, height, 0.1f), e.center - side.inward * 0.05f, new Color(0.78f, 0.75f, 0.7f), "Stand-in Wall");
                added++;
                Debug.Log($"{Tag} stand-in wall {len:F1} x {height:F1} m on an open edge of the floor (only {usable} real wall(s) with a clear {MinClearStretch:F1} m stretch)");
            }
            if (usable + added < 2) Debug.LogWarning($"{Tag} still only {usable + added} wall(s) with a clear stretch: openings will share one wall, one at a time");
        }

        // ------------------------------------------------------------------ stand-in table

        void AddTableStand(RoomModel room)
        {
            if (MainSurface(FloorCentre(room)) != null) return;
            Vector3 c = FloorCentre(room);
            foreach (var w in ViewWalls(c).Concat(room.WithLabel("WALL")))
            {
                if (!ClearStretch(w, 0.6f, c, out var p)) continue;
                Vector3 n = RoomGeometry.InwardNormal(room, w, c);
                var size = new Vector3(0.5f, 0.85f, 0.4f);
                var e = new RoomEntity
                {
                    id = "standin_table", label = "TABLE", shape = "box", standIn = true,
                    center = p + n * (0.05f + size.z * 0.5f) + Vector3.up * size.y * 0.5f,
                    rotation = Quaternion.LookRotation(n, Vector3.up), size = size, raw = "stand-in: no table or low surface",
                };
                room.entities.Add(e);
                Visual(e, size, e.center, new Color(0.2f, 0.19f, 0.18f), "Stand-in Table");
                Debug.Log($"{Tag} stand-in table by {w.id}: no table and no surface under {SurfaceMaxHeight:F1} m");
                return;
            }
            Debug.LogWarning($"{Tag} no table, no low surface and no clear wall for a stand: small objects go on the floor");
        }

        // ------------------------------------------------------------------ crates

        IEnumerable<RoomEntity> CoverPieces(RoomModel room) =>
            room.Furniture.Where(f => f.size.y >= 0.6f && f.Footprint >= 0.25f && !(f.standIn && f.label == "TABLE"));

        void AddCrates(RoomModel room)
        {
            int have = CoverPieces(room).Count();
            if (have >= MinCover) return;
            Vector3 c = FloorCentre(room);
            var doors = room.WithLabel("DOOR").ToList();
            var placed = new List<Vector3>();
            var size = new Vector3(0.9f, 0.95f, 0.7f);
            foreach (var w in room.WithLabel("WALL").OrderByDescending(RoomGeometry.HalfWidth))
            {
                if (have + placed.Count >= MinCover) break;
                Vector3 n = RoomGeometry.InwardNormal(room, w, c);
                Vector3 along = RoomGeometry.Along(n);
                float half = RoomGeometry.HalfWidth(w);
                for (float s = -half + 0.8f; s <= half - 0.8f; s += 0.3f)
                {
                    Vector3 p = new Vector3(w.center.x, room.FloorY, w.center.z) + along * s + n * (0.15f + size.z * 0.5f);
                    if (!RoomGeometry.FloorClear(room, p, 0.7f)) continue;
                    if (doors.Any(d => RoomGeometry.Flat(d.center - p).magnitude < 1.4f)) continue;
                    if (placed.Any(q => (q - p).magnitude < 1.8f)) continue;
                    if (RoomGeometry.Flat(p - c).magnitude < 0.9f) continue;   // keep the middle of the room free
                    var e = new RoomEntity
                    {
                        id = "standin_crate_" + placed.Count, label = "CRATE", shape = "box", standIn = true,
                        center = p + Vector3.up * size.y * 0.5f, rotation = Quaternion.LookRotation(n, Vector3.up), size = size,
                        raw = "stand-in: not enough furniture to hide behind",
                    };
                    room.entities.Add(e);
                    var go = Visual(e, size, e.center, new Color(0.3f, 0.33f, 0.27f), "Stand-in Crate");
                    // A sheet over the top, hanging a little down the sides.
                    Box(go.transform, new Vector3(0f, size.y * 0.5f - 0.03f, 0f), new Vector3(size.x * 1.06f, 0.1f, size.z * 1.08f), new Color(0.42f, 0.44f, 0.38f));
                    _crates.Add((go.transform, e, go.GetComponentsInChildren<MeshRenderer>(), new Color(0.3f, 0.33f, 0.27f)));
                    placed.Add(p);
                    break;
                }
            }
            Debug.Log($"{Tag} cover: {have} real piece(s) to hide behind, {placed.Count} stand-in crate(s) added" +
                      (have + placed.Count < MinCover ? " (still short: enemies stay in the openings)" : ""));
        }

        void Update()
        {
            if (_crates.Count == 0) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 head = transform.InverseTransformPoint(cam.transform.position);
            foreach (var (t, e, renderers, colour) in _crates)
            {
                if (t == null) continue;
                Vector3 local = Quaternion.Inverse(e.rotation) * (head - e.center);
                float dx = Mathf.Max(0f, Mathf.Abs(local.x) - e.size.x * 0.5f), dz = Mathf.Max(0f, Mathf.Abs(local.z) - e.size.z * 0.5f);
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                float fade = Mathf.InverseLerp(CrateFadeStart, CrateFadeEnd, d);
                foreach (var r in renderers)
                {
                    bool fading = fade > 0.001f && FadeMaterial != null;
                    var want = fading ? FadeMaterial : StandInMaterial;
                    if (r.sharedMaterial != want) r.sharedMaterial = want;
                    r.GetPropertyBlock(_block);
                    _block.SetFloat(DissolveId, fading ? fade : 0f);
                    r.SetPropertyBlock(_block);
                }
            }
        }

        // ------------------------------------------------------------------ helpers

        GameObject Visual(RoomEntity e, Vector3 size, Vector3 centre, Color colour, string name)
        {
            var go = new GameObject($"{name} ({e.id})");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = centre;
            go.transform.localRotation = e.rotation;
            Box(go.transform, Vector3.zero, size, colour);   // scaled child, so later children aren't stretched
            _visuals.Add(go);
            return go;
        }

        GameObject Box(Transform parent, Vector3 localPos, Vector3 size, Color colour)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(cube.GetComponent<Collider>());
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = localPos;
            cube.transform.localScale = size;
            Style(cube.GetComponent<MeshRenderer>(), colour);
            return cube;
        }

        void Style(MeshRenderer r, Color colour)
        {
            r.sharedMaterial = StandInMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, colour);
            r.SetPropertyBlock(_block);
        }

        /// <summary>Middle of the mapped floor (FLOOR entity, else walls, else furniture, else the origin).</summary>
        public static Vector3 FloorCentre(RoomModel room)
        {
            var floor = room.WithLabel("FLOOR").FirstOrDefault();
            if (floor != null) return new Vector3(floor.center.x, floor.center.y, floor.center.z);
            var b = Extent(room, Vector3.right, Vector3.forward);
            Vector3 c = b.origin + Vector3.right * (b.minU + b.maxU) * 0.5f + Vector3.forward * (b.minV + b.maxV) * 0.5f;
            return new Vector3(c.x, room.FloorY, c.z);
        }

        public struct Bounds2
        {
            public Vector3 origin;
            public float minU, maxU, minV, maxV;
            public float width => maxU - minU;
            public float depth => maxV - minV;
        }

        /// <summary>Extent of everything mapped (floor outline, wall ends, furniture corners) in the frame (u, v). At least 2 x 2 m.</summary>
        public static Bounds2 Extent(RoomModel room, Vector3 u, Vector3 v)
        {
            var pts = new List<Vector3>();
            var floor = room.WithLabel("FLOOR").FirstOrDefault();
            if (floor != null && floor.size.x > 0f)
            {
                float yaw = floor.rotation.eulerAngles.y;
                var rot = Quaternion.Euler(0f, yaw, 0f);
                float hx = floor.size.x * 0.5f, hz = Mathf.Max(floor.size.y, floor.size.z) * 0.5f;
                foreach (var sx in new[] { -1f, 1f }) foreach (var sz in new[] { -1f, 1f })
                    pts.Add(floor.center + rot * new Vector3(sx * hx, 0f, sz * hz));
            }
            foreach (var w in room.WithLabel("WALL"))
            {
                Vector3 axis = RoomGeometry.WallAxis(room, w, w.center);
                Vector3 along = Vector3.Cross(Vector3.up, axis).normalized * RoomGeometry.HalfWidth(w);
                pts.Add(w.center - along); pts.Add(w.center + along);
            }
            foreach (var f in room.Furniture.Where(f => !f.standIn))
                foreach (var sx in new[] { -0.5f, 0.5f }) foreach (var sz in new[] { -0.5f, 0.5f })
                    pts.Add(f.center + f.rotation * new Vector3(sx * f.size.x, 0f, sz * f.size.z));

            var b = new Bounds2 { origin = Vector3.zero, minU = -1f, maxU = 1f, minV = -1f, maxV = 1f };
            if (pts.Count == 0) return b;
            b.minU = pts.Min(p => Vector3.Dot(RoomGeometry.Flat(p), u)); b.maxU = pts.Max(p => Vector3.Dot(RoomGeometry.Flat(p), u));
            b.minV = pts.Min(p => Vector3.Dot(RoomGeometry.Flat(p), v)); b.maxV = pts.Max(p => Vector3.Dot(RoomGeometry.Flat(p), v));
            if (b.width < 2f) { float m = (b.minU + b.maxU) * 0.5f; b.minU = m - 1f; b.maxU = m + 1f; }
            if (b.depth < 2f) { float m = (b.minV + b.maxV) * 0.5f; b.minV = m - 1f; b.maxV = m + 1f; }
            return b;
        }
    }
}

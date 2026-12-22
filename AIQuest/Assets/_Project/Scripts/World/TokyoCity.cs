using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ri.AIQuest.Room;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ri.AIQuest.World
{
    /// <summary>
    /// SPAI story 1, step 17: the player's room becomes a hotel room on the 25th floor in Tokyo.
    /// Up to two real walls (a corner, if the room has one) open into floor-to-ceiling glass, one at a
    /// time, through <see cref="WallBreacher"/> ("glass" openings: stencil holes, no charred edge).
    /// Behind them is a real procedural city at real scale: the street is about 78 m below the floor,
    /// towers stand across the road, cars and street lights move far below. Because it is real
    /// geometry, leaning toward the glass gives true parallax and you can look straight down.
    /// Everything outside uses stencil-only shaders (Ri/City, Ri/NightSky, Ri/SoftParticle with
    /// Stencil Equal), so it only ever shows through the glass.
    ///
    /// City space: local x and z point out through the two glass walls, y is up, the origin is the
    /// room's outer corner at floor level. The hotel tower fills x &lt; 0, z &lt; 0.
    /// All positions are local to this object, which sits at the room root (tracking space).
    /// </summary>
    public class TokyoCity : MonoBehaviour
    {
        const string Tag = "[Tokyo]";

        [Header("Materials (set by AIQuest > Setup All)")]
        public Material CityMaterial;       // Ri/City
        public Material SkyMaterial;        // Ri/NightSky
        public Material GlowMaterial;       // Ri/SoftParticle, additive, stencil Equal
        public Material GlassMaterial;      // Ri/Glass
        public Material FrameMaterial;      // URP Lit, dark window frames
        public Material GarageMaterial;     // Ri/City with a brighter ambient and dark haze (the parking garage)
        public WallBreacher Breacher;

        [Header("Scale")]
        public float FloorHeight = 3.2f;    // per storey
        public int Storey = 25;
        public float BlockPitch = 48f;      // block + road
        public float RoadWidth = 14f;
        public float CityRadius = 520f;
        public float TrafficRadius = 260f;
        public int Seed = 25;

        public bool Built { get; private set; }
        public float StreetDrop => (Storey - 1) * FloorHeight + 1.2f;   // ~78 m from this floor down to the road
        public readonly List<RoomEntity> GlassWalls = new List<RoomEntity>();

        Transform _root;
        Vector3 _out, _outCity;         // straight out through glass wall 1: room space, city space
        float _acrossAt;                // middle of glass wall 1 along the facade, in city space
        Rect _house;                    // the plot across the street that is kept for the watcher's building
        Transform _sky;
        AudioSource _ambience;
        float _oldFar = -1f;
        System.Random _rng;

        // ------------------------------------------------------------------ choosing the walls

        /// <summary>
        /// Picks up to two walls to turn into glass: a corner pair (two perpendicular walls that meet,
        /// with the whole room on their inner side, so an L-shaped room uses an outside corner) with
        /// the most width, never the door's wall; else the widest single wall. Logs why.
        /// </summary>
        public List<RoomEntity> PickGlassWalls(RoomModel room, RoomEntity doorWall, Vector3 player)
        {
            var all = room.WithLabel("WALL").ToList();
            var walls = all.Where(w => w != doorWall && RoomGeometry.HalfWidth(w) * 2f > 1.2f).ToList();
            var best = new List<RoomEntity>();
            float bestScore = 0f;
            for (int i = 0; i < walls.Count; i++)
                for (int j = i + 1; j < walls.Count; j++)
                {
                    Vector3 ni = RoomGeometry.InwardNormal(room, walls[i], player), nj = RoomGeometry.InwardNormal(room, walls[j], player);
                    if (Mathf.Abs(Vector3.Dot(ni, nj)) > 0.3f) continue;                 // not perpendicular
                    if (!Meet(walls[i], ni, walls[j], nj)) continue;                     // not a shared corner
                    if (!RoomInside(all, walls[i], ni, walls[j], nj)) continue;          // an inside corner of an L
                    float score = RoomGeometry.HalfWidth(walls[i]) + RoomGeometry.HalfWidth(walls[j]);
                    if (score > bestScore) { bestScore = score; best = new List<RoomEntity> { walls[i], walls[j] }; }
                }
            if (best.Count == 0 && walls.Count > 0)
            {
                best.Add(walls.OrderByDescending(RoomGeometry.HalfWidth).First());
                Debug.Log($"{Tag} no usable corner (needs two walls that meet, away from the door): one glass wall");
            }
            else if (best.Count == 2) Debug.Log($"{Tag} glass corner: {best[0].id} + {best[1].id}");
            // The wider one opens first.
            return best.OrderByDescending(RoomGeometry.HalfWidth).ToList();
        }

        static bool Meet(RoomEntity a, Vector3 na, RoomEntity b, Vector3 nb)
        {
            Vector3 aa = RoomGeometry.Along(na) * RoomGeometry.HalfWidth(a), ab = RoomGeometry.Along(nb) * RoomGeometry.HalfWidth(b);
            Vector3[] ea = { a.center - aa, a.center + aa }, eb = { b.center - ab, b.center + ab };
            foreach (var p in ea) foreach (var q in eb) if (RoomGeometry.Flat(p - q).magnitude < 0.4f) return true;
            return false;
        }

        static bool RoomInside(List<RoomEntity> all, RoomEntity a, Vector3 na, RoomEntity b, Vector3 nb)
        {
            foreach (var w in all)
            {
                if (Vector3.Dot(RoomGeometry.Flat(w.center - a.center), -na) > 0.1f) return false;   // something beyond wall a
                if (Vector3.Dot(RoomGeometry.Flat(w.center - b.center), -nb) > 0.1f) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ building

        /// <summary>Builds the city (hidden until a glass wall opens) for the chosen glass walls.</summary>
        public void Build(RoomModel room, List<RoomEntity> glass, Vector3 player)
        {
            if (Built) Teardown();
            GlassWalls.Clear();
            GlassWalls.AddRange(glass);
            _rng = new System.Random(Seed);
            float t0 = Time.realtimeSinceStartup;

            Vector3 centre = RoomGeometry.Centre(room, player);
            float floorY = room.FloorY;
            Vector3 a = -RoomGeometry.InwardNormal(room, glass[0], player);           // out through glass wall 1
            Vector3 b = glass.Count > 1 ? -RoomGeometry.InwardNormal(room, glass[1], player) : Vector3.Cross(Vector3.up, a);
            b = RoomGeometry.Flat(b - Vector3.Dot(b, a) * a).normalized;
            if (b.sqrMagnitude < 0.5f) b = Vector3.Cross(Vector3.up, a);
            float a0 = Vector3.Dot(RoomGeometry.Flat(glass[0].center - centre), a);
            float b0 = glass.Count > 1
                ? Vector3.Dot(RoomGeometry.Flat(glass[1].center - centre), b)
                : room.WithLabel("WALL").Select(w => Vector3.Dot(RoomGeometry.Flat(w.center - centre), b)).DefaultIfEmpty(2f).Max();
            Vector3 origin = new Vector3(centre.x, floorY, centre.z) + a * a0 + b * b0;

            // City axes: x and z both point out of the room. Pick the orientation that is a proper
            // rotation (Unity: Cross(right, up) = forward).
            Quaternion rot = Vector3.Dot(Vector3.Cross(a, Vector3.up), b) > 0f ? Quaternion.LookRotation(b, Vector3.up) : Quaternion.LookRotation(a, Vector3.up);
            _root = new GameObject("Tokyo City").transform;
            _root.SetParent(transform, false);
            _root.localPosition = origin;
            _root.localRotation = rot;
            _out = a;
            _outCity = Quaternion.Inverse(rot) * a;
            Vector3 mid = Quaternion.Inverse(rot) * (glass[0].center - origin);
            bool alongX = _outCity.x > 0.5f;
            _acrossAt = Mathf.Clamp((alongX ? mid.z : mid.x) - 3f, -18f, -3f);
            _house = alongX ? new Rect(HouseAway, _acrossAt - 6f, 12f, 12f) : new Rect(_acrossAt - 6f, HouseAway, 12f, 12f);

            // Room footprint in city space, to size the hotel tower around it.
            float depth = 0f;
            foreach (var w in room.WithLabel("WALL"))
            {
                Vector3 lp = Quaternion.Inverse(rot) * (w.center - origin);
                depth = Mathf.Max(depth, -lp.x, -lp.z);
            }
            float tower = Mathf.Clamp(depth + 14f, 18f, 26f);

            var mb = new CityMesh();
            float street = -StreetDrop;
            BuildHotel(mb, tower, street);
            BuildStreets(mb, street);
            BuildBlocks(mb, street, tower);
            var mesh = mb.ToMesh("Tokyo City Mesh");
            var go = new GameObject("City Mesh");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = CityMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            BuildHouse(street);
            BuildLights(street);
            BuildSky();
            BuildAmbience();
            Built = true;
            Debug.Log($"{Tag} city built: {mesh.vertexCount} vertices, {mb.Buildings} buildings, street {StreetDrop:F0} m below, " +
                      $"glass walls {glass.Count}, hotel tower {tower:F0} m, {(Time.realtimeSinceStartup - t0) * 1000f:F0} ms");
        }

        void BuildHotel(CityMesh mb, float tower, float street)
        {
            float top = 14f * FloorHeight;
            var facade = new Color(0.22f, 0.23f, 0.26f);
            // The tower's own walls sit just behind the glass planes; their backs face the room, so
            // from inside you only see them as you look along the facade.
            mb.Box(new Vector3(-tower, street, -tower), new Vector3(-0.3f, top, -0.3f), facade, 1f, 0.5f);
            // Floor slabs sticking out of the facade every storey: they show how high up you are.
            var slab = new Color(0.36f, 0.36f, 0.38f);
            for (float y = -0.1f; y > street + 2f; y -= FloorHeight) Slabs(mb, y, tower, slab);
            for (float y = -0.1f + FloorHeight; y < top; y += FloorHeight) Slabs(mb, y, tower, slab);
            // Plaza in front of the hotel.
            mb.Box(new Vector3(-tower, street, -tower), new Vector3(BlockEdgeNear(), street + 0.15f, BlockEdgeNear()), new Color(0.2f, 0.2f, 0.22f), 5f, 0f);
            mb.Buildings++;
        }

        void Slabs(CityMesh mb, float y, float tower, Color c)
        {
            mb.Box(new Vector3(0.02f, y - 0.28f, -tower), new Vector3(0.6f, y, 0.6f), c, 0f, 0f);
            mb.Box(new Vector3(-tower, y - 0.28f, 0.02f), new Vector3(0.02f, y, 0.6f), c, 0f, 0f);
        }

        // Roads run at x (or z) = RoadCentre(k) = BlockEdgeNear() + RoadWidth/2 + k * BlockPitch.
        float BlockEdgeNear() => 7f;
        float RoadCentre(int k) => BlockEdgeNear() + RoadWidth * 0.5f + k * BlockPitch;

        void BuildStreets(CityMesh mb, float street)
        {
            int n = Mathf.CeilToInt(CityRadius / BlockPitch);
            var asphalt = new Color(0.16f, 0.16f, 0.18f);
            for (int k = -n; k <= n; k++)
            {
                float c = RoadCentre(k);
                // Roads along z (crossing the view through wall 1) and along x; slightly different
                // heights so the crossings don't flicker.
                mb.Road(new Vector3(c, street + 0.02f, 0f), Vector3.forward, Vector3.right, CityRadius, RoadWidth, asphalt);
                mb.Road(new Vector3(0f, street + 0.08f, c), Vector3.right, Vector3.forward, CityRadius, RoadWidth, asphalt);
            }
            // Ground under everything, fading into the haze.
            mb.Box(new Vector3(-CityRadius * 2f, street - 0.5f, -CityRadius * 2f), new Vector3(CityRadius * 2f, street - 0.05f, CityRadius * 2f), new Color(0.12f, 0.12f, 0.14f), 0f, 0f);
        }

        void BuildBlocks(CityMesh mb, float street, float tower)
        {
            int n = Mathf.CeilToInt(CityRadius / BlockPitch);
            Color[] neon = { new Color(1f, 0.2f, 0.6f), new Color(0.2f, 0.9f, 1f), new Color(1f, 0.6f, 0.12f), new Color(0.35f, 1f, 0.5f), new Color(1f, 0.15f, 0.15f), new Color(0.7f, 0.4f, 1f) };
            for (int i = -n; i < n; i++)
                for (int j = -n; j < n; j++)
                {
                    float x0 = RoadCentre(i) + RoadWidth * 0.5f, x1 = RoadCentre(i + 1) - RoadWidth * 0.5f;
                    float z0 = RoadCentre(j) + RoadWidth * 0.5f, z1 = RoadCentre(j + 1) - RoadWidth * 0.5f;
                    Vector2 mid = new Vector2((x0 + x1) * 0.5f, (z0 + z1) * 0.5f);
                    float d = mid.magnitude;
                    if (d > CityRadius) continue;
                    if (x1 <= BlockEdgeNear() + 0.1f && z1 <= BlockEdgeNear() + 0.1f && x0 < 0f && z0 < 0f) continue;   // the hotel's block
                    // Pavement.
                    mb.Box(new Vector3(x0, street, z0), new Vector3(x1, street + 0.15f, z1), new Color(0.2f, 0.2f, 0.22f), 5f, 0f);
                    foreach (var lot in Lots(x0 + 1.5f, x1 - 1.5f, z0 + 1.5f, z1 - 1.5f))
                        if (!lot.Overlaps(_house)) Tower(mb, lot, street, d, neon);
                }
        }

        IEnumerable<Rect> Lots(float x0, float x1, float z0, float z1)
        {
            double r = _rng.NextDouble();
            float w = x1 - x0, h = z1 - z0;
            if (r < 0.3) { yield return new Rect(x0, z0, w, h); yield break; }
            if (r < 0.65)
            {
                float s = Mathf.Lerp(0.35f, 0.65f, (float)_rng.NextDouble());
                if (_rng.NextDouble() < 0.5) { yield return new Rect(x0, z0, w * s - 1f, h); yield return new Rect(x0 + w * s + 1f, z0, w * (1f - s) - 1f, h); }
                else { yield return new Rect(x0, z0, w, h * s - 1f); yield return new Rect(x0, z0 + h * s + 1f, w, h * (1f - s) - 1f); }
                yield break;
            }
            float hw = w * 0.5f, hh = h * 0.5f;
            yield return new Rect(x0, z0, hw - 1f, hh - 1f);
            yield return new Rect(x0 + hw + 1f, z0, hw - 1f, hh - 1f);
            yield return new Rect(x0, z0 + hh + 1f, hw - 1f, hh - 1f);
            yield return new Rect(x0 + hw + 1f, z0 + hh + 1f, hw - 1f, hh - 1f);
        }

        void Tower(CityMesh mb, Rect lot, float street, float dist, Color[] neon)
        {
            float R() => (float)_rng.NextDouble();
            float hgt;
            if (dist < 70f) hgt = Mathf.Lerp(18f, 68f, R());                          // across the road: below the player
            else if (R() < 0.07f) hgt = Mathf.Lerp(190f, 250f, R());                  // a few supertalls
            else if (R() < 0.25f) hgt = Mathf.Lerp(90f, 170f, R());
            else hgt = Mathf.Lerp(20f, 85f, R());
            float tone = Mathf.Lerp(0.2f, 0.38f, R());
            var col = new Color(tone, tone * Mathf.Lerp(0.95f, 1.05f, R()), tone * Mathf.Lerp(1f, 1.2f, R()));
            float seed = R() * 100f;
            Vector3 lo = new Vector3(lot.xMin, street + 0.15f, lot.yMin), hi = new Vector3(lot.xMax, street + hgt, lot.yMax);
            if (hi.x - lo.x < 4f || hi.z - lo.z < 4f) return;
            mb.Box(lo, hi, col, 1f, seed);
            mb.Buildings++;

            // Taller towers step back near the top.
            if (hgt > 80f && R() < 0.6f)
            {
                float inset = Mathf.Min(hi.x - lo.x, hi.z - lo.z) * 0.18f;
                float extra = hgt * Mathf.Lerp(0.12f, 0.3f, R());
                mb.Box(new Vector3(lo.x + inset, hi.y, lo.z + inset), new Vector3(hi.x - inset, hi.y + extra, hi.z - inset), col, 1f, seed + 1f);
                hi.y += extra;
                lo.x += inset; lo.z += inset; hi.x -= inset; hi.z -= inset;
            }
            // Roof clutter and aviation beacons.
            if (R() < 0.7f)
            {
                float rx = Mathf.Lerp(lo.x + 2f, hi.x - 4f, R()), rz = Mathf.Lerp(lo.z + 2f, hi.z - 4f, R());
                mb.Box(new Vector3(rx, hi.y, rz), new Vector3(rx + 3f, hi.y + 2.2f, rz + 2.5f), col * 0.8f, 0f, 0f);
            }
            if (hgt > 70f)
            {
                mb.Box(new Vector3(lo.x + 0.5f, hi.y, lo.z + 0.5f), new Vector3(lo.x + 1.3f, hi.y + 0.8f, lo.z + 1.3f), Color.red, 3f, seed);
                mb.Box(new Vector3(hi.x - 1.3f, hi.y, hi.z - 1.3f), new Vector3(hi.x - 0.5f, hi.y + 0.8f, hi.z - 0.5f), Color.red, 3f, seed + 0.5f);
            }
            // Neon: vertical signs on the street faces of the nearer, lower buildings, and the odd
            // rooftop billboard facing the hotel.
            if (dist < 300f && R() < 0.55f)
            {
                var c = neon[_rng.Next(neon.Length)];
                float sh = Mathf.Lerp(6f, Mathf.Min(16f, hgt - 4f), R());
                float sy = street + Mathf.Lerp(4f, Mathf.Max(4.5f, hgt - sh - 2f), R() * 0.5f);
                bool onX = R() < 0.5f;   // on the face toward -x (else toward -z), both face the hotel side
                if (onX) { float z = Mathf.Lerp(lo.z + 1f, hi.z - 2f, R()); mb.Box(new Vector3(lo.x - 1.4f, sy, z), new Vector3(lo.x - 0.2f, sy + sh, z + 0.5f), c, 2f, seed); }
                else { float x = Mathf.Lerp(lo.x + 1f, hi.x - 2f, R()); mb.Box(new Vector3(x, sy, lo.z - 1.4f), new Vector3(x + 0.5f, sy + sh, lo.z - 0.2f), c, 2f, seed); }
            }
            if (dist < 420f && hgt < 90f && R() < 0.12f)
            {
                var c = neon[_rng.Next(neon.Length)];
                float bw = Mathf.Min(14f, (hi.x - lo.x) * 0.8f);
                mb.Box(new Vector3(lo.x + 1f, hi.y + 1f, lo.z + 0.5f), new Vector3(lo.x + 1f + bw, hi.y + 1f + bw * 0.4f, lo.z + 0.9f), c, 2f, seed + 3f);
            }
        }

        // ------------------------------------------------------------------ the building across the street

        const float HouseAway = 26f;
        const int HouseColumns = 5;
        // Lit windows, as floor (0 = level with the player) and column. The first is his.
        static readonly Vector2Int[] LitWindows =
        {
            new Vector2Int(0, 3), new Vector2Int(2, 0), new Vector2Int(2, 1), new Vector2Int(1, 4), new Vector2Int(0, 0), new Vector2Int(-1, 1), new Vector2Int(-1, 2),
            new Vector2Int(-2, 4), new Vector2Int(-3, 0), new Vector2Int(-3, 3), new Vector2Int(-4, 2), new Vector2Int(-5, 1), new Vector2Int(-5, 4),
        };

        /// <summary>
        /// A narrow block of flats about 30 m from the player with real rooms behind its windows: a dozen are
        /// lit, people cross two of them, and in one somebody stands still (<see cref="Watcher"/>).
        /// </summary>
        void BuildHouse(float street)
        {
            var house = new GameObject("House Across").transform;
            house.SetParent(_root, false);
            bool alongX = _outCity.x > 0.5f;
            house.localPosition = alongX ? new Vector3(HouseAway, 0f, _acrossAt) : new Vector3(_acrossAt, 0f, HouseAway);
            house.localRotation = Quaternion.LookRotation(_outCity, Vector3.up);     // +z away from the hotel

            const float half = 6f, pitch = 3.2f, sill = 0.4f, head = 2.7f, bay = half * 2f / HouseColumns, base0 = -1f;
            const int low = -6, high = 3;
            float FloorAt(int f) => base0 + f * pitch;
            var wall = new Color(0.27f, 0.25f, 0.25f);
            var dark = new Color(0.05f, 0.05f, 0.065f);
            var mb = new CityMesh();
            float open = FloorAt(low) + sill, top = FloorAt(high) + sill;
            mb.Box(new Vector3(-half, street + 0.15f, 0f), new Vector3(half, open, 12f), wall, 1f, 41f);        // below: ordinary windows
            mb.Box(new Vector3(-half, open, 1.1f), new Vector3(half, top + 1f, 12f), dark, 0f, 0f);             // back of the rooms
            for (int f = low + 1; f <= high; f++)
                mb.Box(new Vector3(-half, FloorAt(f - 1) + head, 0f), new Vector3(half, FloorAt(f) + sill, 1.1f), wall, 0f, 0f);
            for (int c = 0; c <= HouseColumns; c++)
            {
                float x = -half + c * bay;
                mb.Box(new Vector3(Mathf.Max(-half, x - 0.16f), open, 0f), new Vector3(Mathf.Min(half, x + 0.16f), top, c == 0 || c == HouseColumns ? 1.1f : 0.25f), wall, 0f, 0f);
            }
            float Middle(int c) => -half + (c + 0.5f) * bay;
            void Lamp(CityMesh to, Vector2Int w, Color colour) =>
                to.Box(new Vector3(Middle(w.y) - bay * 0.5f + 0.05f, FloorAt(w.x) + sill, 1.06f), new Vector3(Middle(w.y) + bay * 0.5f - 0.05f, FloorAt(w.x) + head, 1.09f), colour, 7f, w.x * 3f + w.y);
            var warm = new Color(0.62f, 0.45f, 0.26f);
            for (int i = 1; i < LitWindows.Length; i++) Lamp(mb, LitWindows[i], warm * (0.75f + 0.05f * (i % 5)));
            Part("House Mesh", house, mb);
            var his = new CityMesh();
            Lamp(his, LitWindows[0], warm * 1.05f);
            var light = Part("Watcher's Light", house, his);

            foreach (int i in new[] { 1, 5 })       // these two are pairs of lit windows side by side
            {
                var w = LitWindows[i];
                var who = Watcher.Figure("Neighbour", house, new Vector3(Middle(w.y), FloorAt(w.x), 0.7f), Vector3.back, CityMaterial, false).AddComponent<Neighbour>();
                who.From = Middle(w.y) - bay * 0.45f;
                who.To = Middle(w.y + 1) + bay * 0.45f;
                who.Speed = i == 1 ? 0.75f : 0.5f;
            }
            Watch(Watcher.Figure("Watcher", house, new Vector3(Middle(LitWindows[0].y), FloorAt(0), 0.6f), Vector3.back, CityMaterial, Story.PlayerDeeds.TenthMan == "spared"), light);
        }

        GameObject Part(string name, Transform parent, CityMesh mb)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh(name);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = CityMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        void Watch(GameObject figure, GameObject light)
        {
            var w = figure.AddComponent<Watcher>();
            w.Light = light;
            w.Breacher = Breacher;
            w.Room = transform;
        }

        // ------------------------------------------------------------------ lights and traffic

        void BuildLights(float street)
        {
            // Street lamps: static glows along both kerbs, matching the light pools painted on the road.
            var lamps = NewParticles("Street Lamps", 6000, false);
            lamps.Play();
            var ep = new ParticleSystem.EmitParams { startLifetime = 1e6f, startSize = 2.2f, startColor = new Color(1f, 0.72f, 0.42f, 0.9f), velocity = Vector3.zero };
            int n = Mathf.CeilToInt(TrafficRadius / BlockPitch);
            int count = 0;
            for (int k = -n; k <= n; k++)
            {
                float c = RoadCentre(k);
                for (float s = -Mathf.Floor(TrafficRadius / 22f) * 22f + 11f; s < TrafficRadius; s += 22f)   // same 22 m phase as the pools in Ri/City
                    foreach (float side in new[] { -6.4f, 6.4f })
                    {
                        ep.position = new Vector3(c + side, street + 6f, s); lamps.Emit(ep, 1);
                        ep.position = new Vector3(s, street + 6f, c + side); lamps.Emit(ep, 1);
                        count += 2;
                    }
            }

            // Traffic: one stream per lane, white headlights one way, red tail lights the other.
            int streams = 0;
            for (int k = -n; k <= n; k++)
            {
                float c = RoadCentre(k);
                foreach (var dir in new[] { 1f, -1f })
                {
                    Color col = dir > 0 ? new Color(1f, 0.95f, 0.85f, 1f) : new Color(1f, 0.12f, 0.08f, 1f);
                    float lane = dir * 2.8f;
                    Traffic(new Vector3(c + lane, street + 0.9f, -dir * TrafficRadius), new Vector3(0f, 0f, dir), col);
                    Traffic(new Vector3(-dir * TrafficRadius, street + 0.95f, c - lane), new Vector3(dir, 0f, 0f), col);
                    streams += 2;
                }
            }
            Debug.Log($"{Tag} {count} street lamps, {streams} traffic lanes");
        }

        void Traffic(Vector3 start, Vector3 dir, Color col)
        {
            var ps = NewParticles("Traffic", 200, true);
            ps.transform.localPosition = start;
            ps.transform.localRotation = Quaternion.LookRotation(dir);
            var main = ps.main;
            float speed = Mathf.Lerp(7f, 13f, (float)_rng.NextDouble());
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.85f, speed * 1.1f);
            float life = TrafficRadius * 2f / (speed * 0.85f);
            main.startLifetime = life;
            main.duration = life;   // prewarm simulates one duration, so the lane starts full
            main.startSize = new ParticleSystem.MinMaxCurve(1.1f, 1.6f);
            main.startColor = col;
            var emission = ps.emission;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(Mathf.Lerp(0.25f, 0.8f, (float)_rng.NextDouble()));
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.3f, 0.1f, 0.1f);
            ps.Play();
        }

        ParticleSystem NewParticles(string name, int max, bool loop)
        {
            var ps = new GameObject(name).AddComponent<ParticleSystem>();
            ps.transform.SetParent(_root, false);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = loop;
            main.prewarm = loop;
            main.duration = loop ? 5f : 1f;
            main.playOnAwake = false;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = GlowMaterial;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            pr.maxParticleSize = 5f;
            return ps;
        }

        // ------------------------------------------------------------------ sky and sound

        void BuildSky()
        {
            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sky.name = "Night Sky";
            Destroy(sky.GetComponent<Collider>());
            sky.transform.SetParent(_root, false);
            sky.transform.localScale = Vector3.one * 2400f;
            var r = sky.GetComponent<MeshRenderer>();
            r.sharedMaterial = SkyMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            _sky = sky.transform;
            var cam = Camera.main;
            if (cam != null && cam.farClipPlane < 1500f) { _oldFar = cam.farClipPlane; cam.farClipPlane = 1500f; }
        }

        void BuildAmbience()
        {
            var go = new GameObject("City Ambience");
            go.transform.SetParent(_root, false);
            go.transform.localPosition = new Vector3(3f, -10f, 3f);
            _ambience = go.AddComponent<AudioSource>();
            _ambience.clip = Story.ProceduralSfx.CityHum();
            _ambience.loop = true;
            _ambience.spatialBlend = 0.6f;
            _ambience.volume = 0f;
            _ambience.dopplerLevel = 0f;
            _ambience.Play();
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (_sky != null && cam != null) _sky.position = cam.transform.position;
        }

        // ------------------------------------------------------------------ the walls open

        /// <summary>Opens the glass walls one at a time (the wider first). Wait on the coroutine.</summary>
        public IEnumerator OpenGlass(RoomModel room, Vector3 player, float secondsEach)
        {
            foreach (var w in GlassWalls)
            {
                Vector3 inward = RoomGeometry.InwardNormal(room, w, player);
                float width = RoomGeometry.HalfWidth(w) * 2f - 0.08f;
                float height = Mathf.Max(2f, w.size.y) - 0.04f;
                Vector3 c = w.center;
                c.y = room.FloorY + height * 0.5f + 0.01f;
                Breacher.Open("glass", c, inward, width, height, secondsEach);
                StartCoroutine(Pane(c, inward, width, height, secondsEach));
                if (_ambience != null) StartCoroutine(FadeAudio(_ambience, Mathf.Min(0.55f, _ambience.volume + 0.3f), secondsEach));
                Debug.Log($"{Tag} {w.label} {w.id} turns to glass: {width:F1} x {height:F1} m");
                yield return new WaitForSeconds(secondsEach + 0.8f);
            }
        }

        IEnumerator Pane(Vector3 centre, Vector3 inward, float width, float height, float seconds)
        {
            var root = new GameObject("Glass Pane").transform;
            root.SetParent(_root.parent, false);
            root.localPosition = centre + inward * 0.04f;
            root.localRotation = Quaternion.LookRotation(-inward, Vector3.up);
            var glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glass.name = "Glass";
            Destroy(glass.GetComponent<Collider>());
            glass.transform.SetParent(root, false);
            glass.transform.localScale = new Vector3(width, height, 1f);
            var gr = glass.GetComponent<MeshRenderer>();
            gr.sharedMaterial = GlassMaterial;
            gr.shadowCastingMode = ShadowCastingMode.Off;
            _panes.Add(root.gameObject);

            // Mullions every ~1.5 m, and top and bottom rails.
            var bars = new List<GameObject>();
            int count = Mathf.Max(1, Mathf.RoundToInt(width / 1.5f));
            for (int i = 0; i <= count; i++)
                bars.Add(Bar(root, new Vector3(-width * 0.5f + width * i / count, 0f, -0.02f), new Vector3(0.05f, height, 0.07f)));
            bars.Add(Bar(root, new Vector3(0f, height * 0.5f - 0.03f, -0.02f), new Vector3(width, 0.06f, 0.07f)));
            bars.Add(Bar(root, new Vector3(0f, -height * 0.5f + 0.05f, -0.02f), new Vector3(width, 0.1f, 0.09f)));

            var block = new MaterialPropertyBlock();
            int openId = Shader.PropertyToID("_Open");
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / seconds);
                block.SetFloat(openId, u);
                gr.SetPropertyBlock(block);
                foreach (var b in bars) b.transform.localScale = new Vector3(b.transform.localScale.x, b.transform.localScale.y, 0.07f * u + 0.001f);
                yield return null;
            }
            block.SetFloat(openId, 1f);
            gr.SetPropertyBlock(block);
        }

        readonly List<GameObject> _panes = new List<GameObject>();

        GameObject Bar(Transform parent, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Mullion";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = FrameMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        IEnumerator FadeAudio(AudioSource src, float to, float seconds)
        {
            float from = src.volume;
            for (float t = 0f; t < seconds; t += Time.deltaTime) { src.volume = Mathf.Lerp(from, to, t / seconds); yield return null; }
            src.volume = to;
        }

        public void Teardown()
        {
            if (_root != null) Destroy(_root.gameObject);
            foreach (var p in _panes) if (p != null) Destroy(p);
            _panes.Clear();
            var cam = Camera.main;
            if (_oldFar > 0f && cam != null) cam.farClipPlane = _oldFar;
            _oldFar = -1f;
            Built = false;
        }


        // ------------------------------------------------------------------ the parking garage (steps 22-23)

        /// <summary>
        /// Swaps the city for a dim parking garage on the same floor level, seen through the same
        /// openings (the glass is gone: the walls are simply open). Concrete floor with bays, pillars,
        /// strip lights, parked cars, B2 signs. Uses the city's frame, so it fits any room the same way.
        /// </summary>
        public void BuildGarage()
        {
            if (_root == null) { Debug.LogWarning($"{Tag} no city frame: build the city first"); return; }
            foreach (Transform c in _root) Destroy(c.gameObject);
            foreach (var p in _panes) if (p != null) Destroy(p);
            _panes.Clear();
            _sky = null;
            _rng = new System.Random(Seed + 1);
            float R() => (float)_rng.NextDouble();

            var mb = new CityMesh();
            const float size = 34f, ceiling = 3.0f;
            var concrete = new Color(0.42f, 0.42f, 0.43f);
            mb.Plane(-size, -size, size, size, 0.002f, true, concrete, 6f, 0f);
            mb.Plane(-size, -size, size, size, ceiling, false, concrete * 0.8f, 0f, 0f);
            // Outer walls.
            var wall = new Color(0.36f, 0.36f, 0.37f);
            mb.Box(new Vector3(size, 0f, -size), new Vector3(size + 0.3f, ceiling, size), wall, 0f, 0f);
            mb.Box(new Vector3(-size, 0f, size), new Vector3(size, ceiling, size + 0.3f), wall, 0f, 0f);
            mb.Box(new Vector3(-size - 0.3f, 0f, -size), new Vector3(-size, ceiling, size), wall, 0f, 0f);
            mb.Box(new Vector3(-size, 0f, -size - 0.3f), new Vector3(size, ceiling, -size), wall, 0f, 0f);
            // Pillars on an 8 m grid, kept clear of the openings and of the room itself.
            for (float x = -28f; x <= 28f; x += 8f)
                for (float z = -28f; z <= 28f; z += 8f)
                {
                    if (x < 2.5f && z < 2.5f) continue;
                    mb.Box(new Vector3(x - 0.3f, 0f, z - 0.3f), new Vector3(x + 0.3f, ceiling, z + 0.3f), wall * 1.1f, 0f, 0f);
                    mb.Box(new Vector3(x - 0.31f, 0.6f, z - 0.31f), new Vector3(x + 0.31f, 0.9f, z + 0.31f), new Color(0.9f, 0.75f, 0.1f), 0f, 0f);   // painted band
                }
            // Strip lights in rows (the floor shader pools light under them).
            for (float x = -28.6f; x < size; x += 5.2f)        // centred on the floor shader's light pools
                for (float z = -28f; z < size; z += 8f)
                {
                    if (x < 0.5f && z < 0.5f) continue;
                    mb.Box(new Vector3(x - 0.08f, ceiling - 0.08f, z - 0.75f), new Vector3(x + 0.08f, ceiling - 0.02f, z + 0.75f), new Color(0.95f, 0.97f, 1f), 7f, R() * 10f);
                }
            // Parked cars in the bays (2.6 m wide, nose to the walls and pillars).
            Color[] paint = { new Color(0.12f, 0.12f, 0.13f), new Color(0.75f, 0.75f, 0.77f), new Color(0.1f, 0.15f, 0.3f), new Color(0.5f, 0.06f, 0.06f), new Color(0.85f, 0.85f, 0.82f) };
            int cars = 0;
            for (float x = 3.9f; x < size - 2f; x += 2.6f)
                foreach (float z in new[] { 6f, 14f, 22f, -10f, -18f })
                {
                    if (R() < 0.35f) continue;
                    Car(mb, new Vector3(x, 0f, z), paint[_rng.Next(paint.Length)]);
                    cars++;
                }
            for (float z = 3.9f; z < size - 2f; z += 2.6f)
                foreach (float x in new[] { -10f, -18f })
                {
                    if (R() < 0.35f) continue;
                    Car(mb, new Vector3(x, 0f, z), paint[_rng.Next(paint.Length)]);
                    cars++;
                }
            // Level signs.
            mb.Box(new Vector3(6f, 2.3f, 0.2f), new Vector3(7.6f, 2.8f, 0.3f), new Color(0.1f, 0.9f, 0.4f), 2f, 2f);
            mb.Box(new Vector3(0.2f, 2.3f, 6f), new Vector3(0.3f, 2.8f, 7.6f), new Color(0.1f, 0.9f, 0.4f), 2f, 3f);

            var mesh = mb.ToMesh("Garage Mesh");
            var go = new GameObject("Garage Mesh");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GarageMaterial != null ? GarageMaterial : CityMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // Beside a far pillar, on the line out through the first opened wall: somebody standing still.
            float aside = -4f - 0.62f;
            bool alongX = _outCity.x > 0.5f;
            Vector3 by = alongX ? new Vector3(12f, 0f, aside) : new Vector3(aside, 0f, 12f);
            Watch(Watcher.Figure("Watcher", _root, by, -_outCity, mr.sharedMaterial, Story.PlayerDeeds.TenthMan == "spared"), null);

            var hum = new GameObject("Garage Hum");
            hum.transform.SetParent(_root, false);
            hum.transform.localPosition = new Vector3(4f, 1.5f, 4f);
            _ambience = hum.AddComponent<AudioSource>();
            _ambience.clip = Story.ProceduralSfx.CityHum();
            _ambience.loop = true;
            _ambience.pitch = 0.55f;
            _ambience.volume = 0.25f;
            _ambience.spatialBlend = 0.5f;
            _ambience.Play();
            Debug.Log($"{Tag} garage built: {mesh.vertexCount} vertices, {cars} parked cars");
        }

        static void Car(CityMesh mb, Vector3 at, Color paint)
        {
            // A parked box car, 1.8 x 4.4 m along z, cabin on top.
            Vector3 half = new Vector3(0.9f, 0f, 2.2f);
            mb.Box(new Vector3(at.x - half.x, 0.18f, at.z - half.z), new Vector3(at.x + half.x, 0.85f, at.z + half.z), paint, 0f, 0f);
            mb.Box(new Vector3(at.x - half.x + 0.1f, 0.85f, at.z - 1.0f), new Vector3(at.x + half.x - 0.1f, 1.38f, at.z + 0.9f), paint * 0.55f, 0f, 0f);
            mb.Box(new Vector3(at.x - half.x + 0.15f, 0.55f, at.z + half.z), new Vector3(at.x - half.x + 0.45f, 0.7f, at.z + half.z + 0.02f), new Color(1f, 0.15f, 0.1f), 2f, 0f);   // tail lights
            mb.Box(new Vector3(at.x + half.x - 0.45f, 0.55f, at.z + half.z), new Vector3(at.x + half.x - 0.15f, 0.7f, at.z + half.z + 0.02f), new Color(1f, 0.15f, 0.1f), 2f, 0f);
        }

        /// <summary>The city frame's directions in room space: out through glass wall 1 (x) and 2 (z).</summary>
        public Vector3 FrameRight => _root != null ? _root.localRotation * Vector3.right : Vector3.right;
        /// <summary>Straight out through the first opened wall, in room space.</summary>
        public Vector3 FrameOut => _root != null ? _out : Vector3.forward;
        public Vector3 FrameForward => _root != null ? _root.localRotation * Vector3.forward : Vector3.forward;

        // ------------------------------------------------------------------ mesh building

        /// <summary>One combined mesh for the whole city (one draw call): boxes and road strips.</summary>
        public class CityMesh
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Vector3> _n = new List<Vector3>();
            readonly List<Color> _c = new List<Color>();
            readonly List<Vector2> _uv0 = new List<Vector2>();
            readonly List<Vector2> _uv1 = new List<Vector2>();
            readonly List<int> _t = new List<int>();
            public int Buildings;

            /// <summary>An axis-aligned box without a bottom. uv0 = (metres along the face, metres up from the box base).</summary>
            public void Box(Vector3 lo, Vector3 hi, Color col, float kind, float seed)
            {
                float h = hi.y - lo.y;
                float sx = hi.x - lo.x, sz = hi.z - lo.z;
                // -z face (normal -z), +x, +z, -x: walk round so "along" is continuous.
                Quad(new Vector3(hi.x, lo.y, lo.z), new Vector3(lo.x, lo.y, lo.z), new Vector3(lo.x, hi.y, lo.z), new Vector3(hi.x, hi.y, lo.z), Vector3.back, col, kind, seed, 0f, sx, h);
                Quad(new Vector3(hi.x, lo.y, hi.z), new Vector3(hi.x, lo.y, lo.z), new Vector3(hi.x, hi.y, lo.z), new Vector3(hi.x, hi.y, hi.z), Vector3.right, col, kind, seed, sx, sz, h);
                Quad(new Vector3(lo.x, lo.y, hi.z), new Vector3(hi.x, lo.y, hi.z), new Vector3(hi.x, hi.y, hi.z), new Vector3(lo.x, hi.y, hi.z), Vector3.forward, col, kind, seed, sx + sz, sx, h);
                Quad(new Vector3(lo.x, lo.y, lo.z), new Vector3(lo.x, lo.y, hi.z), new Vector3(lo.x, hi.y, hi.z), new Vector3(lo.x, hi.y, lo.z), Vector3.left, col, kind, seed, sx * 2f + sz, sz, h);
                // Roof.
                Quad(new Vector3(lo.x, hi.y, lo.z), new Vector3(lo.x, hi.y, hi.z), new Vector3(hi.x, hi.y, hi.z), new Vector3(hi.x, hi.y, lo.z), Vector3.up, col * 0.85f, kind == 2f || kind == 3f ? kind : 0f, seed, 0f, sx, sz);
            }

            /// <summary>A flat rectangle at height y facing up (floor) or down (ceiling); uv0 = (x, z) in metres.</summary>
            public void Plane(float x0, float z0, float x1, float z1, float y, bool up, Color col, float kind, float seed)
            {
                int i = _v.Count;
                _v.Add(new Vector3(x0, y, z0)); _v.Add(new Vector3(x1, y, z0)); _v.Add(new Vector3(x1, y, z1)); _v.Add(new Vector3(x0, y, z1));
                _uv0.Add(new Vector2(x0, z0)); _uv0.Add(new Vector2(x1, z0)); _uv0.Add(new Vector2(x1, z1)); _uv0.Add(new Vector2(x0, z1));
                Vector3 n = up ? Vector3.up : Vector3.down;
                for (int k = 0; k < 4; k++) { _n.Add(n); _c.Add(col); _uv1.Add(new Vector2(seed, kind)); }
                bool cw = Vector3.Dot(Vector3.Cross(_v[i + 1] - _v[i], _v[i + 2] - _v[i]), n) > 0f;
                if (cw) { _t.Add(i); _t.Add(i + 1); _t.Add(i + 2); _t.Add(i); _t.Add(i + 2); _t.Add(i + 3); }
                else { _t.Add(i); _t.Add(i + 2); _t.Add(i + 1); _t.Add(i); _t.Add(i + 3); _t.Add(i + 2); }
            }

            /// <summary>A flat road strip centred on <paramref name="centre"/>, running along <paramref name="along"/>.</summary>
            public void Road(Vector3 centre, Vector3 along, Vector3 across, float halfLength, float width, Color col)
            {
                Vector3 a = along * halfLength, w = across * (width * 0.5f);
                int i = _v.Count;
                _v.Add(centre - a - w); _v.Add(centre - a + w); _v.Add(centre + a + w); _v.Add(centre + a - w);
                float alongStart = Vector3.Dot(centre - a, along), alongEnd = Vector3.Dot(centre + a, along);
                _uv0.Add(new Vector2(alongStart, -width * 0.5f)); _uv0.Add(new Vector2(alongStart, width * 0.5f));
                _uv0.Add(new Vector2(alongEnd, width * 0.5f)); _uv0.Add(new Vector2(alongEnd, -width * 0.5f));
                for (int k = 0; k < 4; k++) { _n.Add(Vector3.up); _c.Add(col); _uv1.Add(new Vector2(0f, 4f)); }
                // Wind so the face points up whichever way along/across go.
                bool up = Vector3.Dot(Vector3.Cross(_v[i + 1] - _v[i], _v[i + 2] - _v[i]), Vector3.up) > 0f;
                if (up) { _t.Add(i); _t.Add(i + 1); _t.Add(i + 2); _t.Add(i); _t.Add(i + 2); _t.Add(i + 3); }
                else { _t.Add(i); _t.Add(i + 2); _t.Add(i + 1); _t.Add(i); _t.Add(i + 3); _t.Add(i + 2); }
            }

            // Corners in order bottom-left, bottom-right, top-right, top-left as seen from outside.
            void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, Color col, float kind, float seed, float u0, float width, float height)
            {
                int i = _v.Count;
                _v.Add(p0); _v.Add(p1); _v.Add(p2); _v.Add(p3);
                _uv0.Add(new Vector2(u0, 0f)); _uv0.Add(new Vector2(u0 + width, 0f)); _uv0.Add(new Vector2(u0 + width, height)); _uv0.Add(new Vector2(u0, height));
                for (int k = 0; k < 4; k++) { _n.Add(normal); _c.Add(col); _uv1.Add(new Vector2(seed, kind)); }
                // Unity's front faces wind clockwise as seen from outside, which makes
                // Cross(p1 - p0, p2 - p0) point along the outward normal.
                bool front = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) > 0f;
                if (front) { _t.Add(i); _t.Add(i + 1); _t.Add(i + 2); _t.Add(i); _t.Add(i + 2); _t.Add(i + 3); }
                else { _t.Add(i); _t.Add(i + 2); _t.Add(i + 1); _t.Add(i); _t.Add(i + 3); _t.Add(i + 2); }
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                m.SetVertices(_v);
                m.SetNormals(_n);
                m.SetColors(_c);
                m.SetUVs(0, _uv0);
                m.SetUVs(1, _uv1);
                m.SetTriangles(_t, 0);
                m.RecalculateBounds();
                return m;
            }
        }
    }
}

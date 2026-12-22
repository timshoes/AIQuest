using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Ri.AIQuest.Room
{
    /// <summary>
    /// Ways across the floor that go round the furniture, for any mapped room. A 12 cm grid over the
    /// room, blocked near furniture and outside the walls; shortest way, then pulled straight.
    /// Real furniture that isn't in the room data can't be avoided.
    /// </summary>
    public class RoomPath
    {
        const float Cell = 0.12f;

        readonly bool[] _blocked;
        readonly int _w, _h;
        readonly float _x0, _z0;

        public RoomPath(RoomModel room, float bodyRadius = 0.24f)
        {
            var b = RoomPlan.Extent(room, Vector3.right, Vector3.forward);
            _x0 = b.minU; _z0 = b.minV;
            _w = Mathf.Max(1, (int)(b.width / Cell) + 1);
            _h = Mathf.Max(1, (int)(b.depth / Cell) + 1);
            _blocked = new bool[_w * _h];
            bool walls = room.WithLabel("WALL").Count() >= 3;
            for (int i = 0; i < _blocked.Length; i++)
            {
                Vector3 p = Point(i, room.FloorY);
                _blocked[i] = !RoomGeometry.FloorClear(room, p, bodyRadius) || walls && RoomGeometry.InsideWalls(room, p) == 0;
            }
        }

        Vector3 Point(int i, float y) => new Vector3(_x0 + (i % _w) * Cell, y, _z0 + (i / _w) * Cell);
        int Index(Vector3 p)
        {
            int x = Mathf.RoundToInt((p.x - _x0) / Cell), z = Mathf.RoundToInt((p.z - _z0) / Cell);
            return x < 0 || z < 0 || x >= _w || z >= _h ? -1 : z * _w + x;
        }

        /// <summary>True if a body can stand here.</summary>
        public bool Free(Vector3 p) { int i = Index(p); return i >= 0 && !_blocked[i]; }

        /// <summary>The nearest place to <paramref name="p"/> where a body can stand, or the point itself if there is none close by.</summary>
        public Vector3 NearestFree(Vector3 p)
        {
            int i = Free(p) ? -1 : Nearest(p);
            return i < 0 ? p : Point(i, p.y);
        }

        /// <summary>
        /// Points to walk through, ending at <paramref name="to"/>. Keeps <paramref name="keepOff"/> metres from
        /// the player where it can. A straight line if there is no way round (better than standing still).
        /// </summary>
        public List<Vector3> Find(Vector3 from, Vector3 to, Vector3 player, float keepOff)
        {
            int start = Nearest(from), goal = Nearest(to);
            var straight = new List<Vector3> { to };
            if (start < 0 || goal < 0 || start == goal) return straight;
            if (Clear(from, to, player, keepOff)) return straight;

            var cost = new Dictionary<int, float> { [start] = 0f };
            var came = new Dictionary<int, int>();
            var done = new HashSet<int>();
            var open = new SortedSet<(float f, int i)> { (0f, start) };
            Vector3 end = Point(goal, 0f);
            while (open.Count > 0)
            {
                var (_, at) = open.Min;
                open.Remove(open.Min);
                if (at == goal) break;
                if (!done.Add(at)) continue;
                int ax = at % _w, az = at / _w;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        int x = ax + dx, z = az + dz;
                        if (dx == 0 && dz == 0 || x < 0 || z < 0 || x >= _w || z >= _h) continue;
                        int n = z * _w + x;
                        if (_blocked[n] || done.Contains(n)) continue;
                        if (dx != 0 && dz != 0 && (_blocked[az * _w + x] || _blocked[z * _w + ax])) continue;   // no cutting corners
                        Vector3 p = Point(n, 0f);
                        float close = keepOff - RoomGeometry.Flat(p - player).magnitude;
                        float step = Cell * (dx != 0 && dz != 0 ? 1.414f : 1f) * (close > 0f ? 1f + close * 12f : 1f);
                        float c = cost[at] + step;
                        if (cost.TryGetValue(n, out float old) && old <= c) continue;
                        cost[n] = c;
                        came[n] = at;
                        open.Add((c + (p - end).magnitude, n));
                    }
            }
            if (!came.ContainsKey(goal)) return straight;
            var cells = new List<Vector3>();
            for (int i = goal; i != start; i = came[i]) cells.Add(Point(i, to.y));
            cells.Reverse();

            // Pull it straight: from each corner, go to the furthest point in a clear line.
            var path = new List<Vector3>();
            Vector3 here = from;
            int k = 0;
            while (k < cells.Count)
            {
                int far = k;
                for (int j = cells.Count - 1; j > k; j--)
                    if (Clear(here, cells[j], player, keepOff)) { far = j; break; }
                here = cells[far];
                path.Add(here);
                k = far + 1;
            }
            if (path.Count > 0) path[path.Count - 1] = to; else path.Add(to);
            return path;
        }

        bool Clear(Vector3 a, Vector3 b, Vector3 player, float keepOff)
        {
            Vector3 d = RoomGeometry.Flat(b - a);
            int steps = Mathf.Max(1, (int)(d.magnitude / (Cell * 0.5f)));
            for (int s = 1; s < steps; s++)
            {
                Vector3 p = a + d * ((float)s / steps);
                int i = Index(p);
                if (i < 0 || _blocked[i]) return false;
                if (RoomGeometry.Flat(p - player).magnitude < keepOff * 0.95f) return false;
            }
            return true;
        }

        /// <summary>The nearest free cell (hiding spots sit close to furniture), within about a metre.</summary>
        int Nearest(Vector3 p)
        {
            int cx = Mathf.Clamp(Mathf.RoundToInt((p.x - _x0) / Cell), 0, _w - 1), cz = Mathf.Clamp(Mathf.RoundToInt((p.z - _z0) / Cell), 0, _h - 1);
            int best = -1;
            float bestD = float.MaxValue;
            for (int r = 0; r <= 8 && best < 0; r++)
                for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(_w - 1, cx + r); x++)
                    for (int z = Mathf.Max(0, cz - r); z <= Mathf.Min(_h - 1, cz + r); z++)
                    {
                        int i = z * _w + x;
                        if (_blocked[i]) continue;
                        float d = RoomGeometry.Flat(Point(i, 0f) - p).sqrMagnitude;
                        if (d < bestD) { bestD = d; best = i; }
                    }
            return best;
        }
    }
}

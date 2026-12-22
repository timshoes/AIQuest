using System.Linq;
using UnityEngine;

namespace Ri.AIQuest.Room
{
    /// <summary>
    /// Shared geometry helpers on room data (tracking space). Orientation of wall-mounted things is
    /// derived from positions, not reported rotations, because PICO Emulator 6.3.0 reports identity
    /// rotations for planes.
    /// </summary>
    public static class RoomGeometry
    {
        public static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        public static Vector3 DirOr(Vector3 v, Vector3 fallback)
        {
            v = Flat(v);
            if (v.sqrMagnitude > 1e-4f) return v.normalized;
            fallback = Flat(fallback);
            return fallback.sqrMagnitude > 1e-4f ? fallback.normalized : Vector3.forward;
        }

        /// <summary>Average of the wall centres (the room's middle), else the floor centre, else the fallback.</summary>
        public static Vector3 Centre(RoomModel room, Vector3 fallback)
        {
            var walls = room.WithLabel("WALL").ToList();
            if (walls.Count >= 2)
            {
                Vector3 c = Vector3.zero;
                foreach (var w in walls) c += w.center;
                return c / walls.Count;
            }
            var floor = room.WithLabel("FLOOR").FirstOrDefault();
            return floor != null ? floor.center : fallback;
        }

        /// <summary>The wall a door, window or screen sits on (or the entity itself if it is a wall).</summary>
        public static RoomEntity HostWall(RoomModel room, RoomEntity e, Vector3 fallback)
        {
            if (string.Equals(e.label, "WALL", System.StringComparison.OrdinalIgnoreCase)) return e;
            Vector3 centre = Centre(room, fallback);
            return room.WithLabel("WALL").OrderBy(w =>
            {
                Vector3 n = Flat(centre - w.center);
                float plane = n.sqrMagnitude > 1e-4f ? Mathf.Abs(Vector3.Dot(e.center - w.center, n.normalized)) : 0f;
                return plane + 0.1f * Flat(e.center - w.center).magnitude;
            }).FirstOrDefault();
        }

        /// <summary>Horizontal unit vector from a wall (or something on it) into the room.</summary>
        public static Vector3 InwardNormal(RoomModel room, RoomEntity e, Vector3 fallback)
        {
            Vector3 centre = Centre(room, fallback);
            var wall = HostWall(room, e, fallback);
            Vector3 dir = Flat(centre - (wall != null ? wall.center : e.center));
            if (dir.sqrMagnitude < 1e-4f) dir = Flat(fallback - e.center);
            return dir.sqrMagnitude < 1e-4f ? Vector3.forward : dir.normalized;
        }

        /// <summary>Horizontal unit vector along the wall's width.</summary>
        public static Vector3 Along(Vector3 inward) => Vector3.Cross(Vector3.up, inward).normalized;

        /// <summary>The wall's half width along <see cref="Along"/>: its larger horizontal size.</summary>
        public static float HalfWidth(RoomEntity wall) => Mathf.Max(wall.size.x, wall.size.z) * 0.5f;

        /// <summary>
        /// True if a footprint of radius <paramref name="clear"/> m in front of the point (inside the room)
        /// is free of furniture. Used to keep the blast hole and entry paths open.
        /// </summary>
        public static bool FloorClear(RoomModel room, Vector3 point, float clear)
        {
            foreach (var f in room.Furniture)
            {
                Vector3 local = Quaternion.Inverse(f.rotation) * (point - f.center);
                Vector3 half = f.size * 0.5f;
                float dx = Mathf.Max(0f, Mathf.Abs(local.x) - half.x);
                float dz = Mathf.Max(0f, Mathf.Abs(local.z) - half.z);
                if (dx * dx + dz * dz < clear * clear) return false;
            }
            return true;
        }
    }
}

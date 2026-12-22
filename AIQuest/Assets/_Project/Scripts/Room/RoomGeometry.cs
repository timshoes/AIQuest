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
            return room.WithLabel("WALL").OrderBy(w =>
            {
                float plane = Mathf.Abs(Vector3.Dot(Flat(e.center - w.center), WallAxis(room, w, fallback)));
                float along = Mathf.Max(0f, Flat(e.center - w.center).magnitude - HalfWidth(w));   // beyond the wall's end
                return plane + along + 0.1f * Flat(e.center - w.center).magnitude;
            }).FirstOrDefault();
        }

        /// <summary>
        /// Horizontal unit vector from a wall (or something on it) into the room. Works for rooms that
        /// are not rectangles (an L shape): the wall's facing axis comes from its reported rotation
        /// (or, when that is clearly wrong, as with PICO Emulator 6.3.0's identity rotations, from the
        /// direction to the room's middle), and the side is chosen by an inside-the-walls test.
        /// </summary>
        public static Vector3 InwardNormal(RoomModel room, RoomEntity e, Vector3 fallback)
        {
            var wall = HostWall(room, e, fallback) ?? e;
            Vector3 axis = WallAxis(room, wall, fallback);
            Vector3 probe = Flat(wall.center) + axis * 0.3f;
            int inside = InsideWalls(room, probe);
            if (inside > 0) return axis;
            if (inside == 0) return -axis;
            // No walls to test against: towards the middle.
            Vector3 centre = Centre(room, fallback);
            return Vector3.Dot(centre - wall.center, axis) >= 0f ? axis : -axis;
        }

        /// <summary>The wall's facing axis (either side), horizontal and normalised.</summary>
        public static Vector3 WallAxis(RoomModel room, RoomEntity wall, Vector3 fallback)
        {
            Vector3 toCentre = Flat(Centre(room, fallback) - wall.center);
            Vector3 fromRot = Flat(wall.rotation * Vector3.forward);
            if (fromRot.sqrMagnitude > 0.25f)
            {
                fromRot.Normalize();
                // PICO Emulator 6.3.0 reports identity rotations for every plane. An identity rotation
                // that puts the room's middle almost along the wall is that quirk: use the middle instead.
                bool identity = Quaternion.Angle(wall.rotation, Quaternion.identity) < 0.5f;
                if (!identity || toCentre.sqrMagnitude < 1e-4f || Mathf.Abs(Vector3.Dot(fromRot, toCentre.normalized)) > 0.3f) return fromRot;
            }
            if (toCentre.sqrMagnitude > 1e-4f) return toCentre.normalized;
            return fromRot.sqrMagnitude > 0.25f ? fromRot.normalized : Vector3.forward;
        }

        /// <summary>
        /// 1 if the point is inside the outline the walls draw (even-odd test, majority of three rays),
        /// 0 if outside, -1 if there are too few walls to say.
        /// </summary>
        public static int InsideWalls(RoomModel room, Vector3 p)
        {
            var walls = room.WithLabel("WALL").ToList();
            if (walls.Count < 3) return -1;
            int votes = 0;
            foreach (var dir in new[] { new Vector2(0.8191f, 0.5736f), new Vector2(-0.4226f, 0.9063f), new Vector2(-0.2588f, -0.9659f) })
            {
                int hits = 0;
                foreach (var w in walls)
                {
                    Vector3 axis = WallAxis(room, w, p);
                    Vector3 along = Vector3.Cross(Vector3.up, axis).normalized * HalfWidth(w);
                    Vector2 a = new Vector2(w.center.x - along.x, w.center.z - along.z);
                    Vector2 b = new Vector2(w.center.x + along.x, w.center.z + along.z);
                    if (RayHitsSegment(new Vector2(p.x, p.z), dir, a, b)) hits++;
                }
                if ((hits & 1) == 1) votes++;
            }
            return votes >= 2 ? 1 : 0;   // majority of three rays, so a ray through a corner can't decide it
        }

        static bool RayHitsSegment(Vector2 o, Vector2 d, Vector2 a, Vector2 b)
        {
            Vector2 e = b - a;
            float den = d.x * e.y - d.y * e.x;
            if (Mathf.Abs(den) < 1e-6f) return false;
            Vector2 ao = a - o;
            float t = (ao.x * e.y - ao.y * e.x) / den;     // along the ray
            float u = (ao.x * d.y - ao.y * d.x) / den;     // along the segment
            return t > 0f && u >= 0f && u <= 1f;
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

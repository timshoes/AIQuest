using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Ri.AIQuest.Room
{
    /// <summary>A place a character can crouch out of the player's sight, and where to step out to.</summary>
    public class HidingSpot
    {
        public RoomEntity Cover;
        public Vector3 Hide;      // feet, crouched behind the cover
        public Vector3 StepOut;   // feet, in view of the player
        public float CrouchHeight;
        public float Score;
        public override string ToString() =>
            $"behind {Cover.label} ({Cover.size.y:F2} m tall), hide ({Hide.x:F2},{Hide.z:F2}) -> out ({StepOut.x:F2},{StepOut.z:F2}), crouch {CrouchHeight:F2} m, score {Score:F1}";
    }

    /// <summary>
    /// Finds hiding spots from room data alone: for each piece of furniture, try its four sides, keep
    /// spots that are inside the room's walls and hidden from the player by the furniture (in plan view),
    /// prefer tall cover. A first version of what RoomStager will need in week 1.
    /// </summary>
    public static class HidingSpots
    {
        public static List<HidingSpot> Find(RoomModel room, Vector3 player, float radius = 0.22f)
        {
            var bounds = RoomBounds(room);
            var spots = new List<HidingSpot>();
            foreach (var cover in room.Furniture)
            {
                if (cover.size.y < 0.35f) continue;   // too low to hide even a crouching figure
                foreach (var dir in new[] { cover.Right, -cover.Right, cover.Forward, -cover.Forward })
                {
                    Vector3 d = new Vector3(dir.x, 0f, dir.z).normalized;
                    float reach = HalfExtentAlong(cover, d) + radius + 0.12f;
                    Vector3 hide = cover.center + d * reach;
                    hide.y = room.FloorY;
                    if (!Inside(bounds, hide, radius + 0.05f)) continue;
                    if (!BlocksView(cover, player, hide, radius)) continue;
                    if (OverlapsFurniture(room, cover, hide, radius)) continue;

                    // Step out sideways (perpendicular to the player's line of sight) on the roomier side.
                    Vector3 sight = hide - player; sight.y = 0f; sight.Normalize();
                    Vector3 side = Vector3.Cross(Vector3.up, sight);
                    float width = HalfExtentAlong(cover, side) + radius + 0.45f;
                    Vector3 outA = hide + side * width - sight * reach * 0.5f;
                    Vector3 outB = hide - side * width - sight * reach * 0.5f;
                    Vector3 stepOut = Inside(bounds, outA, radius) && !OverlapsFurniture(room, null, outA, radius) ? outA
                                    : Inside(bounds, outB, radius) && !OverlapsFurniture(room, null, outB, radius) ? outB
                                    : hide - sight * (reach * 2f);
                    stepOut.y = room.FloorY;

                    float crouch = Mathf.Clamp(cover.size.y * 0.85f, 0.35f, 1.7f);
                    float score = cover.size.y * 10f + (cover.label == "SOFA" ? 3f : 0f) + Vector3.Distance(player, hide) * 0.5f;
                    spots.Add(new HidingSpot { Cover = cover, Hide = hide, StepOut = stepOut, CrouchHeight = crouch, Score = score });
                }
            }
            return spots.OrderByDescending(s => s.Score).ToList();
        }

        public static float HalfExtentAlong(RoomEntity e, Vector3 dir)
        {
            Vector3 h = e.size * 0.5f;
            return Mathf.Abs(Vector3.Dot(e.Right, dir)) * h.x + Mathf.Abs(Vector3.Dot(e.Forward, dir)) * h.z;
        }

        /// <summary>XZ rectangle from the walls (or floor), or null if the room has neither.</summary>
        static Rect? RoomBounds(RoomModel room)
        {
            var walls = room.WithLabel("WALL").ToList();
            if (walls.Count >= 3)
            {
                float minX = walls.Min(w => w.center.x), maxX = walls.Max(w => w.center.x);
                float minZ = walls.Min(w => w.center.z), maxZ = walls.Max(w => w.center.z);
                return Rect.MinMaxRect(minX, minZ, maxX, maxZ);
            }
            var floor = room.WithLabel("FLOOR").FirstOrDefault();
            if (floor != null && floor.size.x > 0.5f)
                return new Rect(floor.center.x - floor.size.x / 2f, floor.center.z - floor.size.y / 2f, floor.size.x, floor.size.y);
            return null;
        }

        static bool Inside(Rect? bounds, Vector3 p, float margin)
        {
            if (bounds == null) return true;
            var b = bounds.Value;
            return p.x > b.xMin + margin && p.x < b.xMax - margin && p.z > b.yMin + margin && p.z < b.yMax - margin;
        }

        /// <summary>Plan-view test: does the line from the player to the spot pass through the cover's footprint?</summary>
        static bool BlocksView(RoomEntity cover, Vector3 player, Vector3 spot, float radius)
        {
            // Test both edges of the hidden figure, not only its centre.
            Vector3 sight = spot - player; sight.y = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, sight.normalized) * radius;
            return SegmentHitsBox(cover, player, spot + side) && SegmentHitsBox(cover, player, spot - side);
        }

        static bool SegmentHitsBox(RoomEntity box, Vector3 a, Vector3 b)
        {
            // Work in the box's local plan coordinates.
            Quaternion inv = Quaternion.Inverse(Quaternion.Euler(0f, box.rotation.eulerAngles.y, 0f));
            Vector3 la = inv * (a - box.center), lb = inv * (b - box.center);
            Vector2 p0 = new Vector2(la.x, la.z), p1 = new Vector2(lb.x, lb.z);
            Vector2 h = new Vector2(box.size.x * 0.5f, box.size.z * 0.5f);
            float t0 = 0f, t1 = 1f;
            Vector2 d = p1 - p0;
            for (int axis = 0; axis < 2; axis++)
            {
                float p = axis == 0 ? p0.x : p0.y, dd = axis == 0 ? d.x : d.y, e = axis == 0 ? h.x : h.y;
                if (Mathf.Abs(dd) < 1e-6f) { if (p < -e || p > e) return false; continue; }
                float ta = (-e - p) / dd, tb = (e - p) / dd;
                if (ta > tb) { var tmp = ta; ta = tb; tb = tmp; }
                t0 = Mathf.Max(t0, ta); t1 = Mathf.Min(t1, tb);
                if (t0 > t1) return false;
            }
            return true;
        }

        static bool OverlapsFurniture(RoomModel room, RoomEntity except, Vector3 p, float radius)
        {
            foreach (var f in room.Furniture)
            {
                if (f == except) continue;
                Quaternion inv = Quaternion.Inverse(Quaternion.Euler(0f, f.rotation.eulerAngles.y, 0f));
                Vector3 l = inv * (p - f.center);
                if (Mathf.Abs(l.x) < f.size.x * 0.5f + radius && Mathf.Abs(l.z) < f.size.z * 0.5f + radius) return true;
            }
            return false;
        }
    }
}

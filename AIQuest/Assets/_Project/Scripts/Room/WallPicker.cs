using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Ri.AIQuest.Room
{
    /// <summary>
    /// Finds places on the real walls for things that hang or open there, by rule, in any mapped room.
    /// Plain data in and out, so it can be run outside Unity against every test room.
    /// </summary>
    public class WallPicker
    {
        const string Tag = "[WallPicker]";

        public struct Spot { public RoomEntity wall; public Vector3 p, n; }

        public RoomModel Room;
        /// <summary>What is already there: a point on the floor line, half its width, and its wall (null = any wall).</summary>
        public readonly List<(Vector3 p, float half, RoomEntity wall)> Taken = new List<(Vector3, float, RoomEntity)>();

        /// <summary>
        /// A spot on a wall for something <paramref name="width"/> wide: inside the wall's ends, clear of
        /// real doors and windows and of what is taken; with open floor in front when
        /// <paramref name="needFloor"/>, else with no furniture in front reaching above <paramref name="bottom"/>.
        /// Prefers walls other than <paramref name="avoid"/> and <paramref name="avoidToo"/>, and walls farther
        /// from the player; with <paramref name="opposite"/> (an inward direction), walls that face it.
        /// </summary>
        public bool Find(float width, bool needFloor, float bottom, Vector3 player, RoomEntity avoid, out Spot best, string what,
                         bool strictAvoid = false, Vector3? opposite = null, RoomEntity avoidToo = null)
        {
            best = default;
            float bestScore = float.MaxValue;
            var fixtures = Room.WithLabel("DOOR").Concat(Room.WithLabel("WINDOW")).ToList();
            foreach (var wall in Room.WithLabel("WALL"))
            {
                bool avoided = avoid != null && wall == avoid;
                if (avoided && strictAvoid) continue;
                Vector3 n = RoomGeometry.InwardNormal(Room, wall, player);
                Vector3 along = RoomGeometry.Along(n);
                float half = RoomGeometry.HalfWidth(wall) - width * 0.5f - 0.05f;
                if (half < 0f) continue;
                for (float s = -half; s <= half + 1e-3f; s += 0.15f)
                {
                    Vector3 p = new Vector3(wall.center.x, Room.FloorY, wall.center.z) + along * s;
                    if (fixtures.Any(f => RoomGeometry.Flat(f.center - p).magnitude < width * 0.5f + RoomGeometry.HalfWidth(f) + 0.1f &&
                                          Mathf.Abs(Vector3.Dot(RoomGeometry.Flat(f.center - p), n)) < 0.3f)) continue;
                    if (Taken.Any(t => (t.wall == null || t.wall == wall) && RoomGeometry.Flat(t.p - p).magnitude < width * 0.5f + t.half)) continue;
                    if (needFloor)
                    {
                        if (!RoomGeometry.FloorClear(Room, p + n * 0.55f, Mathf.Max(0.4f, width * 0.4f))) continue;
                    }
                    else if (Room.Furniture.Any(f => f.TopY - Room.FloorY > bottom - 0.05f && !RoomGeometry.FloorClear(Only(f), p + n * 0.3f, width * 0.5f))) continue;
                    float score = -RoomGeometry.Flat(p - player).magnitude + Mathf.Abs(s) * 0.3f + (avoided ? 100f : 0f) + (wall.standIn ? 2f : 0f);
                    if (avoidToo != null && wall == avoidToo) score += 40f;
                    if (opposite.HasValue) score += 6f * (1f + Vector3.Dot(n, opposite.Value));
                    if (score < bestScore) { bestScore = score; best = new Spot { wall = wall, p = p, n = n }; }
                }
            }
            if (bestScore < float.MaxValue)
                Debug.Log($"{Tag} {what}: {best.wall.id}{(best.wall.standIn ? " [stand-in]" : "")}{(best.wall == avoid ? " (shares a wall: no other fits)" : "")}");
            return bestScore < float.MaxValue;
        }

        /// <summary>
        /// The room behind a turn-around door. The view (its main piece) faces the wall the player came in by,
        /// and the way on goes on another wall. If both don't fit, the door stays and the view is dropped.
        /// Marks both as taken. <paramref name="viewWidth"/> is 0 when there is no view.
        /// </summary>
        public bool ViewAndDoor(float viewWanted, float sill, float doorWidth, Vector3 player, RoomEntity cameWall, Vector3 cameInward,
                                out Spot view, out float viewWidth, out Spot door)
        {
            view = default;
            viewWidth = 0f;
            foreach (float w in new[] { viewWanted, viewWanted * 0.75f, Mathf.Max(0.9f, viewWanted * 0.5f) })
                if (Find(w, false, sill, player, cameWall, out view, "view", strictAvoid: cameWall != null, opposite: cameInward)) { viewWidth = w; break; }
            if (viewWidth > 0f) Taken.Add((view.p, viewWidth * 0.5f + 0.1f, view.wall));
            bool found = Find(doorWidth, true, 0f, player, viewWidth > 0f ? view.wall : cameWall, out door, "door on", avoidToo: cameWall);
            if (viewWidth > 0f && (!found || door.wall == view.wall))
            {
                // The door matters more. Never both on one wall: a door alone may share the wall the player came in by.
                Taken.RemoveAt(Taken.Count - 1);
                bool without = Find(doorWidth, true, 0f, player, cameWall, out var alone, "door on, without the view");
                if (without) { found = true; door = alone; viewWidth = 0f; view = default; }
                else if (found) Taken.Add((view.p, viewWidth * 0.5f + 0.1f, view.wall));
            }
            if (found) Taken.Add((door.p, doorWidth * 0.5f + 0.15f, door.wall));
            return found;
        }

        /// <summary>A room holding only one piece of furniture, for a per-piece clearance test.</summary>
        public static RoomModel Only(RoomEntity f)
        {
            var m = new RoomModel();
            m.entities.Add(f);
            return m;
        }
    }
}

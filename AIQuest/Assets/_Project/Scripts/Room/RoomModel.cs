using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Ri.AIQuest.Room
{
    /// <summary>
    /// One thing in the room: a floor, a wall, a door, a sofa. Labels are strings (not enums) so the
    /// director's vocabulary can grow. Positions are in tracking space (the XR Origin's floor-offset
    /// object), which is the space the room providers report in.
    /// </summary>
    [Serializable]
    public class RoomEntity
    {
        public string id;
        /// <summary>Upper-case label, e.g. FLOOR, WALL, DOOR, TABLE, SOFA.</summary>
        public string label;
        /// <summary>"plane" (walls, doors: size.z is 0), "box" (furniture) or "polygon" (floor, ceiling).</summary>
        public string shape;
        public Vector3 center;
        public Quaternion rotation = Quaternion.identity;
        /// <summary>Full size along the entity's local axes (not half extents).</summary>
        public Vector3 size;
        /// <summary>Raw values as the platform returned them, for the spike report.</summary>
        public string raw;
        /// <summary>True for a virtual piece added by <see cref="RoomPlan"/> where the real room lacks one (never a seat).</summary>
        public bool standIn;

        public bool IsFurniture => shape == "box";
        public bool IsVertical => shape == "plane";
        public float Footprint => size.x * size.z;
        public float BottomY => center.y - size.y * 0.5f;
        public float TopY => center.y + size.y * 0.5f;
        public Vector3 Right => rotation * Vector3.right;
        public Vector3 Forward => rotation * Vector3.forward;

        public override string ToString() =>
            $"{label} {shape} centre({center.x:F2},{center.y:F2},{center.z:F2}) size({size.x:F2},{size.y:F2},{size.z:F2}) rot({rotation.eulerAngles.x:F0},{rotation.eulerAngles.y:F0},{rotation.eulerAngles.z:F0})";
    }

    /// <summary>What a room provider knows about the room. Plain data; no platform types.</summary>
    [Serializable]
    public class RoomModel
    {
        public string source;
        /// <summary>True when this room is not a live scan (Editor, simulated layout, or a fallback).</summary>
        public bool simulated;
        public string capturedAtUtc;
        public List<RoomEntity> entities = new List<RoomEntity>();
        public int meshBlocks;
        public int meshTriangles;

        public IEnumerable<RoomEntity> WithLabel(string label) =>
            entities.Where(e => string.Equals(e.label, label, StringComparison.OrdinalIgnoreCase));

        public IEnumerable<RoomEntity> Furniture => entities.Where(e => e.IsFurniture);

        /// <summary>The biggest piece of furniture with this label, by footprint; null if none.</summary>
        public RoomEntity Largest(string label) =>
            WithLabel(label).Where(e => e.IsFurniture).OrderByDescending(e => e.Footprint).FirstOrDefault();

        /// <summary>Floor height: the FLOOR entity if there is one, else the lowest furniture bottom, else 0.</summary>
        public float FloorY
        {
            get
            {
                var floor = WithLabel("FLOOR").FirstOrDefault();
                if (floor != null) return floor.center.y;
                var f = Furniture.ToList();
                return f.Count > 0 ? f.Min(e => e.BottomY) : 0f;
            }
        }

        public Dictionary<string, int> CountByLabel() =>
            entities.GroupBy(e => e.label).OrderBy(g => g.Key).ToDictionary(g => g.Key, g => g.Count());

        public string Summary()
        {
            var counts = CountByLabel();
            string labels = counts.Count == 0 ? "no entities" : string.Join(", ", counts.Select(kv => $"{kv.Key} x{kv.Value}"));
            return $"{source}{(simulated ? " [SIMULATED]" : "")}: {entities.Count} entities ({labels}); mesh {meshBlocks} blocks / {meshTriangles} tris";
        }
    }

    /// <summary>A piece of room mesh, in tracking space. Used for occlusion.</summary>
    public struct RoomMeshBlock
    {
        public string id;
        public Mesh mesh;
        public Vector3 position;
        public Quaternion rotation;
        public bool removed;
    }
}

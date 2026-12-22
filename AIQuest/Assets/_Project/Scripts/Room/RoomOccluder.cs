using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ri.AIQuest.Room
{
    /// <summary>
    /// Turns the room mesh into an invisible depth mask, so virtual things behind real furniture are
    /// hidden while the passthrough room stays visible. If no mesh arrives, the furniture and wall boxes
    /// are used instead (fallback from the brief's risk 1b). ShowMesh swaps the mask for a visible grey
    /// material, for checking alignment.
    /// </summary>
    public class RoomOccluder : MonoBehaviour
    {
        const string Tag = "[Occluder]";

        [Tooltip("Depth-only material (shader Ri/DepthOnly). Created by the setup script.")]
        public Material OccluderMaterial;
        [Tooltip("Visible material for checking the mesh lines up with the room.")]
        public Material VisibleMaterial;
        [Tooltip("Ri/StencilMark: marks furniture so an opened wall never shows through furniture standing in front of it.")]
        public Material FurnitureMarkMaterial;
        [Tooltip("Use furniture boxes if no room mesh has arrived this many seconds after the room loads.")]
        public float BoxFallbackAfter = 6f;

        public bool ShowMesh { get; private set; }
        public int MeshBlocks => _blocks.Count;
        public string Mode { get; private set; } = "waiting";

        IRoomProvider _provider;
        readonly Dictionary<string, MeshRenderer> _blocks = new Dictionary<string, MeshRenderer>();
        readonly List<GameObject> _boxes = new List<GameObject>();
        readonly List<GameObject> _marks = new List<GameObject>();
        float _roomLoadedAt = -1f;

        public void Bind(IRoomProvider provider)
        {
            if (_provider != null) { _provider.MeshBlockChanged -= OnBlock; _provider.RoomChanged -= OnRoom; }
            _provider = provider;
            _provider.MeshBlockChanged += OnBlock;
            _provider.RoomChanged += OnRoom;
        }

        void OnDestroy()
        {
            if (_provider != null) { _provider.MeshBlockChanged -= OnBlock; _provider.RoomChanged -= OnRoom; }
        }

        void OnRoom(RoomModel room)
        {
            if (_roomLoadedAt < 0f) _roomLoadedAt = Time.time;
            BuildFurnitureMarks(room);
        }

        /// <summary>
        /// Invisible boxes on every piece of furniture that set stencil bit 2 (Ri/StencilMark), drawn
        /// before any wall opening. Ri/Breach skips those pixels, so a sofa against an opened wall
        /// still covers the view through it, while the room mesh keeps doing the depth hiding.
        /// </summary>
        void BuildFurnitureMarks(RoomModel room)
        {
            foreach (var m in _marks) if (m != null) Destroy(m);
            _marks.Clear();
            if (FurnitureMarkMaterial == null || room == null) return;
            foreach (var e in room.Furniture)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "FurnitureMark " + e.label;
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(transform, false);
                go.transform.localPosition = e.center;
                go.transform.localRotation = e.rotation;
                go.transform.localScale = e.size;
                var mr = go.GetComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.sharedMaterial = FurnitureMarkMaterial;
                _marks.Add(go);
            }
            Debug.Log($"{Tag} {_marks.Count} furniture stencil marks");
        }

        void OnBlock(RoomMeshBlock block)
        {
            if (block.removed)
            {
                if (_blocks.TryGetValue(block.id, out var r) && r != null) Destroy(r.gameObject);
                _blocks.Remove(block.id);
                return;
            }
            if (!_blocks.TryGetValue(block.id, out var mr) || mr == null)
            {
                var go = new GameObject("RoomMesh " + block.id);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>();
                mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _blocks[block.id] = mr;
            }
            mr.GetComponent<MeshFilter>().sharedMesh = block.mesh;
            mr.transform.localPosition = block.position;
            mr.transform.localRotation = block.rotation;
            mr.sharedMaterial = ShowMesh ? VisibleMaterial : OccluderMaterial;
            if (Mode != "room mesh")
            {
                Mode = "room mesh";
                ClearBoxes();
                Debug.Log($"{Tag} using room mesh as occluder");
            }
        }

        void Update()
        {
            if (Mode == "waiting" && _roomLoadedAt >= 0f && Time.time - _roomLoadedAt > BoxFallbackAfter && _blocks.Count == 0)
                BuildBoxFallback();
        }

        void BuildBoxFallback()
        {
            var room = _provider?.Room;
            if (room == null) return;
            Mode = "furniture boxes (no room mesh)";
            Debug.LogWarning($"{Tag} no room mesh after {BoxFallbackAfter:F0} s: using furniture and wall boxes");
            foreach (var e in room.entities)
            {
                if (e.shape != "box" && e.shape != "plane") continue;
                if (e.standIn) continue;   // stand-ins draw (and hide things) themselves
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "OccluderBox " + e.label;
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(transform, false);
                go.transform.localPosition = e.center;
                go.transform.localRotation = e.rotation;
                var s = e.size;
                if (e.shape == "plane") s.z = 0.02f;
                go.transform.localScale = s;
                var mr = go.GetComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.sharedMaterial = ShowMesh ? VisibleMaterial : OccluderMaterial;
                _boxes.Add(go);
            }
        }

        void ClearBoxes()
        {
            foreach (var b in _boxes) if (b != null) Destroy(b);
            _boxes.Clear();
        }

        public void SetShowMesh(bool show)
        {
            ShowMesh = show;
            var mat = show ? VisibleMaterial : OccluderMaterial;
            foreach (var r in _blocks.Values) if (r != null) r.sharedMaterial = mat;
            foreach (var b in _boxes) if (b != null) b.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Debug.Log($"{Tag} room mesh {(show ? "visible (grey)" : "invisible (depth mask)")}");
        }
    }
}

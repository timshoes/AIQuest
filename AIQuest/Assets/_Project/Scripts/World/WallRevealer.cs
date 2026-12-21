using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ri.AIQuest.Room;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ri.AIQuest.World
{
    /// <summary>
    /// Opens real walls one at a time onto the story world, and closes them in reverse order.
    /// v0 (week 0 spike): window mode only. A quad just inside the chosen wall plane shows the
    /// backdrop (shader Ri/WindowBackdrop) and animates its aperture open and closed. Real furniture
    /// in front of the wall still covers the window, because the occluder writes depth first.
    /// Lives under the room root, so everything is in tracking space.
    /// </summary>
    public class WallRevealer : MonoBehaviour
    {
        const string Tag = "[WallRevealer]";

        public Material WindowMaterial;     // shader Ri/WindowBackdrop
        public Material FrameMaterial;      // shared URP Lit, tinted
        [Range(0.2f, 1f)] public float WidthFraction = 0.7f;
        public float MaxWidth = 3.2f;
        public float WindowHeight = 1.5f;
        public float SillHeight = 0.75f;
        public float OpenSeconds = 2.2f;
        [Tooltip("Distance in front of the wall, so the window wins the depth test against the wall's own occluder.")]
        public float Inset = 0.05f;

        static readonly int OpenId = Shader.PropertyToID("_Open");

        class Opening
        {
            public RoomEntity Wall;
            public GameObject Root;
            public MeshRenderer Window;
            public MaterialPropertyBlock Block;
            public float Open;
        }

        readonly Stack<Opening> _open = new Stack<Opening>();   // closes in reverse order
        IRoomProvider _provider;
        public string Status { get; private set; } = "closed";
        public int OpenCount => _open.Count;

        public void Bind(IRoomProvider provider) { _provider = provider; }

        /// <summary>
        /// Chooses a wall: "largest", "facing_player" (default) or "behind_player", as the MissionPlan
        /// names them. Skips walls already open. Returns null if none qualifies.
        /// </summary>
        public RoomEntity PickWall(string which, Vector3 player)
        {
            var room = _provider?.Room;
            if (room == null) return null;
            var used = _open.Select(o => o.Wall).ToList();
            var walls = room.WithLabel("WALL").Where(w => !used.Contains(w) && w.size.x > 1f).ToList();
            if (walls.Count == 0) return null;
            Vector3 fwd = PlayerForward();
            switch (which)
            {
                case "largest": return walls.OrderByDescending(w => w.size.x * w.size.y).First();
                case "behind_player": return walls.OrderBy(w => Vector3.Dot(Flat(w.center - player).normalized, fwd)).First();
                default: return walls.OrderByDescending(w => Vector3.Dot(Flat(w.center - player).normalized, fwd) * w.size.x).First();
            }
        }

        public void OpenWall(RoomEntity wall, Vector3 roomCentre)
        {
            if (wall == null) { Debug.LogWarning($"{Tag} no wall to open"); return; }
            var o = Build(wall, roomCentre);
            _open.Push(o);
            StartCoroutine(Animate(o, 0f, 1f));
            Status = $"opening {_open.Count} wall(s)";
            Debug.Log($"{Tag} open window on {wall}");
        }

        /// <summary>Closes the most recently opened wall (reverse order).</summary>
        public void CloseLast()
        {
            if (_open.Count == 0) return;
            var o = _open.Pop();
            StartCoroutine(CloseAndDestroy(o));
            Debug.Log($"{Tag} close window on {o.Wall.label} ({_open.Count} still open)");
        }

        public bool IsAnimating { get; private set; }

        Opening Build(RoomEntity wall, Vector3 roomCentre)
        {
            // Inward normal: from the wall towards the room centre. Derived from positions rather than
            // the reported rotation, because emulator 6.3.0 reports identity rotations for planes.
            Vector3 inward = Flat(roomCentre - wall.center);
            if (inward.sqrMagnitude < 1e-4f) inward = Flat(wall.Forward);
            inward.Normalize();
            Vector3 along = Vector3.Cross(Vector3.up, inward);
            // Wall width: the reported width, unless the rotation looks unreliable (identity) and the
            // wall clearly runs along the other axis [UNVERIFIED: check against Spike B data].
            float wallWidth = wall.size.x;
            float wallBottom = wall.center.y - wall.size.y * 0.5f;

            float width = Mathf.Min(wallWidth * WidthFraction, MaxWidth);
            float height = Mathf.Min(WindowHeight, wall.size.y - SillHeight - 0.2f);
            Vector3 centre = wall.center + inward * Inset;
            centre.y = wallBottom + SillHeight + height * 0.5f;

            var root = new GameObject("Wall Window on " + wall.id);
            root.transform.SetParent(transform, false);
            root.transform.localPosition = centre;
            // Quad faces -Z; point -Z at the room so it faces the player.
            root.transform.localRotation = Quaternion.LookRotation(-inward, Vector3.up);

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Window";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(root.transform, false);
            quad.transform.localScale = new Vector3(width, height, 1f);
            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = WindowMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            // A thin frame so the opening reads as architecture, not a screen.
            float t = 0.06f;
            Frame(root.transform, new Vector3(0f, height * 0.5f + t * 0.5f, -0.01f), new Vector3(width + 2 * t, t, 0.05f));
            Frame(root.transform, new Vector3(0f, -height * 0.5f - t * 0.5f, -0.01f), new Vector3(width + 2 * t, t, 0.08f));
            Frame(root.transform, new Vector3(width * 0.5f + t * 0.5f, 0f, -0.01f), new Vector3(t, height, 0.05f));
            Frame(root.transform, new Vector3(-width * 0.5f - t * 0.5f, 0f, -0.01f), new Vector3(t, height, 0.05f));

            var o = new Opening { Wall = wall, Root = root, Window = mr, Block = new MaterialPropertyBlock() };
            SetOpen(o, 0f);
            Debug.Log($"{Tag} window {width:F2} x {height:F2} m at ({centre.x:F2},{centre.y:F2},{centre.z:F2}), inward ({inward.x:F2},{inward.z:F2}), wall width {wallWidth:F2}");
            return o;
        }

        void Frame(Transform parent, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Frame";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = FrameMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.SetActive(false);   // shown once the window starts to open
        }

        void SetOpen(Opening o, float v)
        {
            o.Open = v;
            o.Block.SetFloat(OpenId, v);
            o.Window.SetPropertyBlock(o.Block);
            o.Window.enabled = v > 0.001f;
            foreach (Transform c in o.Root.transform) if (c.name == "Frame") c.gameObject.SetActive(v > 0.02f);
        }

        IEnumerator Animate(Opening o, float from, float to)
        {
            IsAnimating = true;
            for (float t = 0f; t < OpenSeconds; t += Time.deltaTime)
            {
                SetOpen(o, Mathf.SmoothStep(from, to, t / OpenSeconds));
                yield return null;
            }
            SetOpen(o, to);
            IsAnimating = false;
            Status = _open.Count == 0 ? "closed" : $"{_open.Count} wall(s) open";
        }

        IEnumerator CloseAndDestroy(Opening o)
        {
            yield return Animate(o, o.Open, 0f);
            Destroy(o.Root);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        Vector3 PlayerForward()
        {
            var cam = Camera.main;
            if (cam == null) return Vector3.forward;
            Vector3 f = transform.parent != null ? transform.parent.InverseTransformDirection(cam.transform.forward) : cam.transform.forward;
            f = Flat(f);
            return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
        }
    }
}

using System.Collections.Generic;
using Ri.AIQuest.Story;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ri.AIQuest.World
{
    /// <summary>
    /// Someone who stands still and looks at the player: a dark figure in one lit window of the building
    /// across the street in Tokyo, and by a far pillar in the garage. Nothing points him out. Looked at
    /// for three seconds, his light goes out (Tokyo); in the garage he is gone once the player looks away.
    /// If the tenth man was let go at home, the figure has a red band on one arm.
    /// Drawn with the city material, so he only shows through an opened wall.
    /// </summary>
    public class Watcher : MonoBehaviour
    {
        const string Tag = "[Watcher]";

        public float NoticeSeconds = 3f, NoticeAngle = 5f;
        public GameObject Light;            // his window's light; none in the garage
        public WallBreacher Breacher;
        public Transform Room;              // the breacher's space

        float _looked, _outAt = -1f;
        bool _seen;

        /// <summary>A figure 1.78 m tall, feet at the parent's local point, looking along <paramref name="facing"/> (parent space).</summary>
        public static GameObject Figure(string name, Transform parent, Vector3 feet, Vector3 facing, Material city, bool band)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = feet;
            go.transform.localRotation = Quaternion.LookRotation(facing, Vector3.up);
            go.AddComponent<MeshFilter>().sharedMesh = Shape(band);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = city;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        void Update()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (_outAt > 0f)
            {
                if (Time.time < _outAt) return;
                Light.SetActive(false);
                gameObject.SetActive(false);
                Debug.Log($"{Tag} his light goes out");
                return;
            }
            Vector3 chest = transform.position + Vector3.up * 1.3f, to = chest - cam.transform.position;
            float angle = Vector3.Angle(cam.transform.forward, to);
            bool open = Through(cam.transform.position, chest);
            if (_seen && Light == null && angle > 55f)
            {
                Debug.Log($"{Tag} the player looked away: nobody by the pillar now");
                gameObject.SetActive(false);
                return;
            }
            if (open && angle < 25f && Light == null) _seen = true;
            _looked = open && angle < NoticeAngle ? _looked + Time.deltaTime : Mathf.Max(0f, _looked - Time.deltaTime);
            if (_looked < NoticeSeconds || PlayerDeeds.Has("watcher_seen") && Light == null) return;
            if (!PlayerDeeds.Has("watcher_seen")) Debug.Log($"{Tag} the player has noticed him ({(Light != null ? "window" : "garage")})");
            PlayerDeeds.Set("watcher_seen");
            if (Light != null) _outAt = Time.time + 0.4f;
        }

        /// <summary>Is there an open wall on the line from the eyes to him?</summary>
        bool Through(Vector3 eye, Vector3 at)
        {
            if (Breacher == null) return true;
            Vector3 a = Room.InverseTransformPoint(eye), b = Room.InverseTransformPoint(at);
            foreach (var o in Breacher.Openings)
            {
                float da = Vector3.Dot(a - o.Centre, o.Inward), db = Vector3.Dot(b - o.Centre, o.Inward);
                if (da <= 0f || db >= 0f) continue;
                Vector3 p = Vector3.Lerp(a, b, da / (da - db)) - o.Centre;
                if (Mathf.Abs(p.y) < o.Height * 0.5f && new Vector2(p.x, p.z).magnitude < o.Width * 0.5f) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ the shape

        static readonly Mesh[] _shapes = new Mesh[2];

        // Right half of the outline from the crown down to the instep: x out from the middle, y up, in metres.
        static readonly Vector2[] Outline =
        {
            new Vector2(0f, 1.78f), new Vector2(0.055f, 1.765f), new Vector2(0.09f, 1.72f), new Vector2(0.098f, 1.66f), new Vector2(0.085f, 1.59f), new Vector2(0.062f, 1.54f),
            new Vector2(0.066f, 1.49f), new Vector2(0.14f, 1.455f), new Vector2(0.205f, 1.42f), new Vector2(0.235f, 1.35f), new Vector2(0.255f, 1.18f), new Vector2(0.27f, 1.0f), new Vector2(0.275f, 0.84f),
            new Vector2(0.255f, 0.76f), new Vector2(0.215f, 0.78f), new Vector2(0.185f, 0.9f), new Vector2(0.185f, 0.7f), new Vector2(0.165f, 0.45f), new Vector2(0.135f, 0.1f), new Vector2(0.155f, 0f), new Vector2(0.05f, 0f),
            new Vector2(0.055f, 0.4f), new Vector2(0.012f, 0.8f),
        };

        static Mesh Shape(bool band)
        {
            int which = band ? 1 : 0;
            if (_shapes[which] != null) return _shapes[which];
            var v = new List<Vector3>();
            var c = new List<Color>();
            var kind = new List<Vector2>();
            var t = new List<int>();
            void Quad(Vector2 a, Vector2 b, Vector2 d, Vector2 e, float z, Color col, float k)
            {
                foreach (float side in new[] { 1f, -1f })       // both faces: he has no back
                {
                    int i = v.Count;
                    foreach (var p in new[] { a, b, d, e }) { v.Add(new Vector3(p.x, p.y, z * side)); c.Add(col); kind.Add(new Vector2(0f, k)); }
                    if (side > 0f) t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                    else t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                }
            }
            // Horizontal slices: at each height the outline is one or two spans wide on this side.
            var heights = new SortedSet<float>();
            foreach (var p in Outline) heights.Add(p.y);
            for (float y = 0f; y < 1.78f; y += 0.04f) heights.Add(y);
            var ys = new List<float>(heights);
            var black = new Color(0.012f, 0.012f, 0.016f);
            for (int i = 0; i + 1 < ys.Count; i++)
            {
                if (ys[i + 1] - ys[i] < 1e-4f) continue;
                var low = Spans(ys[i] + 1e-4f);
                var high = Spans(ys[i + 1] - 1e-4f);
                for (int n = 0; n < Mathf.Min(low.Count, high.Count); n++)
                    foreach (float s in new[] { 1f, -1f })
                        Quad(new Vector2(s * low[n].x, ys[i]), new Vector2(s * low[n].y, ys[i]), new Vector2(s * high[n].y, ys[i + 1]), new Vector2(s * high[n].x, ys[i + 1]), s * 0.01f, black, 0f);
            }
            // His left upper arm. He faces +z, so his left is -x. A little larger than life: it is seen from 30 m.
            if (band) Quad(new Vector2(-0.265f, 1.19f), new Vector2(-0.15f, 1.19f), new Vector2(-0.15f, 1.28f), new Vector2(-0.26f, 1.28f), 0.02f, new Color(0.6f, 0.04f, 0.03f), 7f);
            var m = new Mesh { name = band ? "Watcher (red band)" : "Watcher" };
            m.SetVertices(v);
            m.SetColors(c);
            m.SetUVs(0, new List<Vector2>(new Vector2[v.Count]));
            m.SetUVs(1, kind);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return _shapes[which] = m;
        }

        /// <summary>Where the outline is filled at one height, from the middle outward (inner x, outer x).</summary>
        static List<Vector2> Spans(float y)
        {
            var xs = new List<float>();
            for (int i = 0; i + 1 < Outline.Length; i++)
            {
                Vector2 a = Outline[i], b = Outline[i + 1];
                if ((a.y > y) == (b.y > y)) continue;
                xs.Add(Mathf.Lerp(a.x, b.x, (y - a.y) / (b.y - a.y)));
            }
            if (xs.Count % 2 == 1) xs.Add(0f);      // above the legs the middle is filled
            xs.Sort();
            var spans = new List<Vector2>();
            for (int i = 0; i + 1 < xs.Count; i += 2) spans.Add(new Vector2(xs[i], xs[i + 1]));
            return spans;
        }
    }

    /// <summary>Someone at home across the street: walks a few steps behind the windows, stops, walks back.</summary>
    public class Neighbour : MonoBehaviour
    {
        public float From, To, Speed = 0.7f;
        float _wait, _dir = 1f;

        void Update()
        {
            if (_wait > 0f) { _wait -= Time.deltaTime; return; }
            Vector3 p = transform.localPosition;
            p.x += _dir * Speed * Time.deltaTime;
            if (p.x > To || p.x < From) { p.x = Mathf.Clamp(p.x, From, To); _dir = -_dir; _wait = Random.Range(3f, 9f); }
            transform.localPosition = p;
        }
    }
}

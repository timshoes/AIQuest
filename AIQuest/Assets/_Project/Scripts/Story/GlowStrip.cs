using UnityEngine;
using UnityEngine.Rendering;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// Light where someone is: under a door, with the shadow of two feet in it, or in an upstairs window
    /// as a guard's torch crosses. One flat strip of light drawn on a real surface (additive), no opening.
    /// Local x is along the strip, local y across it; it faces local -z.
    /// </summary>
    public class GlowStrip : MonoBehaviour
    {
        const int Columns = 28;

        public Color Colour = new Color(1f, 0.82f, 0.55f);
        /// <summary>Brightness of the whole strip, 0 to 1.</summary>
        public float Level;
        /// <summary>Where the feet stand along the strip (metres from its middle); null for nobody.</summary>
        public float? Feet;
        /// <summary>A moving pool of light instead of an even strip (metres from the middle); null for even.</summary>
        public float? Pool;
        public float PoolWidth = 0.22f;

        float _width;
        bool _fadeAcross;
        Mesh _mesh;
        Color[] _colours;

        public static GlowStrip Make(string name, Transform parent, Vector3 pos, Quaternion rot, float width, float depth, Material additive, bool fadeAcross)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            var g = go.AddComponent<GlowStrip>();
            g._width = width;
            g._fadeAcross = fadeAcross;
            g.Build(depth, additive);
            return g;
        }

        /// <summary>Lying on the floor at the foot of a door, spilling a little way into the room.</summary>
        public static GlowStrip UnderDoor(Transform parent, Vector3 doorBase, Vector3 inward, float width, Material additive) =>
            Make("Light Under Door", parent, doorBase + inward * 0.09f + Vector3.up * 0.006f, Quaternion.LookRotation(Vector3.down, inward), width, 0.18f, additive, true);

        void Build(float depth, Material additive)
        {
            _mesh = new Mesh { name = "Glow Strip" };
            var v = new Vector3[(Columns + 1) * 2];
            var uv = new Vector2[v.Length];
            var tri = new int[Columns * 6];
            for (int i = 0; i <= Columns; i++)
            {
                float x = (i / (float)Columns - 0.5f) * _width;
                v[i * 2] = new Vector3(x, -depth * 0.5f, 0f);
                v[i * 2 + 1] = new Vector3(x, depth * 0.5f, 0f);
                uv[i * 2] = uv[i * 2 + 1] = new Vector2(0.5f, 0.5f);   // the soft shader is round: its middle is full strength
                if (i == Columns) break;
                int k = i * 6, a = i * 2;
                tri[k] = a; tri[k + 1] = a + 1; tri[k + 2] = a + 2; tri[k + 3] = a + 2; tri[k + 4] = a + 1; tri[k + 5] = a + 3;
            }
            _colours = new Color[v.Length];
            _mesh.vertices = v;
            _mesh.uv = uv;
            _mesh.colors = _colours;
            _mesh.triangles = tri;
            _mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = additive;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void LateUpdate()
        {
            for (int i = 0; i <= Columns; i++)
            {
                float x = (i / (float)Columns - 0.5f) * _width;
                float a = Level * Mathf.Clamp01((_width * 0.5f - Mathf.Abs(x)) / 0.06f);
                if (Pool.HasValue) { float d = (x - Pool.Value) / PoolWidth; a *= Mathf.Exp(-d * d); }
                if (Feet.HasValue)
                    foreach (float side in new[] { -0.09f, 0.09f })
                    {
                        float d = (x - Feet.Value - side) / 0.06f;
                        a *= 1f - 0.9f * Mathf.Exp(-d * d);
                    }
                var c = Colour;
                c.a = a;
                _colours[i * 2] = c;                      // at the door
                c.a = _fadeAcross ? 0f : a;               // fades out into the room
                _colours[i * 2 + 1] = c;
            }
            _mesh.colors = _colours;
        }

        void OnDestroy() { if (_mesh != null) Destroy(_mesh); }
    }
}

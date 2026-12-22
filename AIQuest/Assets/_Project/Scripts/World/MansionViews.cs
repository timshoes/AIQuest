using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ri.AIQuest.World
{
    /// <summary>
    /// What the player sees through a mansion opening: a moonlit garden, a long hall of paintings, a
    /// concrete corridor with one bulb. Built from boxes into one mesh with the city shader (Ri/City),
    /// so it only shows through an opening (stencil == 1). Built in the opening's own frame: local +z
    /// points out of the room, x along the wall, y = 0 at the opening's centre. Fits any wall the room
    /// plan hands out. Sizes are starting values [UNVERIFIED].
    /// </summary>
    public class MansionViews : MonoBehaviour
    {
        const string Tag = "[MansionView]";

        public Material ViewMaterial;    // Ri/City (stencil Equal), tinted per view with a property block
        public Material SkyMaterial;     // Ri/NightSky (stencil Equal)
        public Material FrameMaterial;   // shared URP Lit, window frames

        readonly List<GameObject> _built = new List<GameObject>();
        Transform _sky;
        float _oldFar = -1f;

        /// <summary>Build a view behind an opening. Returns its root (destroyed by <see cref="ClearAll"/>).</summary>
        public GameObject Build(string view, Vector3 centre, Vector3 inward, float width, float height, float floorY)
        {
            var root = new GameObject($"View ({view})").transform;
            root.SetParent(transform, false);
            root.localPosition = centre;
            root.localRotation = Quaternion.LookRotation(-inward, Vector3.up);
            _built.Add(root.gameObject);
            float floor = floorY - centre.y;   // local y of the real floor
            var mb = new TokyoCity.CityMesh();
            Color ambient, fog;
            float fogDensity;
            switch (view)
            {
                case "garden_window":
                    Garden(mb, floor);
                    Frame(root, width, height, 2);
                    Sky(root);
                    ambient = new Color(0.28f, 0.34f, 0.5f); fog = new Color(0.04f, 0.05f, 0.1f); fogDensity = 0.03f;
                    break;
                case "painting_hall":
                    Hall(mb, floor, width);
                    ambient = new Color(0.16f, 0.15f, 0.17f); fog = new Color(0.01f, 0.01f, 0.015f); fogDensity = 0.12f;
                    break;
                case "concrete_corridor":
                    Corridor(mb, floor, width);
                    ambient = new Color(0.2f, 0.2f, 0.21f); fog = new Color(0.02f, 0.02f, 0.02f); fogDensity = 0.15f;
                    break;
                case "lift_shaft":
                    Shaft(mb, floor, width);
                    ambient = new Color(0.34f, 0.32f, 0.3f); fog = new Color(0.01f, 0.01f, 0.01f); fogDensity = 0.05f;
                    break;
                case "study_glimpse":
                    StudyGlimpse(mb, floor);
                    ambient = new Color(0.2f, 0.22f, 0.3f); fog = new Color(0.02f, 0.02f, 0.03f); fogDensity = 0.08f;
                    break;
                case "dark_room":
                    DarkRoom(mb, floor);
                    ambient = new Color(0.1f, 0.1f, 0.12f); fog = new Color(0.008f, 0.008f, 0.012f); fogDensity = 0.35f;
                    break;
                case "home_night":
                    HomeNight(mb, floor);
                    Sky(root);
                    ambient = new Color(0.2f, 0.24f, 0.38f); fog = new Color(0.04f, 0.05f, 0.1f); fogDensity = 0.02f;
                    break;
                default:
                    Debug.LogWarning($"{Tag} unknown view '{view}': nothing built");
                    return root.gameObject;
            }
            var mesh = mb.ToMesh($"View {view}");
            var go = new GameObject("View Mesh");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ViewMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var block = new MaterialPropertyBlock();
            block.SetColor("_Ambient", ambient);
            block.SetColor("_FogColor", fog);
            block.SetFloat("_FogDensity", fogDensity);
            mr.SetPropertyBlock(block);
            Debug.Log($"{Tag} {view} built behind a {width:F1} x {height:F1} m opening: {mesh.vertexCount} vertices");
            return root.gameObject;
        }

        public void ClearAll()
        {
            foreach (var g in _built) if (g != null) Destroy(g);
            _built.Clear();
            _sky = null;
            var cam = Camera.main;
            if (_oldFar > 0f && cam != null) cam.farClipPlane = _oldFar;
            _oldFar = -1f;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (_sky != null && cam != null) _sky.position = cam.transform.position;
        }

        // ------------------------------------------------------------------ the views

        /// <summary>A moonlit garden: lawn, a gravel path, clipped hedges, trees, a wall at the far end.</summary>
        static void Garden(TokyoCity.CityMesh mb, float floor)
        {
            float ground = floor - 0.6f;   // the study is a little above the garden
            var lawn = new Color(0.12f, 0.2f, 0.12f);
            var gravel = new Color(0.42f, 0.42f, 0.4f);
            var hedge = new Color(0.06f, 0.13f, 0.07f);
            var stone = new Color(0.45f, 0.44f, 0.42f);
            mb.Plane(-30f, 0.3f, 30f, 40f, ground, true, lawn, 0f, 0f);
            mb.Box(new Vector3(-30f, ground - 0.6f, 0.05f), new Vector3(30f, floor, 0.3f), stone * 0.7f, 0f, 0f);   // the house wall under the window
            mb.Plane(-1.2f, 0.3f, 1.2f, 30f, ground + 0.01f, true, gravel, 0f, 0f);                                 // path straight out
            mb.Plane(-12f, 14f, 12f, 16f, ground + 0.01f, true, gravel, 0f, 0f);                                     // cross path
            for (float z = 3f; z < 28f; z += 5f)
            {
                mb.Box(new Vector3(-4.5f, ground, z), new Vector3(-1.6f, ground + 0.9f, z + 2.6f), hedge, 0f, 0f);
                mb.Box(new Vector3(1.6f, ground, z), new Vector3(4.5f, ground + 0.9f, z + 2.6f), hedge, 0f, 0f);
            }
            // Fountain where the paths cross.
            mb.Box(new Vector3(-1.6f, ground, 13.4f), new Vector3(1.6f, ground + 0.5f, 16.6f), stone, 0f, 0f);
            mb.Box(new Vector3(-0.25f, ground, 14.75f), new Vector3(0.25f, ground + 1.6f, 15.25f), stone * 1.1f, 0f, 0f);
            // Trees: dark trunks, layered canopies.
            var rng = new System.Random(26);
            float R() => (float)rng.NextDouble();
            for (int i = 0; i < 16; i++)
            {
                float x = (i % 2 == 0 ? -1f : 1f) * (7f + R() * 18f), z = 4f + R() * 30f;
                float h = 3.5f + R() * 4f;
                mb.Box(new Vector3(x - 0.18f, ground, z - 0.18f), new Vector3(x + 0.18f, ground + h * 0.5f, z + 0.18f), new Color(0.12f, 0.09f, 0.07f), 0f, 0f);
                float r = 1.2f + R() * 1.4f;
                mb.Box(new Vector3(x - r, ground + h * 0.4f, z - r), new Vector3(x + r, ground + h * 0.8f, z + r), new Color(0.05f, 0.11f, 0.07f), 0f, 0f);
                mb.Box(new Vector3(x - r * 0.65f, ground + h * 0.8f, z - r * 0.65f), new Vector3(x + r * 0.65f, ground + h, z + r * 0.65f), new Color(0.06f, 0.13f, 0.08f), 0f, 0f);
            }
            // Garden wall and the neighbours' lit windows beyond it.
            mb.Box(new Vector3(-30f, ground, 38f), new Vector3(30f, ground + 2.4f, 38.5f), stone * 0.8f, 0f, 0f);
            mb.Box(new Vector3(-26f, ground, 46f), new Vector3(-8f, ground + 9f, 54f), new Color(0.15f, 0.15f, 0.17f), 1f, 3.1f);
            mb.Box(new Vector3(10f, ground, 44f), new Vector3(28f, ground + 12f, 52f), new Color(0.15f, 0.15f, 0.17f), 1f, 5.7f);
        }

        /// <summary>Behind the masked man's door in a small room: bare walls, no lamp.</summary>
        static void DarkRoom(TokyoCity.CityMesh mb, float floor)
        {
            float ceil = floor + 2.6f;
            var plaster = new Color(0.2f, 0.19f, 0.19f);
            mb.Plane(-1.8f, 0.05f, 1.8f, 3f, floor + 0.002f, true, new Color(0.16f, 0.11f, 0.08f), 0f, 0f);
            mb.Plane(-1.8f, 0.05f, 1.8f, 3f, ceil, false, plaster, 0f, 0f);
            mb.Box(new Vector3(-2f, floor, 0.05f), new Vector3(-1.8f, ceil, 3f), plaster, 0f, 0f);
            mb.Box(new Vector3(1.8f, floor, 0.05f), new Vector3(2f, ceil, 3f), plaster, 0f, 0f);
            mb.Box(new Vector3(-1.8f, floor, 3f), new Vector3(1.8f, ceil, 3.2f), plaster, 0f, 0f);
        }

        /// <summary>Seen for a moment through the front door: a panelled room, moonlight on the floor, one low lamp.</summary>
        static void StudyGlimpse(TokyoCity.CityMesh mb, float floor)
        {
            float ceil = floor + 3.1f;
            var panel = new Color(0.16f, 0.1f, 0.07f);
            var paper = new Color(0.1f, 0.16f, 0.14f);
            mb.Plane(-2.6f, 0.1f, 2.6f, 5f, floor + 0.002f, true, new Color(0.24f, 0.14f, 0.09f), 0f, 0f);
            mb.Plane(-2.6f, 0.1f, 2.6f, 5f, ceil, false, new Color(0.2f, 0.19f, 0.18f), 0f, 0f);
            foreach (float side in new[] { -1f, 1f })
            {
                float a = side * 2.6f, b = side * 2.8f, c = side * 2.56f;
                mb.Box(new Vector3(Mathf.Min(a, b), floor, 0.1f), new Vector3(Mathf.Max(a, b), ceil, 5f), paper, 0f, 0f);
                mb.Box(new Vector3(Mathf.Min(a, c), floor, 0.1f), new Vector3(Mathf.Max(a, c), floor + 1f, 5f), panel, 0f, 0f);
            }
            mb.Box(new Vector3(-2.6f, floor, 5f), new Vector3(2.6f, ceil, 5.2f), paper, 0f, 0f);
            mb.Box(new Vector3(-2.6f, floor, 4.96f), new Vector3(2.6f, floor + 1f, 5f), panel, 0f, 0f);
            mb.Plane(-0.9f, 1.8f, 0.5f, 3.6f, floor + 0.006f, true, new Color(0.5f, 0.56f, 0.72f), 0f, 0f);                      // moonlight on the boards
            mb.Box(new Vector3(0.9f, floor, 3.6f), new Vector3(2.1f, floor + 0.75f, 4.3f), new Color(0.6f, 0.59f, 0.56f), 0f, 0f);  // a sheeted desk
            mb.Box(new Vector3(1.4f, floor + 0.75f, 3.85f), new Vector3(1.62f, floor + 1.1f, 4.05f), new Color(1f, 0.75f, 0.42f), 7f, 1f);   // the lamp
        }

        /// <summary>
        /// A brick lift shaft, 1.2 m deep, with a small lamp every 2 m, and 4 m down the basement corridor.
        /// The whole mesh moves up as the player pulls (<see cref="Story.RopeLift"/>).
        /// </summary>
        static void Shaft(TokyoCity.CityMesh mb, float floor, float openingWidth)
        {
            const float drop = 4f, top = 3.6f, course = 0.15f, brick = 0.3f, back = 1.2f;
            float w = openingWidth * 0.5f + 0.12f, bottom = floor - drop, corridorTop = bottom + 2.5f;
            float[] lamps = { floor + 3.3f, floor + 1.3f, floor - 0.7f };
            var clay = new Color(0.5f, 0.3f, 0.23f);
            var mortar = new Color(0.09f, 0.085f, 0.08f);
            var rng = new System.Random(8);
            // The city shader has no lamps of its own, so their pools of light are painted into the bricks.
            Color Lit(Color c, float x, float y, float z)
            {
                float k = 0.22f + 0.1f * (float)rng.NextDouble();
                foreach (float l in lamps) k += 1.5f * Mathf.Exp(-((y - l) * (y - l) + (x - w) * (x - w) * 0.4f + (z - 0.7f) * (z - 0.7f)) * 1.6f);
                return c * Mathf.Min(k, 1.7f) * (0.85f + 0.3f * (float)rng.NextDouble());
            }
            mb.Box(new Vector3(-w - 0.1f, corridorTop, back), new Vector3(w + 0.1f, floor + top, back + 0.1f), mortar, 0f, 0f);
            foreach (float s in new[] { -1f, 1f })
                mb.Box(new Vector3(Mathf.Min(s * w, s * (w + 0.1f)), bottom, 0.08f), new Vector3(Mathf.Max(s * w, s * (w + 0.1f)), floor + top, back + 0.1f), mortar, 0f, 0f);
            int row = 0;
            for (float y = bottom; y < floor + top - course; y += course, row++)
            {
                float shift = row % 2 == 0 ? 0f : -brick * 0.5f;
                if (y >= corridorTop)
                    for (float x = -w + shift; x < w; x += brick)
                    {
                        float a = Mathf.Max(-w, x + 0.006f), b = Mathf.Min(w, x + brick - 0.006f);
                        if (b - a > 0.03f) mb.Box(new Vector3(a, y + 0.006f, back - 0.012f), new Vector3(b, y + course - 0.006f, back), Lit(clay, (a + b) * 0.5f, y, back), 0f, 0f);
                    }
                for (float z = 0.1f + shift; z < back; z += brick)
                {
                    float a = Mathf.Max(0.1f, z + 0.006f), b = Mathf.Min(back - 0.012f, z + brick - 0.006f);
                    if (b - a < 0.03f) continue;
                    foreach (float s in new[] { -1f, 1f })
                        mb.Box(new Vector3(Mathf.Min(s * w, s * (w - 0.012f)), y + 0.006f, a), new Vector3(Mathf.Max(s * w, s * (w - 0.012f)), y + course - 0.006f, b), Lit(clay, s * w, y, (a + b) * 0.5f), 0f, 0f);
                }
            }
            // Lamps in small iron cages on the right-hand wall.
            foreach (float l in lamps)
            {
                mb.Box(new Vector3(w - 0.09f, l - 0.05f, 0.66f), new Vector3(w - 0.03f, l + 0.05f, 0.74f), new Color(1f, 0.78f, 0.5f), 7f, 3f);
                mb.Box(new Vector3(w - 0.11f, l + 0.05f, 0.64f), new Vector3(w, l + 0.07f, 0.76f), mortar, 0f, 0f);
                mb.Box(new Vector3(w - 0.11f, l - 0.07f, 0.64f), new Vector3(w, l - 0.05f, 0.76f), mortar, 0f, 0f);
            }
            Corridor(mb, bottom, openingWidth);
        }

        /// <summary>Behind the hole in the player's own wall, at the end: a quiet street at night.</summary>
        static void HomeNight(TokyoCity.CityMesh mb, float floor)
        {
            float ground = floor - 0.25f;
            mb.Plane(-40f, 0.1f, 40f, 60f, ground, true, new Color(0.12f, 0.17f, 0.12f), 0f, 0f);
            mb.Plane(-40f, 9f, 40f, 14f, ground + 0.01f, true, new Color(0.2f, 0.2f, 0.22f), 0f, 0f);
            mb.Box(new Vector3(-40f, ground, 7f), new Vector3(-1.5f, ground + 1.1f, 7.15f), new Color(0.35f, 0.33f, 0.3f), 0f, 0f);
            mb.Box(new Vector3(1.5f, ground, 7f), new Vector3(40f, ground + 1.1f, 7.15f), new Color(0.35f, 0.33f, 0.3f), 0f, 0f);
            for (int i = -2; i <= 2; i++)
                mb.Box(new Vector3(i * 13f - 4.5f, ground, 20f), new Vector3(i * 13f + 4.5f, ground + 6f + (i & 1), 29f), new Color(0.2f, 0.19f, 0.2f), 1f, 2.3f + i);
        }

        /// <summary>A long dark hall of paintings, about 12 m deep and up to 3 m wide, with a door at the end.</summary>
        static void Hall(TokyoCity.CityMesh mb, float floor, float openingWidth)
        {
            float w = Mathf.Clamp(openingWidth + 0.6f, 2.2f, 3f) * 0.5f, depth = 12f, ceil = floor + 3.2f;
            var wood = new Color(0.22f, 0.13f, 0.08f);
            var wall = new Color(0.25f, 0.06f, 0.06f);
            mb.Plane(-w, 0.1f, w, depth, floor + 0.002f, true, wood, 0f, 0f);
            mb.Plane(-w, 0.1f, w, depth, ceil, false, new Color(0.2f, 0.18f, 0.16f), 0f, 0f);
            mb.Box(new Vector3(-w - 0.2f, floor, 0.1f), new Vector3(-w, ceil, depth), wall, 0f, 0f);
            mb.Box(new Vector3(w, floor, 0.1f), new Vector3(w + 0.2f, ceil, depth), wall, 0f, 0f);
            mb.Box(new Vector3(-w, floor, depth), new Vector3(w, ceil, depth + 0.2f), wall * 0.8f, 0f, 0f);
            mb.Box(new Vector3(-0.5f, floor, depth - 0.05f), new Vector3(0.5f, floor + 2.1f, depth), new Color(0.15f, 0.09f, 0.05f), 0f, 0f);   // far door
            // Paintings on both sides: gold frames, dark canvases with a little colour.
            var rng = new System.Random(28);
            float R() => (float)rng.NextDouble();
            for (float z = 1.4f; z < depth - 1f; z += 2.2f)
                foreach (float side in new[] { -1f, 1f })
                {
                    float pw = 0.7f + R() * 0.6f, ph = 0.6f + R() * 0.6f, cy = floor + 1.55f;
                    float x = side * w;
                    float inX = x - side * 0.04f;
                    mb.Box(new Vector3(Mathf.Min(x, inX), cy - ph * 0.5f - 0.06f, z - pw * 0.5f - 0.06f), new Vector3(Mathf.Max(x, inX), cy + ph * 0.5f + 0.06f, z + pw * 0.5f + 0.06f), new Color(0.55f, 0.42f, 0.15f), 0f, 0f);
                    float inX2 = x - side * 0.05f;
                    var canvas = Color.HSVToRGB(R(), 0.4f + R() * 0.3f, 0.15f + R() * 0.15f);
                    mb.Box(new Vector3(Mathf.Min(x, inX2), cy - ph * 0.5f, z - pw * 0.5f), new Vector3(Mathf.Max(x, inX2), cy + ph * 0.5f, z + pw * 0.5f), canvas, 0f, 0f);
                }
            // A long runner carpet.
            mb.Plane(-0.6f, 0.3f, 0.6f, depth - 0.3f, floor + 0.006f, true, new Color(0.3f, 0.05f, 0.05f), 0f, 0f);
        }

        /// <summary>A bare concrete corridor with one bulb halfway along.</summary>
        static void Corridor(TokyoCity.CityMesh mb, float floor, float openingWidth)
        {
            float w = Mathf.Clamp(openingWidth + 0.4f, 1.6f, 2.4f) * 0.5f, depth = 9f, ceil = floor + 2.5f;
            var concrete = new Color(0.4f, 0.4f, 0.41f);
            mb.Plane(-w, 0.1f, w, depth, floor + 0.002f, true, concrete * 0.8f, 0f, 0f);
            mb.Plane(-w, 0.1f, w, depth, ceil, false, concrete * 0.7f, 0f, 0f);
            mb.Box(new Vector3(-w - 0.2f, floor, 0.1f), new Vector3(-w, ceil, depth), concrete, 0f, 0f);
            mb.Box(new Vector3(w, floor, 0.1f), new Vector3(w + 0.2f, ceil, depth), concrete, 0f, 0f);
            mb.Box(new Vector3(-w, floor, depth), new Vector3(w, ceil, depth + 0.2f), concrete * 0.9f, 0f, 0f);
            mb.Box(new Vector3(-0.06f, ceil - 0.25f, 4.4f), new Vector3(0.06f, ceil - 0.13f, 4.52f), new Color(1f, 0.85f, 0.6f), 7f, 1f);   // the bulb
            mb.Box(new Vector3(-0.01f, ceil - 0.13f, 4.45f), new Vector3(0.01f, ceil, 4.47f), new Color(0.05f, 0.05f, 0.05f), 0f, 0f);       // its flex
            mb.Box(new Vector3(-w, floor + 2.0f, 0.1f), new Vector3(-w + 0.15f, floor + 2.12f, depth), new Color(0.3f, 0.3f, 0.32f), 0f, 0f);   // a pipe
        }

        // ------------------------------------------------------------------ helpers

        void Frame(Transform root, float width, float height, int panes)
        {
            if (FrameMaterial == null) return;
            for (int i = 0; i <= panes; i++)
                Bar(root, new Vector3(-width * 0.5f + width * i / panes, 0f, -0.03f), new Vector3(0.05f, height, 0.06f));
            Bar(root, new Vector3(0f, height * 0.5f - 0.03f, -0.03f), new Vector3(width, 0.06f, 0.06f));
            Bar(root, new Vector3(0f, -height * 0.5f + 0.03f, -0.03f), new Vector3(width + 0.1f, 0.06f, 0.12f));
            Bar(root, new Vector3(0f, height * 0.15f, -0.03f), new Vector3(width, 0.04f, 0.05f));
        }

        void Bar(Transform parent, Vector3 pos, Vector3 scale)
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
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", new Color(0.9f, 0.9f, 0.88f));
            r.SetPropertyBlock(block);
        }

        void Sky(Transform root)
        {
            if (SkyMaterial == null) return;
            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sky.name = "Night Sky";
            Destroy(sky.GetComponent<Collider>());
            sky.transform.SetParent(root, false);
            sky.transform.localScale = Vector3.one * 2400f;
            var r = sky.GetComponent<MeshRenderer>();
            r.sharedMaterial = SkyMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            _sky = sky.transform;
            var cam = Camera.main;
            if (cam != null && cam.farClipPlane < 1500f) { _oldFar = cam.farClipPlane; cam.farClipPlane = 1500f; }
        }
    }
}

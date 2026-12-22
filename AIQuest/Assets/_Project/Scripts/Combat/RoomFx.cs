using System.Collections.Generic;
using Ri.AIQuest.Room;
using Ri.AIQuest.Story;
using Ri.AIQuest.World;
using UnityEngine;

namespace Ri.AIQuest.Combat
{
    /// <summary>
    /// Makes the fight touch the real room: a shot finds the real wall, floor or furniture it would hit
    /// and leaves dust and a mark there, spent casings fall and roll, and people have a soft shadow under
    /// them so they stand on the floor instead of floating. Lives under the room root, so positions are
    /// room positions. Marks and casings are reused, and go when the bodies go.
    /// </summary>
    public class RoomFx : MonoBehaviour
    {
        public static RoomFx Instance { get; private set; }

        public Material DustMaterial;      // Ri/SoftParticle, alpha blend
        public Material SparkMaterial;     // Ri/SoftParticle, additive
        public Material MarkMaterial;      // Ri/SoftParticle, alpha blend, black
        public Material CasingMaterial;    // brass
        public WallBreacher Breacher;
        public int MaxMarks = 40, MaxCasings = 14;

        class Casing { public Transform T; public Vector3 V, Spin; public float Rest; public bool Moving; public int Bounces; }

        readonly List<Transform> _marks = new List<Transform>();
        readonly List<Casing> _casings = new List<Casing>();
        int _nextMark, _nextCasing;
        AudioSource _audio;
        AudioClip _plaster, _tinkle;
        Mesh _quad, _cylinder;

        void Awake()
        {
            Instance = this;
            _audio = new GameObject("Impact Sound").AddComponent<AudioSource>();
            _audio.transform.SetParent(transform, false);
            _audio.playOnAwake = false;
            _audio.spatialBlend = 1f;
            _audio.minDistance = 0.8f;
            _audio.maxDistance = 12f;
            _audio.rolloffMode = AudioRolloffMode.Linear;
            _plaster = ProceduralSfx.PlasterHit();
            _tinkle = ProceduralSfx.Casing();
            _quad = Shared(PrimitiveType.Quad);
            _cylinder = Shared(PrimitiveType.Cylinder);
        }

        static Mesh Shared(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Destroy(go);
            return mesh;
        }

        Transform Part(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        // ------------------------------------------------------------------ what a shot hits

        /// <summary>
        /// The first real surface on this ray (world space). Goes through openings in the walls. False if it
        /// leaves the room, or if the room isn't known yet.
        /// </summary>
        public bool Trace(Ray worldRay, out Vector3 point, out Vector3 normal, out float distance)
        {
            point = normal = Vector3.zero;
            distance = float.MaxValue;
            var room = RoomPlan.Current != null ? RoomPlan.Current.Room : null;
            if (room == null) return false;
            Vector3 o = transform.InverseTransformPoint(worldRay.origin), d = transform.InverseTransformDirection(worldRay.direction).normalized;
            foreach (var e in room.entities)
            {
                if (e.label == "WINDOW" || e.label == "DOOR") continue;   // part of a wall
                Vector3 half = Vector3.Max(e.size * 0.5f, Vector3.one * 0.01f);
                if (!Box(o, d, e.center, e.rotation, half, out float t, out Vector3 n) || t >= distance) continue;
                Vector3 p = o + d * t;
                if (e.label == "WALL" && Open(p)) continue;
                distance = t;
                point = p;
                normal = n;
            }
            if (d.y < -1e-4f)
            {
                float t = (room.FloorY - o.y) / d.y;
                if (t > 0f && t < distance) { distance = t; point = o + d * t; normal = Vector3.up; }
            }
            if (distance == float.MaxValue) return false;
            point = transform.TransformPoint(point);
            normal = transform.TransformDirection(normal);
            return true;
        }

        bool Open(Vector3 p)
        {
            if (Breacher == null) return false;
            foreach (var o in Breacher.Openings)
            {
                Vector3 d = p - o.Centre;
                if (Mathf.Abs(Vector3.Dot(d, o.Inward)) < 0.3f && Mathf.Abs(d.y) < o.Height * 0.5f && Mathf.Abs(Vector3.Dot(d, RoomGeometry.Along(o.Inward))) < o.Width * 0.5f) return true;
            }
            return false;
        }

        /// <summary>Where a ray enters a turned box, and which face it meets.</summary>
        static bool Box(Vector3 o, Vector3 d, Vector3 centre, Quaternion rot, Vector3 half, out float t, out Vector3 normal)
        {
            var undo = Quaternion.Inverse(rot);
            Vector3 p = undo * (o - centre), v = undo * d;
            float near = 0f, far = float.MaxValue;
            t = 0f;
            normal = Vector3.up;
            Vector3 face = Vector3.zero;
            for (int a = 0; a < 3; a++)
            {
                if (Mathf.Abs(v[a]) < 1e-6f) { if (Mathf.Abs(p[a]) > half[a]) return false; continue; }
                float s = Mathf.Sign(v[a]);
                float t0 = (-half[a] * s - p[a]) / v[a], t1 = (half[a] * s - p[a]) / v[a];
                if (t0 > near) { near = t0; face = Vector3.zero; face[a] = -s; }
                far = Mathf.Min(far, t1);
                if (near > far) return false;
            }
            if (face == Vector3.zero) return false;   // starts inside it: the gun is over the table
            t = near;
            normal = rot * face;
            return true;
        }

        // ------------------------------------------------------------------ marks

        /// <summary>A bullet meets a real surface: a dark mark, dust, chips and a crack.</summary>
        public void Impact(Vector3 worldPoint, Vector3 worldNormal, float size = 1f)
        {
            Transform m;
            if (_marks.Count < MaxMarks) _marks.Add(m = Part("Bullet Mark", _quad, MarkMaterial));
            else { m = _marks[_nextMark]; _nextMark = (_nextMark + 1) % MaxMarks; }
            m.position = worldPoint + worldNormal * 0.012f;       // in front of the room mesh, which is not quite flat
            m.rotation = Quaternion.LookRotation(-worldNormal, Mathf.Abs(worldNormal.y) > 0.9f ? Vector3.forward : Vector3.up) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            m.localScale = new Vector3(Random.Range(0.035f, 0.05f), Random.Range(0.035f, 0.05f), 1f) * size;
            m.gameObject.SetActive(true);
            WallBreacher.Burst(worldPoint + worldNormal * 0.03f, DustMaterial, 6, 0.7f, 0.05f, 0.14f, new Color(0.75f, 0.72f, 0.67f, 0.35f), 0.35f, 0.02f);
            WallBreacher.Burst(worldPoint + worldNormal * 0.02f, SparkMaterial, 4, 0.12f, 0.01f, 0.025f, new Color(1f, 0.8f, 0.45f, 1f), 1.8f, 0.01f);
            _audio.transform.position = worldPoint;
            _audio.pitch = Random.Range(0.85f, 1.15f);
            _audio.PlayOneShot(_plaster, 0.45f * size);
        }

        // ------------------------------------------------------------------ casings

        public void Eject(Vector3 worldPos, Vector3 worldVelocity)
        {
            Casing c;
            if (_casings.Count < MaxCasings) _casings.Add(c = new Casing { T = Part("Casing", _cylinder, CasingMaterial) });
            else { c = _casings[_nextCasing]; _nextCasing = (_nextCasing + 1) % MaxCasings; }
            c.T.gameObject.SetActive(true);
            c.T.position = worldPos;
            c.T.rotation = Random.rotation;
            c.T.localScale = new Vector3(0.0095f, 0.0095f, 0.0095f);
            c.V = transform.InverseTransformDirection(worldVelocity);
            c.Spin = Random.insideUnitSphere * 1400f;
            c.Bounces = 0;
            c.Moving = true;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            foreach (var c in _casings)
            {
                if (!c.Moving) continue;
                c.V += Vector3.down * (9.81f * dt);
                Vector3 p = c.T.localPosition + c.V * dt;
                c.T.Rotate(c.Spin * dt, Space.Self);
                float ground = Ground(p) + 0.006f;
                if (p.y < ground && c.V.y < 0f)
                {
                    p.y = ground;
                    c.Bounces++;
                    c.V = new Vector3(c.V.x * 0.5f, -c.V.y * 0.35f, c.V.z * 0.5f);
                    c.Spin *= 0.5f;
                    if (c.Bounces <= 2)
                    {
                        _audio.transform.localPosition = p;
                        _audio.pitch = Random.Range(0.9f, 1.2f);
                        _audio.PlayOneShot(_tinkle, 0.25f / c.Bounces);
                    }
                    if (c.Bounces >= 4)
                    {
                        c.Moving = false;
                        c.T.localRotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);   // on its side
                    }
                }
                c.T.localPosition = p;
            }
        }

        /// <summary>Height of what is under a falling thing: a table top if it is above one, else the floor.</summary>
        static float Ground(Vector3 p)
        {
            var room = RoomPlan.Current != null ? RoomPlan.Current.Room : null;
            if (room == null) return 0f;
            float y = room.FloorY;
            foreach (var f in room.Furniture)
            {
                Vector3 l = Quaternion.Inverse(f.rotation) * (p - f.center);
                if (Mathf.Abs(l.x) < f.size.x * 0.5f && Mathf.Abs(l.z) < f.size.z * 0.5f && p.y > f.TopY - 0.1f) y = Mathf.Max(y, f.TopY);
            }
            return y;
        }

        // ------------------------------------------------------------------ shadows

        /// <summary>A soft dark patch for the floor. The owner moves it, and destroys it.</summary>
        public Transform NewShadow()
        {
            var t = Part("Contact Shadow", _quad, MarkMaterial);
            t.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return t;
        }

        /// <summary>Between scenes, with the bodies.</summary>
        public void Clear()
        {
            foreach (var m in _marks) m.gameObject.SetActive(false);
            foreach (var c in _casings) { c.Moving = false; c.T.gameObject.SetActive(false); }
        }
    }
}

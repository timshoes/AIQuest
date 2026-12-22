using System.Collections;
using System.Collections.Generic;
using Ri.AIQuest.Room;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ri.AIQuest.World
{
    /// <summary>
    /// Opens holes in the real room: a blast hole in a wall, a broken window, a door kicked in.
    /// Each opening is a quad on the wall plane with the Ri/Breach mask material (stencil 1, so the
    /// depth-only room occluder stops hiding what is behind it there), a charred edge (Ri/Breach edge
    /// material), and for walls and doors a backdrop behind the wall (Ri/BreachVoid): smoke and
    /// daylight. Everything else on the wall stays the real, passthrough wall.
    /// Also plays the blast itself: one flash, debris, smoke that drifts into the room.
    /// All positions are local to this object, which sits at the room root (tracking space).
    /// </summary>
    public class WallBreacher : MonoBehaviour
    {
        const string Tag = "[Breach]";

        public Material MaskMaterial;     // Ri/Breach, mode 0 (Setup sets queue Geometry-20, stencil replace, no colour)
        public Material EdgeMaterial;     // Ri/Breach, mode 1 (Setup sets queue Transparent, alpha blend)
        public Material VoidMaterial;     // Ri/BreachVoid, daylight and smoke
        public Material HallMaterial;     // Ri/BreachVoid, dim hallway behind a door
        public Material SmokeMaterial;    // Ri/SoftParticle, alpha blend
        public Material FlashMaterial;    // Ri/SoftParticle, additive
        public Material DebrisMaterial;   // URP Lit, plaster

        public class Opening
        {
            public string Kind;           // "blast", "window", "door", "glass" (a clean opening: no charred edge, nothing behind)
            public Vector3 Centre;        // on the wall plane, local
            public Vector3 Inward;
            public float Width, Height;
            public GameObject Root;
        }

        public readonly List<Opening> Openings = new List<Opening>();
        /// <summary>Where the home was blown open. Survives ClearAll: the story comes back to it at the end.</summary>
        public Opening LastBlast { get; private set; }
        static readonly int OpenId = Shader.PropertyToID("_Open");
        static readonly int ShapeId = Shader.PropertyToID("_Shape");
        static readonly int SeedId = Shader.PropertyToID("_Seed");
        static readonly int ApertureId = Shader.PropertyToID("_Aperture");
        bool _floorCollider;
        ParticleSystem _smoke;
        readonly List<GameObject> _mess = new List<GameObject>();   // debris and smoke, cleared by ClearAll

        /// <summary>Cut an opening. <paramref name="centre"/> is on the wall plane; size in metres.</summary>
        public Opening Open(string kind, Vector3 centre, Vector3 inward, float width, float height, float openSeconds, bool backdrop = true)
        {
            bool rect = kind != "blast";
            var o = new Opening { Kind = kind, Centre = centre, Inward = inward, Width = width, Height = height };
            o.Root = new GameObject($"Opening ({kind})");
            o.Root.transform.SetParent(transform, false);
            o.Root.transform.localPosition = centre;
            o.Root.transform.localRotation = Quaternion.LookRotation(-inward, Vector3.up);

            Vector2 ext = rect ? new Vector2(0.4f, 0.4f) : new Vector2(0.36f, 0.42f);
            Vector2 quad = new Vector2(width / (ext.x * 2f), height / (ext.y * 2f));
            float seed = Random.Range(1f, 9f);
            var block = new MaterialPropertyBlock();
            block.SetFloat(ShapeId, rect ? 1f : 0f);
            block.SetFloat(SeedId, seed);
            block.SetVector(ApertureId, new Vector4(ext.x, ext.y, 0f, 0f));
            block.SetFloat(OpenId, 0f);

            var mask = Quad("Mask", o.Root.transform, new Vector3(0f, 0f, -0.03f), quad, MaskMaterial, block);   // 3 cm inside the wall plane
            var renderers = new List<Renderer> { mask };
            if (kind != "glass") renderers.Add(Quad("Edge", o.Root.transform, new Vector3(0f, 0f, -0.035f), quad, EdgeMaterial, block));

            if (backdrop && kind != "window" && kind != "glass")
            {
                var mat = kind == "door" ? HallMaterial : VoidMaterial;
                // Behind the wall, facing the room: what you see through the hole.
                Quad("Backdrop", o.Root.transform, new Vector3(0f, 0f, 1.4f), new Vector2(width * 2.6f, height * 1.7f), mat, null);
                var floor = Quad("Backdrop Floor", o.Root.transform, new Vector3(0f, -height * 0.5f, 0.7f), new Vector2(width * 2.6f, 1.4f), mat, null);
                floor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            Openings.Add(o);
            StartCoroutine(Grow(renderers, block, openSeconds));
            Debug.Log($"{Tag} {kind} opened at ({centre.x:F2}, {centre.y:F2}, {centre.z:F2}), {width:F1} x {height:F1} m");
            return o;
        }

        IEnumerator Grow(List<Renderer> renderers, MaterialPropertyBlock block, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float u = 1f - Mathf.Pow(1f - t / seconds, 3f);
                block.SetFloat(OpenId, u);
                foreach (var r in renderers) r.SetPropertyBlock(block);
                yield return null;
            }
            block.SetFloat(OpenId, 1f);
            foreach (var r in renderers) r.SetPropertyBlock(block);
        }

        /// <summary>The blast: one flash, the hole, debris thrown into the room, smoke.</summary>
        public Opening Blast(Vector3 centre, Vector3 inward, float width, float height, float floorY)
        {
            EnsureFloorCollider(floorY);
            var o = Open("blast", centre, inward, width, height, 0.18f);
            LastBlast = o;
            Vector3 world = transform.TransformPoint(centre + inward * 0.3f);

            // One flash, never a strobe.
            var lightGo = new GameObject("Blast Light");
            lightGo.transform.position = world;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.75f, 0.45f);
            light.range = 7f;
            light.intensity = 6f;
            StartCoroutine(FadeLight(light, 0.6f));
            Burst(world, FlashMaterial, 6, 0.25f, 1.6f, 2.6f, new Color(1f, 0.8f, 0.5f, 0.9f), 0.5f, 0.0f);

            // Debris thrown inward.
            for (int i = 0; i < 16; i++)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Cube);
                d.name = "Debris";
                _mess.Add(d);
                d.transform.SetParent(transform, false);
                d.transform.localPosition = centre + inward * 0.05f + Vector3.up * Random.Range(-height * 0.4f, height * 0.3f) + RoomGeometry.Along(inward) * Random.Range(-width * 0.4f, width * 0.4f);
                d.transform.localScale = new Vector3(Random.Range(0.04f, 0.14f), Random.Range(0.03f, 0.09f), Random.Range(0.04f, 0.12f));
                d.transform.localRotation = Random.rotation;
                var r = d.GetComponent<MeshRenderer>();
                r.sharedMaterial = DebrisMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                var rb = d.AddComponent<Rigidbody>();
                rb.mass = 0.3f;
                Vector3 v = transform.TransformDirection(inward * Random.Range(2.5f, 5.5f) + Vector3.up * Random.Range(0.5f, 2.5f) + RoomGeometry.Along(inward) * Random.Range(-1.5f, 1.5f));
                rb.linearVelocity = v;
                rb.angularVelocity = Random.insideUnitSphere * 10f;
                StartCoroutine(Settle(rb, 5f));
            }

            // Smoke pours in and hangs in the room.
            var smoke = new GameObject("Smoke").AddComponent<ParticleSystem>();
            smoke.transform.position = world;
            smoke.transform.rotation = Quaternion.LookRotation(transform.TransformDirection(inward));
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = smoke.main;
            main.duration = 12f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            main.startColor = new Color(0.62f, 0.6f, 0.58f, 0.32f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.004f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;
            var emission = smoke.emission;
            emission.rateOverTime = 5f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)70) });
            var shape = smoke.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 50f;
            shape.radius = 0.4f;
            var size = smoke.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            var colour = smoke.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            var drag = smoke.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 0.5f;
            drag.dampen = 0.15f;
            var pr = smoke.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = SmokeMaterial;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            smoke.Play();
            _mess.Add(smoke.gameObject);
            _smoke = smoke;
            Destroy(smoke.gameObject, 30f);
            Debug.Log($"{Tag} blast at ({centre.x:F2}, {centre.y:F2}, {centre.z:F2})");
            return o;
        }

        /// <summary>The smoke draws back from one spot (local), so what lies there shows first.</summary>
        public void ThinSmoke(Vector3 localPos, float radius, float seconds) => StartCoroutine(Thin(transform.TransformPoint(localPos), radius, seconds));

        IEnumerator Thin(Vector3 world, float radius, float seconds)
        {
            var smoke = _smoke;
            if (smoke == null) yield break;
            var p = new ParticleSystem.Particle[smoke.main.maxParticles];
            for (float t = 0f; t < seconds && smoke != null; t += Time.deltaTime)
            {
                int n = smoke.GetParticles(p);
                for (int i = 0; i < n; i++)
                {
                    Vector3 away = p[i].position - world;
                    float near = 1f - Mathf.Clamp01((away.magnitude - radius * 0.5f) / radius);
                    if (near <= 0f) continue;
                    p[i].position += away.normalized * near * 0.6f * Time.deltaTime;
                    p[i].remainingLifetime -= near * 6f * Time.deltaTime;
                }
                smoke.SetParticles(p, n);
                yield return null;
            }
        }

        /// <summary>The wall closes over one opening again.</summary>
        public IEnumerator Close(Opening o, float seconds)
        {
            Openings.Remove(o);
            var block = new MaterialPropertyBlock();
            for (float t = 0f; t < seconds && o.Root != null; t += Time.deltaTime)
            {
                foreach (var r in o.Root.GetComponentsInChildren<Renderer>())
                {
                    r.GetPropertyBlock(block);
                    block.SetFloat(OpenId, Mathf.SmoothStep(1f, 0f, t / seconds));
                    r.SetPropertyBlock(block);
                }
                yield return null;
            }
            if (o.Root != null) Destroy(o.Root);
        }

        /// <summary>Removes every opening, the debris and the smoke: the room is whole again.</summary>
        public void ClearAll()
        {
            StopAllCoroutines();
            foreach (var o in Openings) if (o.Root != null) Destroy(o.Root);
            Openings.Clear();
            foreach (var m in _mess) if (m != null) Destroy(m);
            _mess.Clear();
            Debug.Log($"{Tag} all openings, debris and smoke cleared");
        }

        /// <summary>A short burst of soft particles (muzzle flash, impact sparks, blast flash).</summary>
        public static ParticleSystem Burst(Vector3 worldPos, Material mat, int count, float life, float sizeMin, float sizeMax, Color colour, float speed, float spread)
        {
            var ps = new GameObject("Burst").AddComponent<ParticleSystem>();
            ps.transform.position = worldPos;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.1f;
            main.loop = false;
            main.startLifetime = life;
            main.startSpeed = speed;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = colour;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = Mathf.Max(0.001f, spread);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            Object.Destroy(ps.gameObject, life + 0.5f);
            return ps;
        }

        void EnsureFloorCollider(float floorY)
        {
            if (_floorCollider) return;
            _floorCollider = true;
            var floor = new GameObject("Floor Collider").AddComponent<BoxCollider>();
            floor.transform.SetParent(transform, false);
            floor.transform.localPosition = new Vector3(0f, floorY - 0.05f, 0f);
            floor.size = new Vector3(40f, 0.1f, 40f);
        }

        IEnumerator Settle(Rigidbody rb, float after)
        {
            yield return new WaitForSeconds(after);
            if (rb != null) rb.isKinematic = true;
        }

        IEnumerator FadeLight(Light l, float seconds)
        {
            float start = l.intensity;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                l.intensity = start * (1f - t / seconds);
                yield return null;
            }
            Destroy(l.gameObject);
        }

        static Renderer Quad(string name, Transform parent, Vector3 localPos, Vector2 size, Material mat, MaterialPropertyBlock block)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Object.Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = localPos;
            q.transform.localScale = new Vector3(size.x, size.y, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            if (block != null) r.SetPropertyBlock(block);
            return r;
        }
    }
}

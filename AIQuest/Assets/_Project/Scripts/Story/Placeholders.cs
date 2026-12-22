using UnityEngine;
using UnityEngine.Rendering;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// Spawns story objects by key: the prefab from the <see cref="PropLibrary"/> if one is assigned,
    /// otherwise a grey-box placeholder built from primitives with the shared materials (assigned by
    /// AIQuest > Setup All; never created at runtime). Every spawn returns a root whose pivot is at the
    /// bottom centre, facing +Z, so a real model drops into the same place as its placeholder.
    /// </summary>
    public class Placeholders : MonoBehaviour
    {
        public PropLibrary Library;
        public Material Suit;        // URP Lit, charcoal
        public Material Skin;        // URP Lit
        public Material Dark;        // URP Lit, near-black (glasses, gun metal)
        public Material Paper;       // URP Lit, manila
        public Material Accent;      // URP Lit, stamp red
        public Material Shadow;      // Ri/Dissolve, dark and translucent
        public Material Glint;       // URP Unlit, warm yellow
        public Material Tactical;    // URP Lit, infiltrator gear
        public Material Visor;       // URP Unlit, infiltrator visor (tinted brighter when winding up)
        public Material Screen;      // URP Lit, glossy black phone glass

        /// <summary>Spawn the object for <paramref name="key"/> under <paramref name="parent"/> (local space).</summary>
        public GameObject Spawn(string key, Transform parent, Vector3 localPos, Quaternion localRot, bool pickable = false)
        {
            var root = new GameObject($"{key}").transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = localRot;

            var entry = Library != null ? Library.Find(key) : null;
            Transform model;
            if (entry != null && entry.Prefab != null)
            {
                model = Instantiate(entry.Prefab, root, false).transform;
                model.localPosition = entry.Offset;
                model.localRotation = Quaternion.Euler(entry.Rotation);
                model.localScale = Vector3.one * Mathf.Max(0.0001f, entry.Scale);
                Debug.Log($"[Props] {key}: prefab '{entry.Prefab.name}'");
            }
            else
            {
                model = BuildPlaceholder(key, root);
                Debug.Log($"[Props] {key}: grey-box placeholder (assign a prefab in the Prop Library to replace it)");
            }
            model.name = "Model";

            foreach (var c in root.GetComponentsInChildren<Collider>()) Destroy(c);
            if (pickable) AddBoundsCollider(root.gameObject, 0.04f);
            return root.gameObject;
        }

        Transform BuildPlaceholder(string key, Transform root)
        {
            var m = new GameObject("Placeholder").transform;
            m.SetParent(root, false);
            switch (key)
            {
                case "director":
                    Part(m, PrimitiveType.Capsule, Suit, new Vector3(0f, 0.75f, 0f), new Vector3(0.46f, 0.75f, 0.3f));
                    Part(m, PrimitiveType.Sphere, Skin, new Vector3(0f, 1.62f, 0f), new Vector3(0.22f, 0.26f, 0.24f));
                    Part(m, PrimitiveType.Cube, Dark, new Vector3(0f, 1.65f, 0.11f), new Vector3(0.2f, 0.05f, 0.04f));     // sunglasses
                    Part(m, PrimitiveType.Cube, Skin, new Vector3(0f, 1.42f, 0.13f), new Vector3(0.12f, 0.1f, 0.02f));     // shirt collar
                    Part(m, PrimitiveType.Cube, Accent, new Vector3(0f, 1.25f, 0.155f), new Vector3(0.05f, 0.3f, 0.02f));  // tie
                    break;
                case "dossier":
                    Part(m, PrimitiveType.Cube, Paper, new Vector3(0f, 0.008f, 0f), new Vector3(0.31f, 0.016f, 0.23f));
                    Part(m, PrimitiveType.Cube, Accent, new Vector3(0f, 0.0165f, 0.06f), new Vector3(0.24f, 0.002f, 0.035f)); // TOP SECRET band
                    break;
                case "phone":    // lying flat, screen up (+Y), top of the phone toward +Z
                    Part(m, PrimitiveType.Cube, Dark, new Vector3(0f, 0.0045f, 0f), new Vector3(0.075f, 0.009f, 0.155f));
                    Part(m, PrimitiveType.Cube, Screen != null ? Screen : Dark, new Vector3(0f, 0.0092f, 0f), new Vector3(0.068f, 0.001f, 0.145f));
                    break;
                case "pistol":   // held: barrel along +Z, grip down, pivot at the grip (the one allowed pistol mesh)
                    Part(m, PrimitiveType.Cube, Dark, new Vector3(0f, 0.035f, 0.07f), new Vector3(0.032f, 0.034f, 0.19f));                              // slide
                    Part(m, PrimitiveType.Cube, Dark, new Vector3(0f, -0.02f, 0.0f), new Vector3(0.03f, 0.1f, 0.045f), Quaternion.Euler(-15f, 0f, 0f)); // grip
                    Part(m, PrimitiveType.Cube, Glint, new Vector3(0f, 0.055f, 0.155f), new Vector3(0.006f, 0.008f, 0.006f));                           // front sight
                    var muzzle = new GameObject("Muzzle").transform;
                    muzzle.SetParent(m, false);
                    muzzle.localPosition = new Vector3(0f, 0.035f, 0.17f);
                    break;
                case "infiltrator":   // about 1.8 m, feet at the pivot, facing +Z; parts named for animation
                    Part(m, PrimitiveType.Capsule, Tactical, new Vector3(0f, 0.8f, 0f), new Vector3(0.44f, 0.8f, 0.32f)).name = "Body";
                    Part(m, PrimitiveType.Sphere, Tactical, new Vector3(0f, 1.62f, 0f), new Vector3(0.25f, 0.27f, 0.27f)).name = "Head";
                    Part(m, PrimitiveType.Cube, Visor != null ? Visor : Accent, new Vector3(0f, 1.63f, 0.12f), new Vector3(0.2f, 0.06f, 0.05f)).name = "Visor";
                    var armL = Part(m, PrimitiveType.Capsule, Tactical, new Vector3(-0.27f, 1.12f, 0.05f), new Vector3(0.12f, 0.3f, 0.12f));
                    armL.name = "ArmL";
                    var armR = Part(m, PrimitiveType.Capsule, Tactical, new Vector3(0.27f, 1.12f, 0.05f), new Vector3(0.12f, 0.3f, 0.12f));
                    armR.name = "ArmR";
                    Part(m, PrimitiveType.Cube, Dark, new Vector3(0.27f, 0.85f, 0.2f), new Vector3(0.05f, 0.08f, 0.3f)).name = "Weapon";
                    break;
                case "debris":
                    Part(m, PrimitiveType.Cube, Paper, new Vector3(0f, 0.04f, 0f), new Vector3(0.12f, 0.08f, 0.09f));
                    break;
                case "intruder_shadow":
                    Part(m, PrimitiveType.Capsule, Shadow, new Vector3(0f, 0.85f, 0f), new Vector3(0.5f, 0.85f, 0.06f));
                    Part(m, PrimitiveType.Sphere, Shadow, new Vector3(0f, 1.82f, 0f), new Vector3(0.24f, 0.28f, 0.06f));
                    break;
                case "glint":
                    Part(m, PrimitiveType.Sphere, Glint, new Vector3(0f, 0.03f, 0f), Vector3.one * 0.03f);
                    break;
                default:
                    Part(m, PrimitiveType.Cube, Accent, new Vector3(0f, 0.1f, 0f), Vector3.one * 0.2f);
                    Debug.LogWarning($"[Props] no placeholder for '{key}': using a red cube");
                    break;
            }
            return m;
        }

        static Transform Part(Transform parent, PrimitiveType type, Material mat, Vector3 pos, Vector3 scale)
            => Part(parent, type, mat, pos, scale, Quaternion.identity);

        static Transform Part(Transform parent, PrimitiveType type, Material mat, Vector3 pos, Vector3 scale, Quaternion rot)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        /// <summary>A box collider around all renderers (in the root's space), so the pointer can pick it.</summary>
        public static void AddBoundsCollider(GameObject root, float pad)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var b = new Bounds(root.transform.InverseTransformPoint(renderers[0].bounds.center), Vector3.zero);
            foreach (var r in renderers)
            {
                var wb = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    b.Encapsulate(root.transform.InverseTransformPoint(corner));
                }
            }
            var box = root.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = b.size + Vector3.one * pad;
            box.isTrigger = true;
        }
    }
}

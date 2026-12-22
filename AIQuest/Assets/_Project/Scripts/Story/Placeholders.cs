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
        public Material Paint;       // URP Lit, the open-top car's paint
        public Material Wood;        // URP Lit, dark polished wood (mansion doors, clock case)

        /// <summary>Spawn the object for <paramref name="key"/> under <paramref name="parent"/> (local space).</summary>
        public GameObject Spawn(string key, Transform parent, Vector3 localPos, Quaternion localRot, bool pickable = false, bool standIn = false)
        {
            var root = new GameObject($"{key}").transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = localRot;

            var entry = Library != null && !standIn ? Library.Find(key) : null;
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
                case "infiltrator":   // about 1.8 m, feet at the pivot, facing +Z
                    BuildFighter(m);
                    break;
                case "debris":
                    Part(m, PrimitiveType.Cube, Paper, new Vector3(0f, 0.04f, 0f), new Vector3(0.12f, 0.08f, 0.09f));
                    break;
                case "intruder_shadow":
                    Part(m, PrimitiveType.Capsule, Shadow, new Vector3(0f, 0.85f, 0f), new Vector3(0.5f, 0.85f, 0.06f));
                    Part(m, PrimitiveType.Sphere, Shadow, new Vector3(0f, 1.82f, 0f), new Vector3(0.24f, 0.28f, 0.06f));
                    break;
                case "envelope":   // lying flat, face up (+Y), about 23 x 12 cm; the flap is a child named Flap
                    Part(m, PrimitiveType.Cube, Paper, new Vector3(0f, 0.002f, 0f), new Vector3(0.23f, 0.004f, 0.12f));
                    var flapPivot = new GameObject("Flap").transform;
                    flapPivot.SetParent(m, false);
                    flapPivot.localPosition = new Vector3(0f, 0.0045f, 0.06f);
                    Part(flapPivot, PrimitiveType.Cube, Paper, new Vector3(0f, 0f, -0.03f), new Vector3(0.23f, 0.001f, 0.06f));
                    Part(m, PrimitiveType.Cube, Accent, new Vector3(0f, 0.0046f, 0.025f), new Vector3(0.02f, 0.001f, 0.02f));   // wax seal
                    break;
                case "order_card":   // a card folded once, lying flat, face up (+Y), top at +Z, 15 x 11 cm
                    Part(m, PrimitiveType.Cube, Paper, new Vector3(0f, 0f, 0f), new Vector3(0.15f, 0.003f, 0.106f));
                    Part(m, PrimitiveType.Cube, Tactical, new Vector3(0f, 0.0016f, 0f), new Vector3(0.0006f, 0.0004f, 0.106f));   // the crease
                    break;
                case "car_keys":   // a fob and a key, about 9 cm; the fob's button is a child named Button (+Y faces the thumb)
                    Part(m, PrimitiveType.Cube, Dark, new Vector3(0f, 0f, 0f), new Vector3(0.036f, 0.014f, 0.062f));
                    Part(m, PrimitiveType.Cylinder, Accent, new Vector3(0f, 0.0075f, 0.008f), new Vector3(0.014f, 0.002f, 0.014f)).name = "Button";
                    Part(m, PrimitiveType.Cube, Glint, new Vector3(0f, 0f, 0.05f), new Vector3(0.008f, 0.003f, 0.04f));       // key blade
                    Part(m, PrimitiveType.Cylinder, Glint, new Vector3(0f, 0f, -0.04f), new Vector3(0.022f, 0.001f, 0.022f)); // ring
                    break;
                case "hotel_door":   // stands on the floor against a wall, facing +Z (into the room), 0.95 x 2.1 m
                    Part(m, PrimitiveType.Cube, Suit, new Vector3(0f, 1.05f, 0.01f), new Vector3(0.95f, 2.1f, 0.03f));
                    Part(m, PrimitiveType.Cube, Dark, new Vector3(0f, 2.13f, 0.02f), new Vector3(1.07f, 0.06f, 0.05f));
                    Part(m, PrimitiveType.Cube, Dark, new Vector3(-0.505f, 1.05f, 0.02f), new Vector3(0.06f, 2.16f, 0.05f));
                    Part(m, PrimitiveType.Cube, Dark, new Vector3(0.505f, 1.05f, 0.02f), new Vector3(0.06f, 2.16f, 0.05f));
                    Part(m, PrimitiveType.Cube, Glint, new Vector3(0.36f, 1.0f, 0.04f), new Vector3(0.12f, 0.025f, 0.03f));     // handle
                    Part(m, PrimitiveType.Cube, Accent, new Vector3(0.36f, 1.12f, 0.035f), new Vector3(0.012f, 0.012f, 0.01f)); // key-card light
                    Part(m, PrimitiveType.Cube, Glint, new Vector3(0f, 1.6f, 0.03f), new Vector3(0.1f, 0.04f, 0.005f));        // room number plate
                    break;
                case "mansion_door":   // stands on the floor against a wall, facing +Z into the room, 1.0 x 2.1 m (scaled to the data's size); Leaf hinged at -X, Handle on it
                {
                    var wood = Wood != null ? Wood : Suit;
                    var leaf = new GameObject("Leaf").transform; leaf.SetParent(m, false); leaf.localPosition = new Vector3(-0.5f, 0f, 0f);
                    Part(leaf, PrimitiveType.Cube, wood, new Vector3(0.5f, 1.05f, 0.015f), new Vector3(1.0f, 2.1f, 0.03f));
                    foreach (var y in new[] { 0.5f, 1.45f })                                                                   // raised panels
                        foreach (var x in new[] { 0.28f, 0.72f })
                            Part(leaf, PrimitiveType.Cube, wood, new Vector3(x, y, 0.035f), new Vector3(0.34f, y < 1f ? 0.6f : 0.95f, 0.012f));
                    Part(leaf, PrimitiveType.Sphere, Glint, new Vector3(0.88f, 1.0f, 0.07f), new Vector3(0.07f, 0.07f, 0.07f)).name = "Handle";
                    Part(m, PrimitiveType.Cube, Dark, new Vector3(0f, 2.13f, 0.025f), new Vector3(1.14f, 0.07f, 0.05f));          // frame
                    Part(m, PrimitiveType.Cube, Dark, new Vector3(-0.535f, 1.05f, 0.025f), new Vector3(0.07f, 2.16f, 0.05f));
                    Part(m, PrimitiveType.Cube, Dark, new Vector3(0.535f, 1.05f, 0.025f), new Vector3(0.07f, 2.16f, 0.05f));
                    break;
                }
                case "wall_clock":   // hangs on a wall, centre at the pivot, face toward +Z, 35 cm across; hands at 12 (turned by the story)
                {
                    var wood = Wood != null ? Wood : Suit;
                    Part(m, PrimitiveType.Cylinder, wood, new Vector3(0f, 0f, 0.02f), new Vector3(0.35f, 0.02f, 0.35f), Quaternion.Euler(90f, 0f, 0f));
                    Part(m, PrimitiveType.Cylinder, Paper, new Vector3(0f, 0f, 0.042f), new Vector3(0.3f, 0.003f, 0.3f), Quaternion.Euler(90f, 0f, 0f)).name = "Face";
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * 30f * Mathf.Deg2Rad;
                        Part(m, PrimitiveType.Cube, Dark, new Vector3(Mathf.Sin(a) * 0.125f, Mathf.Cos(a) * 0.125f, 0.046f), new Vector3(0.008f, i % 3 == 0 ? 0.03f : 0.016f, 0.003f), Quaternion.Euler(0f, 0f, -i * 30f));
                    }
                    var hour = new GameObject("HourHand").transform; hour.SetParent(m, false); hour.localPosition = new Vector3(0f, 0f, 0.05f);
                    Part(hour, PrimitiveType.Cube, Dark, new Vector3(0f, 0.035f, 0f), new Vector3(0.012f, 0.075f, 0.003f));
                    var minute = new GameObject("MinuteHand").transform; minute.SetParent(m, false); minute.localPosition = new Vector3(0f, 0f, 0.053f);
                    Part(minute, PrimitiveType.Cube, Dark, new Vector3(0f, 0.05f, 0f), new Vector3(0.008f, 0.105f, 0.003f));
                    break;
                }
                case "painting":   // hangs on a wall, centre at the pivot, facing +Z, 60 x 45 cm
                {
                    Part(m, PrimitiveType.Cube, Wood != null ? Wood : Suit, new Vector3(0f, 0f, 0.02f), new Vector3(0.6f, 0.45f, 0.025f));
                    Part(m, PrimitiveType.Cube, Paper, new Vector3(0f, 0f, 0.034f), new Vector3(0.5f, 0.35f, 0.004f));
                    Part(m, PrimitiveType.Cube, Tactical, new Vector3(0f, -0.09f, 0.037f), new Vector3(0.5f, 0.17f, 0.003f));      // dark hills
                    Part(m, PrimitiveType.Cube, Suit, new Vector3(-0.08f, 0.0f, 0.039f), new Vector3(0.14f, 0.12f, 0.003f));       // the house
                    Part(m, PrimitiveType.Sphere, Paper, new Vector3(0.15f, 0.1f, 0.036f), new Vector3(0.05f, 0.05f, 0.008f));     // the moon
                    break;
                }
                case "safe":   // on a wall, centre at the pivot, facing +Z, 50 x 50 cm; Door hinged at +X, Dial in its middle
                {
                    Part(m, PrimitiveType.Cube, Tactical, new Vector3(0f, 0f, 0.03f), new Vector3(0.5f, 0.5f, 0.06f));
                    Part(m, PrimitiveType.Cube, Dark, new Vector3(0f, 0f, 0.062f), new Vector3(0.4f, 0.4f, 0.004f));               // the dark inside, seen once open
                    var door = new GameObject("Door").transform; door.SetParent(m, false); door.localPosition = new Vector3(0.22f, 0f, 0.07f);
                    Part(door, PrimitiveType.Cube, Tactical, new Vector3(-0.22f, 0f, 0.015f), new Vector3(0.44f, 0.44f, 0.03f));
                    Part(door, PrimitiveType.Cube, Dark, new Vector3(0f, 0.15f, 0.015f), new Vector3(0.03f, 0.07f, 0.045f));
                    Part(door, PrimitiveType.Cube, Dark, new Vector3(0f, -0.15f, 0.015f), new Vector3(0.03f, 0.07f, 0.045f));
                    var dial = new GameObject("Dial").transform; dial.SetParent(door, false); dial.localPosition = new Vector3(-0.22f, 0f, 0.03f);
                    Part(dial, PrimitiveType.Cylinder, Dark, new Vector3(0f, 0f, 0.02f), new Vector3(0.17f, 0.02f, 0.17f), Quaternion.Euler(90f, 0f, 0f));
                    Part(dial, PrimitiveType.Cube, Glint, new Vector3(0f, 0.055f, 0.042f), new Vector3(0.01f, 0.05f, 0.004f));     // pointer
                    break;
                }
                case "home_plan":   // a sheet of paper, centre at the pivot, facing +Z, 60 x 45 cm (the story draws the room on it)
                    Part(m, PrimitiveType.Cube, Paper, new Vector3(0f, 0f, 0.002f), new Vector3(0.6f, 0.45f, 0.003f));
                    break;
                case "letter":   // lies flat, top toward +Z, A5-ish (story text is added by the story)
                    Part(m, PrimitiveType.Cube, Paper, new Vector3(0f, 0.001f, 0f), new Vector3(0.15f, 0.002f, 0.21f));
                    break;
                case "open_car":   // open-top car built around the player's seat: pivot = driver's seat on the floor, facing +Z, driver on the right (Japan)
                {
                    var paint = Paint != null ? Paint : Accent;
                    Part(m, PrimitiveType.Cube, paint, new Vector3(-1.32f, 0.5f, 0f), new Vector3(0.1f, 0.62f, 3.4f));          // left side
                    Part(m, PrimitiveType.Cube, paint, new Vector3(0.52f, 0.5f, 0f), new Vector3(0.1f, 0.62f, 3.4f));           // right side (driver's door)
                    Part(m, PrimitiveType.Cube, paint, new Vector3(-0.4f, 0.6f, 1.65f), new Vector3(1.94f, 0.5f, 1.5f));         // bonnet
                    Part(m, PrimitiveType.Cube, paint, new Vector3(-0.4f, 0.58f, -1.4f), new Vector3(1.94f, 0.55f, 1.2f));        // rear deck
                    Part(m, PrimitiveType.Cube, Dark, new Vector3(-0.4f, 0.78f, 0.78f), new Vector3(1.75f, 0.2f, 0.25f));        // dashboard
                    Part(m, PrimitiveType.Cube, Dark, new Vector3(-0.4f, 1.0f, 0.92f), new Vector3(1.8f, 0.3f, 0.02f), Quaternion.Euler(-25f, 0f, 0f));   // low windscreen
                    Part(m, PrimitiveType.Cylinder, Dark, new Vector3(0f, 0.92f, 0.55f), new Vector3(0.36f, 0.012f, 0.36f), Quaternion.Euler(-65f, 0f, 0f)).name = "Wheel";
                    Part(m, PrimitiveType.Cylinder, Accent, new Vector3(0.28f, 0.9f, 0.7f), new Vector3(0.04f, 0.01f, 0.04f), Quaternion.Euler(-60f, 0f, 0f)).name = "StartButton";
                    foreach (var x in new[] { -1.3f, 0.5f })
                        foreach (var z in new[] { -1.35f, 1.55f })
                            Part(m, PrimitiveType.Cylinder, Dark, new Vector3(x, 0.33f, z), new Vector3(0.66f, 0.12f, 0.66f), Quaternion.Euler(0f, 0f, 90f));   // wheels
                    Part(m, PrimitiveType.Sphere, Glint, new Vector3(-1.1f, 0.62f, 2.42f), new Vector3(0.18f, 0.12f, 0.05f)).name = "Headlight";
                    Part(m, PrimitiveType.Sphere, Glint, new Vector3(0.3f, 0.62f, 2.42f), new Vector3(0.18f, 0.12f, 0.05f)).name = "Headlight";
                    break;
                }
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

        /// <summary>A jointed figure in a T-pose, with the bone names a real character has (see BodyRig).</summary>
        void BuildFighter(Transform m)
        {
            Transform Bone(string name, Transform parent, float x, float y, float z = 0f)
            {
                var b = new GameObject(name).transform;
                b.SetParent(m, false);
                b.localPosition = new Vector3(x, y, z);
                b.SetParent(parent, true);
                return b;
            }
            var skin = Skin != null ? Skin : Paper;
            var hips = Bone("Hips", m, 0f, 0.95f);
            Part(hips, PrimitiveType.Cube, Tactical, new Vector3(0f, 0.03f, 0f), new Vector3(0.3f, 0.17f, 0.2f));
            Part(hips, PrimitiveType.Cube, Dark, new Vector3(0f, 0.11f, 0f), new Vector3(0.32f, 0.045f, 0.22f));        // belt
            var spine = Bone("Spine", hips, 0f, 1.08f);
            Part(spine, PrimitiveType.Capsule, Tactical, new Vector3(0f, 0.08f, 0f), new Vector3(0.29f, 0.15f, 0.2f));
            var chest = Bone("Chest", spine, 0f, 1.24f);
            Part(chest, PrimitiveType.Capsule, Tactical, new Vector3(0f, 0.08f, 0f), new Vector3(0.35f, 0.18f, 0.23f));
            Part(chest, PrimitiveType.Cube, Dark, new Vector3(0f, 0.04f, 0.02f), new Vector3(0.3f, 0.28f, 0.24f));      // vest
            var neck = Bone("Neck", chest, 0f, 1.46f);
            Part(neck, PrimitiveType.Capsule, Tactical, new Vector3(0f, 0.04f, 0f), new Vector3(0.11f, 0.07f, 0.11f));
            var head = Bone("Head", neck, 0f, 1.56f);
            Part(head, PrimitiveType.Sphere, Tactical, new Vector3(0f, 0.1f, 0.01f), new Vector3(0.19f, 0.25f, 0.22f)); // balaclava
            Part(head, PrimitiveType.Cube, skin, new Vector3(0f, 0.115f, 0.1f), new Vector3(0.13f, 0.035f, 0.04f));     // the eyes' slit
            Part(head, PrimitiveType.Cube, Visor != null ? Visor : Accent, new Vector3(0f, 0.118f, 0.115f), new Vector3(0.11f, 0.014f, 0.02f)).name = "Visor";
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                string side = i == 0 ? "Left" : "Right";
                var flat = Quaternion.Euler(0f, 0f, 90f);
                var upperArm = Bone(side + "UpperArm", chest, s * 0.19f, 1.41f);
                Part(upperArm, PrimitiveType.Capsule, Tactical, new Vector3(s * 0.14f, 0f, 0f), new Vector3(0.115f, 0.17f, 0.115f), flat);
                var lowerArm = Bone(side + "LowerArm", upperArm, s * 0.48f, 1.41f);
                Part(lowerArm, PrimitiveType.Capsule, Tactical, new Vector3(s * 0.13f, 0f, 0f), new Vector3(0.09f, 0.155f, 0.09f), flat);
                var hand = Bone(side + "Hand", lowerArm, s * 0.75f, 1.41f);
                Part(hand, PrimitiveType.Cube, Dark, new Vector3(s * 0.045f, 0f, 0f), new Vector3(0.1f, 0.055f, 0.085f));   // gloved fist
                var upperLeg = Bone(side + "UpperLeg", hips, s * 0.1f, 0.95f);
                Part(upperLeg, PrimitiveType.Capsule, Tactical, new Vector3(0f, -0.2f, 0f), new Vector3(0.165f, 0.26f, 0.175f));
                var lowerLeg = Bone(side + "LowerLeg", upperLeg, s * 0.1f, 0.51f);
                Part(lowerLeg, PrimitiveType.Capsule, Tactical, new Vector3(0f, -0.2f, 0f), new Vector3(0.12f, 0.25f, 0.125f));
                Part(lowerLeg, PrimitiveType.Cube, Dark, new Vector3(0f, -0.01f, 0.055f), new Vector3(0.1f, 0.12f, 0.035f)); // knee pad
                var foot = Bone(side + "Foot", lowerLeg, s * 0.1f, 0.08f);
                Part(foot, PrimitiveType.Cube, Dark, new Vector3(0f, -0.035f, 0.055f), new Vector3(0.095f, 0.085f, 0.26f));  // boot
            }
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

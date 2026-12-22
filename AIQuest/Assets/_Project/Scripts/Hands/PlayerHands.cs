using Ri.AIQuest.Combat;
using Ri.AIQuest.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Hands;

namespace Ri.AIQuest.Hands
{
    /// <summary>
    /// The player's own hands, as black gloves. Tracked hands move every finger. With controllers the
    /// fingers follow grip and trigger: grip closes the hand, grip without the trigger points, and
    /// whatever is held is really held (the gun, the phone, an envelope). In the Editor the gloves appear
    /// when they hold something, punch (F), grab (R) or block (Space).
    /// Sits in tracking space, so hand joints can be used as they come.
    /// </summary>
    public class PlayerHands : MonoBehaviour
    {
        const string Tag = "[Hands]";

        public Mesh LeftMesh, RightMesh;
        public Material GloveMaterial, GuardMaterial;
        [Tooltip("A controller lying still this long is taken to be out of the hand, and its glove hides.")]
        public float PutDownSeconds = 5f;

        static readonly XRHandJointID[] Joints =
        {
            XRHandJointID.Wrist,
            XRHandJointID.ThumbMetacarpal, XRHandJointID.ThumbProximal, XRHandJointID.ThumbDistal,
            XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal,
            XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal,
            XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal,
            XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal,
        };

        class Glove
        {
            public Hand Hand;
            public Transform Root;                       // the wrist
            public Transform[] Bones;
            public Quaternion[] Rest;
            public Vector3[] RestPos;
            public SkinnedMeshRenderer Skin;
            public readonly float[] Bend = new float[HandLayout.Fingers * 3];
            public string How = "";                      // for the log
            public Vector3 LastPos;
            public Quaternion LastRot = Quaternion.identity;
            public float MovedAt = -100f;
        }

        static PlayerHands s_Instance;
        readonly Glove[] _gloves = new Glove[2];
        readonly Transform[] _item = new Transform[2], _gun = new Transform[2];
        readonly float[] _itemHalf = new float[2];
        InputAction[] _trigger, _grip;
        float _punchAt = -10f;
        Vector3 _punchTo;

        void Awake()
        {
            s_Instance = this;
            _trigger = new[] { Axis("<XRController>{LeftHand}/trigger"), Axis("<XRController>{RightHand}/trigger") };
            _grip = new[] { Axis("<XRController>{LeftHand}/grip"), Axis("<XRController>{RightHand}/grip") };
            if (LeftMesh == null || RightMesh == null)
            {
                Debug.LogWarning($"{Tag} no glove meshes in the scene (run AIQuest > Setup All): building them now, which takes a moment");
                LeftMesh = GloveMesh.Build(true);
                RightMesh = GloveMesh.Build(false);
            }
            for (int i = 0; i < 2; i++) _gloves[i] = Make((Hand)i);
        }

        static InputAction Axis(string binding)
        {
            var a = new InputAction(binding: binding, type: InputActionType.Value, expectedControlType: "Axis");
            a.Enable();
            return a;
        }

        void OnDestroy()
        {
            foreach (var a in _trigger) a?.Dispose();
            foreach (var a in _grip) a?.Dispose();
        }

        void Start()
        {
            // The gloves take over from the grey controller blocks.
            var grab = GrabInput.Instance;
            for (int i = 0; grab != null && i < 2; i++)
            {
                var marker = grab.Controller((Hand)i) != null ? grab.Controller((Hand)i).Find("Marker") : null;
                if (marker != null) marker.gameObject.SetActive(false);
            }
        }

        Glove Make(Hand hand)
        {
            bool left = hand == Hand.Left;
            var g = new Glove { Hand = hand, Root = new GameObject($"{hand} Glove").transform };
            g.Root.SetParent(transform, false);
            g.Bones = new Transform[HandLayout.Bones];
            g.Rest = new Quaternion[HandLayout.Bones];
            g.RestPos = new Vector3[HandLayout.Bones];
            g.Bones[0] = g.Root;
            for (int f = 0; f < HandLayout.Fingers; f++)
                for (int j = 0; j < 3; j++)
                {
                    int b = HandLayout.Bone(f, j);
                    HandLayout.Rest(f, j, left, out g.RestPos[b], out g.Rest[b]);
                    g.Bones[b] = new GameObject($"Finger {f} {j}").transform;
                    g.Bones[b].SetParent(j == 0 ? g.Root : g.Bones[b - 1], false);
                }
            g.Skin = new GameObject("Skin").AddComponent<SkinnedMeshRenderer>();
            g.Skin.transform.SetParent(g.Root, false);
            g.Skin.sharedMesh = left ? LeftMesh : RightMesh;
            g.Skin.bones = g.Bones;
            g.Skin.rootBone = g.Root;
            g.Skin.sharedMaterials = new[] { GloveMaterial, GuardMaterial != null ? GuardMaterial : GloveMaterial };
            g.Skin.localBounds = new Bounds(new Vector3(0f, 0f, 0.06f), Vector3.one * 0.4f);
            g.Skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            System.Array.Copy(HandShapes.Relaxed, g.Bend, g.Bend.Length);
            g.Skin.enabled = false;
            return g;
        }

        // ------------------------------------------------------------------ what the hands hold

        /// <summary>This hand now holds the gun.</summary>
        public static void HoldGun(Hand hand, Transform gun)
        {
            if (s_Instance != null) s_Instance._gun[(int)hand] = gun;
        }

        /// <summary>This hand now holds something flat (screen or front toward its own +Y, top toward +Z).</summary>
        public static void HoldFlat(Hand hand, Transform item, float halfWidth)
        {
            if (s_Instance == null) return;
            s_Instance._item[(int)hand] = item;
            s_Instance._itemHalf[(int)hand] = halfWidth;
        }

        public static void LetGo(Hand hand, Transform item)
        {
            if (s_Instance == null) return;
            if (s_Instance._item[(int)hand] == item) s_Instance._item[(int)hand] = null;
            if (s_Instance._gun[(int)hand] == item) s_Instance._gun[(int)hand] = null;
        }

        /// <summary>
        /// Where a flat thing goes under its parent (<see cref="GrabInput.HoldFrame"/>). A tracked palm carries
        /// it as a real one would; a controller holds it up toward the face.
        /// </summary>
        public static void PlaceFlat(Hand hand, Transform item, float halfWidth, Vector3 controllerPos, Vector3 controllerEuler)
        {
            if (GrabInput.Instance != null && GrabInput.Instance.HandTracked(hand))
            {
                var wrist = HandHolds.Flat(hand == Hand.Left, halfWidth, 0f);
                var toItem = Quaternion.Inverse(wrist.rotation);
                item.localRotation = toItem;
                item.localPosition = toItem * -wrist.position - Vector3.forward * PalmFromWrist;
                return;
            }
            item.localPosition = controllerPos;
            item.localRotation = Quaternion.Euler(controllerEuler);
        }
        const float PalmFromWrist = 0.05f;

        /// <summary>Editor: throw a visible punch at this point.</summary>
        public static void ShowPunch(Vector3 at)
        {
            if (s_Instance == null) return;
            s_Instance._punchAt = Time.time;
            s_Instance._punchTo = at;
        }

        // ------------------------------------------------------------------ every frame

        void LateUpdate()
        {
            var grab = GrabInput.Instance;
            if (grab == null) return;
            bool xr = XRRig.XRActive;
            for (int i = 0; i < 2; i++)
            {
                var g = _gloves[i];
                var h = (Hand)i;
                string how = xr && grab.HandTracked(h) && Tracked(g, grab.XRHand(h)) ? "tracked"
                    : xr ? (Controlled(g, grab) ? "controller" : "") : Desktop(g) ? "Editor" : "";
                if (how != g.How)
                {
                    g.How = how;
                    if (xr) Debug.Log($"{Tag} {h}: {(how == "" ? "hidden" : how)}");
                }
                g.Skin.enabled = how != "";
                grab.SetFingertip(h, how != "" ? Tip(g) : (Vector3?)null);
            }
        }

        static Vector3 Tip(Glove g) => g.Bones[HandLayout.Bone(1, 2)].TransformPoint(Vector3.forward * HandLayout.Length(1, 2));

        /// <summary>Every joint where the headset sees it.</summary>
        bool Tracked(Glove g, XRHand hand)
        {
            for (int b = 0; b < Joints.Length; b++)
            {
                if (!hand.GetJoint(Joints[b]).TryGetPose(out Pose p)) { if (b == 0) return false; continue; }
                g.Bones[b].SetPositionAndRotation(transform.TransformPoint(p.position), transform.rotation * p.rotation);
            }
            return true;
        }

        bool Controlled(Glove g, GrabInput grab)
        {
            int i = (int)g.Hand;
            bool left = g.Hand == Hand.Left;
            var device = grab.Controller(g.Hand);
            if (device == null) return false;
            float grip = _grip[i].ReadValue<float>(), trigger = _trigger[i].ReadValue<float>();
            // Lying on the table? Then nobody's hand is there.
            if ((device.localPosition - g.LastPos).sqrMagnitude > 0.003f * 0.003f || Quaternion.Angle(device.localRotation, g.LastRot) > 1f || grip > 0.1f || trigger > 0.1f)
            {
                g.LastPos = device.localPosition;
                g.LastRot = device.localRotation;
                g.MovedAt = Time.time;
            }
            if (device.localPosition == Vector3.zero || Time.time - g.MovedAt > PutDownSeconds) return false;

            if (HoldingItem(g, trigger)) return true;
            var mount = grab.Mount(g.Hand);
            Place(g, mount, HandHolds.Handle(left, Vector3.zero, 0f));
            bool fist = grab.Velocity(g.Hand).magnitude > 1.2f;
            if (MeleeHands.Holding(g.Hand)) Shape(g, HandShapes.Grab);
            else if (fist) Shape(g, HandShapes.Fist);
            else if (NearOtherHandsItem(g)) Shape(g, HandShapes.Point);
            else Shape(g, HandShapes.Relaxed, HandShapes.Fist, trigger, grip);
            return true;
        }

        /// <summary>The other hand holds the phone or the key and this one comes close: point a finger, ready to press.</summary>
        bool NearOtherHandsItem(Glove g)
        {
            int o = 1 - (int)g.Hand;
            return _item[o] != null && Vector3.Distance(_item[o].position, g.Root.position) < 0.32f;
        }

        bool HoldingItem(Glove g, float trigger)
        {
            int i = (int)g.Hand;
            bool left = g.Hand == Hand.Left;
            if (_item[i] != null && _item[i].gameObject.activeInHierarchy)
            {
                Place(g, _item[i], HandHolds.Flat(left, _itemHalf[i], 0f));
                Shape(g, HandShapes.HoldFlat);
                return true;
            }
            if (_gun[i] == null || !_gun[i].gameObject.activeInHierarchy) return false;
            Place(g, _gun[i], HandHolds.Pistol(left));
            Shape(g, HandShapes.Pistol, HandShapes.PistolFire, trigger, trigger);
            return true;
        }

        // ------------------------------------------------------------------ Editor

        bool Desktop(Glove g)
        {
            var cam = Camera.main;
            if (cam == null) return false;
            bool left = g.Hand == Hand.Left;
            float s = left ? -1f : 1f;
            bool trigger = Mouse.current != null && Mouse.current.leftButton.isPressed;
            float t = Time.time - _punchAt;
            if (left && t < 0.32f)
            {
                // Out fast, back slower, to the point that was hit but no farther than an arm.
                Vector3 to = cam.transform.InverseTransformPoint(_punchTo) - new Vector3(0f, 0f, 0.12f);
                to = Vector3.ClampMagnitude(to, 0.75f);
                float k = t < 0.09f ? t / 0.09f : 1f - (t - 0.09f) / 0.23f;
                Vector3 from = new Vector3(-0.2f, -0.28f, 0.2f);
                Place(g, cam.transform, new Pose(Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, k)), Quaternion.LookRotation((to - from).normalized, Vector3.up)));
                Shape(g, HandShapes.Fist, 40f);
                return true;
            }
            if (HoldingItem(g, trigger ? 1f : 0f)) return true;
            if (MeleeHands.DesktopBlocking)
            {
                Place(g, cam.transform, new Pose(new Vector3(0.12f * s, -0.18f, 0.34f), Quaternion.LookRotation(new Vector3(-0.25f * s, 1f, 0.1f), Vector3.forward)));
                Shape(g, HandShapes.Fist);
                return true;
            }
            if (left && MeleeHands.Holding(Hand.Left))
            {
                Place(g, cam.transform, new Pose(new Vector3(-0.16f, -0.24f, 0.5f), Quaternion.LookRotation(new Vector3(0.15f, 0.1f, 1f), Vector3.up)));
                Shape(g, HandShapes.Grab);
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ posing

        static void Place(Glove g, Transform frame, Pose local)
        {
            g.Root.SetPositionAndRotation(frame.position + frame.rotation * local.position, frame.rotation * local.rotation);
        }

        static void Shape(Glove g, float[] shape, float speed = 16f) => Shape(g, shape, shape, 0f, 0f, speed);

        /// <summary>Between two shapes: the index finger by one amount, the thumb and the others by another.</summary>
        static void Shape(Glove g, float[] open, float[] closed, float index, float others, float speed = 16f)
        {
            float ease = 1f - Mathf.Exp(-speed * Time.deltaTime);
            for (int f = 0; f < HandLayout.Fingers; f++)
                for (int j = 0; j < 3; j++)
                {
                    int k = f * 3 + j, b = k + 1;
                    float want = Mathf.Lerp(open[k], closed[k], f == 1 ? index : others);
                    // Gripping without the trigger straightens the index finger: pointing.
                    if (f == 1 && open == HandShapes.Relaxed) want = Mathf.Lerp(want, HandShapes.Point[k], others * (1f - index));
                    g.Bend[k] = Mathf.Lerp(g.Bend[k], want, ease);
                    g.Bones[b].localPosition = g.RestPos[b];
                    g.Bones[b].localRotation = g.Rest[b] * Quaternion.AngleAxis(g.Bend[k], Vector3.right);
                }
        }
    }
}

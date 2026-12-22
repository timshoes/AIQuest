using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Hands;

namespace Ri.AIQuest.Core
{
    public enum Hand { Left = 0, Right = 1 }

    /// <summary>
    /// One answer to "where is each hand, and is it grabbing?" for controllers and tracked hands.
    /// A hand's anchor follows the tracked palm when hand tracking is on, otherwise the controller.
    /// Grabbing = grip button, or a thumb-index pinch with tracked hands. Also tracks hand speed for
    /// punches. Uses Unity's Input System and XR Hands only (no vendor SDK).
    /// </summary>
    public class GrabInput : MonoBehaviour
    {
        public static GrabInput Instance { get; private set; }

        public Transform LeftController;
        public Transform RightController;
        [Tooltip("Pinch closes below this thumb-index distance (m) and opens above PinchOpen.")]
        public float PinchClose = 0.025f;
        public float PinchOpen = 0.045f;

        readonly Transform[] _anchors = new Transform[2];
        readonly bool[] _grab = new bool[2], _grabPrev = new bool[2], _pinch = new bool[2], _handTracked = new bool[2];
        readonly Vector3[] _lastPos = new Vector3[2], _velocity = new Vector3[2];
        readonly Transform[] _mounts = new Transform[2];
        readonly Vector3?[] _tips = new Vector3?[2];
        InputAction[] _grip, _tracked, _aim;
        XRHandSubsystem _hands;
        static readonly List<XRHandSubsystem> s_Subsystems = new List<XRHandSubsystem>();

        void Awake()
        {
            Instance = this;
            _grip = new[] { Button("<XRController>{LeftHand}/gripPressed"), Button("<XRController>{RightHand}/gripPressed") };
            _tracked = new[] { Button("<XRController>{LeftHand}/isTracked"), Button("<XRController>{RightHand}/isTracked") };
            _aim = new[] { Aim("<XRController>{LeftHand}/pointerRotation"), Aim("<XRController>{RightHand}/pointerRotation") };
            for (int i = 0; i < 2; i++)
            {
                var a = new GameObject($"{(Hand)i} Hand Anchor").transform;
                Transform ctrl = i == 0 ? LeftController : RightController;
                a.SetParent(ctrl != null ? ctrl.parent : transform, false);
                _anchors[i] = a;
                _mounts[i] = new GameObject($"{(Hand)i} Hand Mount").transform;
                _mounts[i].SetParent(a.parent, false);
            }
        }

        static InputAction Aim(string binding)
        {
            var a = new InputAction(binding: binding, type: InputActionType.Value, expectedControlType: "Quaternion");
            a.Enable();
            return a;
        }

        static InputAction Button(string binding)
        {
            var a = new InputAction(binding: binding, type: InputActionType.Button);
            a.Enable();
            return a;
        }

        void OnDestroy()
        {
            foreach (var a in _grip) a?.Dispose();
            foreach (var a in _tracked) a?.Dispose();
            foreach (var a in _aim) a?.Dispose();
        }

        /// <summary>The point that follows this hand (palm or controller), in world space.</summary>
        public Transform Anchor(Hand h) => _anchors[(int)h];
        public Transform Controller(Hand h) => h == Hand.Left ? LeftController : RightController;
        public bool IsGrabbing(Hand h) => _grab[(int)h];
        public bool GrabStarted(Hand h) => _grab[(int)h] && !_grabPrev[(int)h];
        public bool GrabEnded(Hand h) => !_grab[(int)h] && _grabPrev[(int)h];
        public bool HandTracked(Hand h) => _handTracked[(int)h];
        public bool ControllerTracked(Hand h) => _tracked[(int)h].IsPressed();
        public Vector3 Velocity(Hand h) => _velocity[(int)h];
        public XRHand XRHand(Hand h) => _hands == null ? default : h == Hand.Left ? _hands.leftHand : _hands.rightHand;

        /// <summary>
        /// The middle of the closed hand, +Z where it points: the runtime's aim direction for a controller
        /// (its grip pose is tilted against that), the fingers' direction with the thumb up for a tracked hand.
        /// </summary>
        public Transform Mount(Hand h) => _mounts[(int)h];
        /// <summary>What a held thing is parented to: the palm of a tracked hand, or the controller's mount.</summary>
        public Transform HoldFrame(Hand h) => _handTracked[(int)h] ? _anchors[(int)h] : _mounts[(int)h];
        /// <summary>The tip of the index finger, for pressing buttons (the hand itself if no finger is known).</summary>
        public Vector3 Fingertip(Hand h) => _tips[(int)h] ?? _anchors[(int)h].position;
        /// <summary>Set by the drawn hands every frame.</summary>
        public void SetFingertip(Hand h, Vector3? tip) => _tips[(int)h] = tip;

        void Update()
        {
            if (_hands == null || !_hands.running)
            {
                SubsystemManager.GetSubsystems(s_Subsystems);
                _hands = s_Subsystems.Count > 0 ? s_Subsystems[0] : null;
            }

            for (int i = 0; i < 2; i++)
            {
                _grabPrev[i] = _grab[i];
                Transform ctrl = i == 0 ? LeftController : RightController;
                XRHand hand = default;
                bool tracked = false;
                if (_hands != null && _hands.running)
                {
                    hand = i == 0 ? _hands.leftHand : _hands.rightHand;
                    tracked = hand.isTracked;
                }
                _handTracked[i] = tracked;

                if (tracked && hand.GetJoint(XRHandJointID.Palm).TryGetPose(out Pose palm))
                {
                    // Hand poses are in tracking space: the anchor's parent is the tracking space.
                    _anchors[i].localPosition = palm.position;
                    _anchors[i].localRotation = palm.rotation;
                    _mounts[i].localPosition = palm.position + palm.rotation * new Vector3(0f, -0.03f, 0.02f);
                    _mounts[i].localRotation = Quaternion.LookRotation(palm.rotation * Vector3.forward, palm.rotation * (i == 0 ? Vector3.right : Vector3.left));
                    _pinch[i] = Pinch(hand, _pinch[i]);
                }
                else if (ctrl != null)
                {
                    _anchors[i].position = ctrl.position;
                    _anchors[i].rotation = ctrl.rotation;
                    _mounts[i].position = ctrl.position;
                    Quaternion aim = _aim[i].controls.Count > 0 ? _aim[i].ReadValue<Quaternion>() : default;
                    if (aim.x * aim.x + aim.y * aim.y + aim.z * aim.z + aim.w * aim.w > 0.5f) _mounts[i].localRotation = aim;
                    else _mounts[i].rotation = ctrl.rotation;
                    _pinch[i] = false;
                }

                _grab[i] = _grip[i].IsPressed() || _pinch[i];

                Vector3 p = _anchors[i].position;
                float dt = Mathf.Max(Time.deltaTime, 1e-4f);
                _velocity[i] = Vector3.Lerp(_velocity[i], (p - _lastPos[i]) / dt, 0.5f);
                _lastPos[i] = p;
            }
        }

        bool Pinch(XRHand hand, bool wasPinching)
        {
            if (!hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose thumb)) return false;
            if (!hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose index)) return false;
            float d = Vector3.Distance(thumb.position, index.position);
            return wasPinching ? d < PinchOpen : d < PinchClose;
        }
    }
}

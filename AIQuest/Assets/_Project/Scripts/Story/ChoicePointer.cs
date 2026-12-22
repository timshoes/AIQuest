using System;
using Ri.AIQuest.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// The player's way of choosing: a ray from the right controller in the headset (trigger to pick),
    /// the mouse in the Editor (left click to pick), and number keys 1-4 for answer buttons.
    /// No XR Interaction Toolkit: a raycast against <see cref="Choosable"/> colliders.
    /// </summary>
    public class ChoicePointer : MonoBehaviour
    {
        const string Tag = "[Pointer]";

        public Transform Hand;              // the right controller's tracked transform
        public LineRenderer Line;
        public float MaxDistance = 8f;

        /// <summary>Number key 1-4 pressed (index 0-3). Answer panels listen to this in the Editor.</summary>
        public static event Action<int> NumberPressed;
        /// <summary>True while the pointer is on something choosable (the gun holds fire then).</summary>
        public static bool Hovering { get; private set; }

        InputAction _select;
        InputAction[] _numbers;
        Choosable _hover;

        void Awake()
        {
            _select = new InputAction("Select", InputActionType.Button);
            _select.AddBinding("<XRController>{RightHand}/triggerPressed");
            _select.AddBinding("<Mouse>/leftButton");
            _numbers = new InputAction[4];
            for (int i = 0; i < 4; i++)
            {
                _numbers[i] = new InputAction($"Choice{i + 1}", InputActionType.Button);
                _numbers[i].AddBinding($"<Keyboard>/{i + 1}");
            }
        }

        void OnEnable() { _select.Enable(); foreach (var a in _numbers) a.Enable(); }
        void OnDisable() { _select.Disable(); foreach (var a in _numbers) a.Disable(); Hovering = false; }

        void Update()
        {
            for (int i = 0; i < _numbers.Length; i++)
                if (_numbers[i].WasPressedThisFrame()) NumberPressed?.Invoke(i);

            Ray ray;
            bool xr = XRRig.XRActive && Hand != null;
            if (xr)
            {
                var aim = GrabInput.Instance != null ? GrabInput.Instance.Mount(Core.Hand.Right) : Hand;
                ray = new Ray(aim.position, aim.forward);
            }
            else
            {
                var cam = Camera.main;
                var mouse = Mouse.current;
                if (cam == null || mouse == null) return;
                ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            }

            Choosable hit = null;
            float dist = MaxDistance;
            if (Physics.Raycast(ray, out var info, MaxDistance, ~0, QueryTriggerInteraction.Collide))
            {
                hit = info.collider.GetComponentInParent<Choosable>();
                dist = info.distance;
                if (hit != null && !hit.Interactable) hit = null;
            }
            if (hit != _hover)
            {
                if (_hover != null) _hover.SetHover(false);
                _hover = hit;
                if (_hover != null) _hover.SetHover(true);
            }
            Hovering = _hover != null;

            if (Line != null)
            {
                Line.enabled = xr;
                if (xr)
                {
                    Line.SetPosition(0, ray.origin);
                    Line.SetPosition(1, ray.origin + ray.direction * (hit != null ? dist : Mathf.Min(dist, 1.5f)));
                }
            }

            if (_select.WasPressedThisFrame() && _hover != null)
            {
                Debug.Log($"{Tag} chose '{_hover.name}'");
                _hover.Choose();
            }
        }
    }
}

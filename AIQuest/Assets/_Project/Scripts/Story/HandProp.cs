using System;
using Ri.AIQuest.Core;
using Ri.AIQuest.Hands;
using UnityEngine;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// A small prop the player picks up: grip or pinch near it with either hand (controllers or tracked
    /// hands), or a click in the Editor. Let go (headset) and it goes back to where it was resting.
    /// In the Editor a click picks it up, and a click while holding it raises <see cref="ClickedWhileHeld"/>
    /// (used to press the key fob's button). Same grab rules as the phone.
    /// </summary>
    public class HandProp : MonoBehaviour
    {
        const string Tag = "[Prop]";

        public float GrabRadius = 0.22f;
        public Hand? Blocked;
        public Vector3 EditorHoldPos = new Vector3(0.08f, -0.1f, 0.32f);
        public Vector3 EditorHoldEuler = new Vector3(-70f, 0f, 0f);
        public Vector3 XRHoldPos = new Vector3(0f, 0.01f, 0.05f);
        public Vector3 XRHoldEuler = new Vector3(-50f, 0f, 0f);

        [Tooltip("Half its width (m): where the thumb goes.")]
        public float HalfWidth = 0.04f;

        public bool Held { get; private set; }
        public Hand HeldBy { get; private set; }
        public event Action PickedUp;
        public event Action ClickedWhileHeld;

        Transform _space;
        Vector3 _restPos;
        Quaternion _restRot;
        Choosable _pick;

        public void Init(Transform space, Vector3 restPos, Quaternion restRot)
        {
            _space = space;
            _restPos = restPos;
            _restRot = restRot;
            Placeholders.AddBoundsCollider(gameObject, 0.03f);
            _pick = gameObject.AddComponent<Choosable>();
            _pick.PulseOnHover = transform.Find("Model");
            _pick.Chosen = OnClick;
            var col = GetComponent<Collider>();
            if (col != null) col.enabled = !XRRig.XRActive;   // headset: grab, not click
        }

        /// <summary>Moves the place it returns to when let go.</summary>
        public void SetRest(Vector3 pos, Quaternion rot)
        {
            _restPos = pos;
            _restRot = rot;
            if (!Held) { transform.localPosition = pos; transform.localRotation = rot; }
        }

        void OnClick()
        {
            if (XRRig.XRActive) return;
            if (Held) { ClickedWhileHeld?.Invoke(); return; }
            var cam = Camera.main;
            if (cam != null) Hold(cam.transform, Hand.Right, false);
        }

        void Update()
        {
            var grab = GrabInput.Instance;
            if (!XRRig.XRActive) { TurnWithWheel(); return; }
            if (grab == null) return;
            if (!Held)
            {
                for (int i = 0; i < 2; i++)
                {
                    var h = (Hand)i;
                    if (Blocked.HasValue && Blocked.Value == h) continue;
                    if (grab.GrabStarted(h) && Vector3.Distance(grab.Anchor(h).position, transform.position) < GrabRadius)
                    {
                        Hold(grab.HoldFrame(h), h, true);
                        break;
                    }
                }
            }
            else if (!grab.IsGrabbing(HeldBy)) PutDown();
        }

        /// <summary>Editor: the mouse wheel turns what is held, to look at its back. (In the headset the hand does.)</summary>
        void TurnWithWheel()
        {
            float wheel = Held && UnityEngine.InputSystem.Mouse.current != null ? UnityEngine.InputSystem.Mouse.current.scroll.ReadValue().y : 0f;
            if (Mathf.Abs(wheel) > 0.01f) transform.localRotation = Quaternion.Euler(0f, 20f * Mathf.Sign(wheel), 0f) * transform.localRotation;
        }

        void OnDestroy() { if (Held) PlayerHands.LetGo(HeldBy, transform); }

        void Hold(Transform anchor, Hand hand, bool xr)
        {
            Held = true;
            HeldBy = hand;
            transform.SetParent(anchor, false);
            if (xr) PlayerHands.PlaceFlat(hand, transform, HalfWidth, XRHoldPos, XRHoldEuler);
            else
            {
                transform.localPosition = EditorHoldPos;
                transform.localRotation = Quaternion.Euler(EditorHoldEuler);
            }
            PlayerHands.HoldFlat(hand, transform, HalfWidth);
            Debug.Log($"{Tag} {name} picked up ({hand}{(xr ? "" : ", Editor")})");
            PickedUp?.Invoke();
        }

        public void PutDown()
        {
            if (!Held) return;
            Held = false;
            PlayerHands.LetGo(HeldBy, transform);
            transform.SetParent(_space, false);
            transform.localPosition = _restPos;
            transform.localRotation = _restRot;
            Debug.Log($"{Tag} {name} put down");
        }
    }
}

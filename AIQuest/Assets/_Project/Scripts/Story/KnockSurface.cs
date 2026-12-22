using System;
using Ri.AIQuest.Combat;
using Ri.AIQuest.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// A flat thing that can be knocked on: a hand or controller that hits it, the trigger while touching it,
    /// or a click in the Editor. Every knock makes its sound; what happens then is up to the owner.
    /// The surface faces this object's +Z, <see cref="Size"/> across, its face <see cref="Front"/> in front of the pivot.
    /// </summary>
    public class KnockSurface : MonoBehaviour
    {
        public Vector2 Size = new Vector2(0.44f, 0.44f);
        public Vector3 Centre;                // of the face's rectangle, in this object's space
        public float Front = 0.03f;
        public float Near = 0.08f;            // m from the face
        public float MinSpeed = 0.5f;         // m/s, into it
        public AudioClip Clip;
        public float Volume = 0.8f, Pitch = 1f;
        /// <summary>This hand is doing something else here (turning the dial, reaching for the handle).</summary>
        public Func<Hand, bool> Busy;
        public Func<bool> Ready;
        public event Action Knocked;
        /// <summary>When the last knock was.</summary>
        public float Last { get; private set; } = -99f;

        readonly bool[] _ready = { true, true };
        readonly InputAction[] _triggers = new InputAction[2];

        void Start()
        {
            for (int i = 0; i < 2; i++)
            {
                _triggers[i] = new InputAction("Knock", InputActionType.Button, i == 0 ? "<XRController>{LeftHand}/triggerPressed" : "<XRController>{RightHand}/triggerPressed");
                _triggers[i].Enable();
            }
            if (XRRig.XRActive) return;
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = Centre + Vector3.forward * (Front * 0.5f);
            box.size = new Vector3(Size.x, Size.y, Mathf.Max(0.02f, Front));
            box.isTrigger = true;
            gameObject.AddComponent<Choosable>().Chosen = Knock;
        }

        void OnDestroy() { foreach (var t in _triggers) t?.Dispose(); }

        /// <summary>Is this hand on it, or almost?</summary>
        public bool Touching(Hand h)
        {
            var grab = GrabInput.Instance;
            return grab != null && (On(grab.Fingertip(h)) || On(grab.Anchor(h).position));
        }

        bool On(Vector3 world)
        {
            Vector3 p = transform.InverseTransformPoint(world) - Centre;
            return Mathf.Abs(p.x) < Size.x * 0.5f + 0.03f && Mathf.Abs(p.y) < Size.y * 0.5f + 0.03f && p.z > -0.1f && p.z < Front + Near;
        }

        void Update()
        {
            var grab = GrabInput.Instance;
            if (!XRRig.XRActive || grab == null) return;
            for (int i = 0; i < 2; i++)
            {
                var h = (Hand)i;
                float into = Vector3.Dot(grab.Velocity(h), -transform.forward);
                if (into < 0.1f) _ready[i] = true;
                if ((Busy != null && Busy(h)) || !Touching(h)) continue;
                bool hit = _ready[i] && into >= MinSpeed;
                if (!hit && !(_triggers[i] != null && _triggers[i].WasPressedThisFrame())) continue;
                _ready[i] = false;
                Haptics.Pulse(h, 0.7f, 0.04f);
                Knock();
            }
        }

        public void Knock()
        {
            if ((Ready != null && !Ready()) || Time.time - Last < 0.12f) return;
            Last = Time.time;
            Staging.PlayOnce(transform, Clip, Centre + Vector3.forward * Front, Volume, Pitch);
            Knocked?.Invoke();
        }
    }
}

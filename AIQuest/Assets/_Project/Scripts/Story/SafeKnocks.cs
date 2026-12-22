using System;
using System.Collections;
using Ri.AIQuest.Combat;
using Ri.AIQuest.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// Knocking on the safe. A hand or controller that hits the door (or the trigger while touching it;
    /// Editor: a click on the door) is a knock. What is inside answers: the first time with the same number
    /// of knocks, after that with the code, one number at a time. Light leaks round the door with every
    /// knock from inside, so it can be seen as well as heard.
    /// </summary>
    public class SafeKnocks : MonoBehaviour
    {
        const string Tag = "[Safe]";

        public float NearDoor = 0.08f;        // m from the door's face
        public float MinSpeed = 0.5f;         // m/s, into the door
        public float Listen = 0.9f;           // quiet this long: the player has finished knocking

        /// <summary>The player knocked.</summary>
        public event Action Knocked;
        /// <summary>The whole code has been knocked out while the player was near.</summary>
        public bool CodeHeard { get; private set; }
        /// <summary>Nobody answers for now (a guard is near).</summary>
        public bool Hush;

        const float Half = 0.22f, Front = 0.1f;   // half the door's width, and its face, in the safe model's own space

        SafeDial _dial;
        int[] _code;
        SafeRoutes _pace;
        AudioClip _inside, _outside;
        readonly GlowStrip[] _leaks = new GlowStrip[4];
        readonly bool[] _ready = { true, true };
        readonly InputAction[] _triggers = new InputAction[2];
        int _count, _answers;
        float _last, _leak;
        bool _answering;

        public void Init(SafeDial dial, int[] code, SafeRoutes pace, Material additive, AudioClip insideClip)
        {
            _dial = dial;
            _code = code;
            _pace = pace;
            _inside = insideClip;
            _outside = ProceduralSfx.Knock();
            for (int i = 0; i < 4 && additive != null; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, 0f, 90f * i);
                _leaks[i] = GlowStrip.Make("Light Round Door", transform, turn * Vector3.up * (Half + 0.05f) + Vector3.forward * 0.066f, turn, Half * 2f + 0.06f, 0.1f, additive, true);
                _leaks[i].Colour = new Color(0.6f, 0.88f, 1f);
            }
            for (int i = 0; i < 2; i++)
            {
                _triggers[i] = new InputAction("KnockTrigger", InputActionType.Button, i == 0 ? "<XRController>{LeftHand}/triggerPressed" : "<XRController>{RightHand}/triggerPressed");
                _triggers[i].Enable();
            }
            if (!XRRig.XRActive)
            {
                var box = gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0f, 0.06f);
                box.size = new Vector3(0.5f, 0.5f, 0.12f);
                box.isTrigger = true;
                gameObject.AddComponent<Choosable>().Chosen = Knock;
            }
        }

        void OnDestroy() { foreach (var t in _triggers) t?.Dispose(); }

        /// <summary>Is this hand on (or almost on) the door?</summary>
        public bool Touching(Hand h)
        {
            var grab = GrabInput.Instance;
            return grab != null && (OnDoor(grab.Fingertip(h)) || OnDoor(grab.Anchor(h).position));
        }

        bool OnDoor(Vector3 world)
        {
            Vector3 p = transform.InverseTransformPoint(world);
            return Mathf.Abs(p.x) < Half + 0.03f && Mathf.Abs(p.y) < Half + 0.03f && p.z > -0.1f && p.z < Front + NearDoor;
        }

        void Update()
        {
            _leak = Mathf.MoveTowards(_leak, 0f, Time.deltaTime * 3.2f);
            foreach (var l in _leaks) if (l != null) l.Level = _leak;
            if (_dial == null || _dial.Open || _dial.Locked) return;

            var grab = GrabInput.Instance;
            if (XRRig.XRActive && grab != null)
                for (int i = 0; i < 2; i++)
                {
                    var h = (Hand)i;
                    float into = Vector3.Dot(grab.Velocity(h), -transform.forward);
                    if (into < 0.1f) _ready[i] = true;
                    if (_dial.Twisting(h) || !Touching(h)) continue;
                    bool hit = _ready[i] && into >= MinSpeed;
                    if (!hit && !_triggers[i].WasPressedThisFrame()) continue;
                    _ready[i] = false;
                    Haptics.Pulse(h, 0.7f, 0.04f);
                    Knock();
                }

            if (_count > 0 && !_answering && Time.time - _last > Listen)
            {
                int n = Mathf.Min(_count, 10);
                _count = 0;
                if (!Hush) StartCoroutine(Answer(n));
                else Debug.Log($"{Tag} {n} knocks, no answer");
            }
        }

        void Knock()
        {
            if (_dial.Open || _dial.Locked || Time.time - _last < 0.12f) return;
            _last = Time.time;
            Staging.PlayOnce(transform, _outside, Vector3.forward * Front, 0.8f);
            if (!_answering) _count++;
            Knocked?.Invoke();
        }

        IEnumerator Answer(int same)
        {
            _answering = true;
            bool code = _answers++ > 0;
            var groups = code ? _code : new[] { same };
            Debug.Log($"{Tag} knocked {same} times; it knocks back {string.Join("-", groups)}");
            for (int g = 0; g < groups.Length; g++)
            {
                if (g > 0) yield return new WaitForSeconds(_pace.knock_pause);
                for (int i = 0; i < groups[g]; i++)
                {
                    if (_dial.Open || Hush) { _answering = false; yield break; }
                    FromInside();
                    yield return new WaitForSeconds(_pace.knock_gap);
                }
            }
            var eyes = Camera.main;
            if (code && !CodeHeard && eyes != null && Vector3.Distance(eyes.transform.position, transform.position) < 5f)
            {
                CodeHeard = true;
                Debug.Log($"{Tag} the whole code was knocked out");
            }
            _answering = false;
            _count = 0;
        }

        /// <summary>One knock from inside, with its light.</summary>
        public void FromInside()
        {
            Staging.PlayOnce(transform, _inside, Vector3.forward * Front, 1f);
            _leak = 1f;
            if (!XRRig.XRActive) return;
            for (int i = 0; i < 2; i++) if (Touching((Hand)i)) Haptics.Pulse((Hand)i, 0.8f, 0.08f);
        }
    }
}

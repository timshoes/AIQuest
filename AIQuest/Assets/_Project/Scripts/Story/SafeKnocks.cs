using System;
using System.Collections;
using Ri.AIQuest.Combat;
using Ri.AIQuest.Core;
using UnityEngine;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// Knocking on the safe (see <see cref="KnockSurface"/>). What is inside answers: the first time with the same number
    /// of knocks, after that with the code, one number at a time. Light leaks round the door with every
    /// knock from inside, so it can be seen as well as heard.
    /// </summary>
    public class SafeKnocks : MonoBehaviour
    {
        const string Tag = "[Safe]";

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
        AudioClip _inside;
        KnockSurface _surface;
        readonly GlowStrip[] _leaks = new GlowStrip[4];
        int _count, _answers;
        float _leak;
        bool _answering;

        public void Init(SafeDial dial, int[] code, SafeRoutes pace, Material additive, AudioClip insideClip)
        {
            _dial = dial;
            _code = code;
            _pace = pace;
            _inside = insideClip;
            _surface = gameObject.AddComponent<KnockSurface>();
            _surface.Size = Vector2.one * Half * 2f;
            _surface.Front = Front;
            _surface.Clip = insideClip;                    // the same steel, heard from this side
            _surface.Volume = 0.5f;
            _surface.Pitch = 1.5f;
            _surface.Busy = dial.Twisting;
            _surface.Ready = () => !_dial.Open && !_dial.Locked;
            _surface.Knocked += OnKnock;
            for (int i = 0; i < 4 && additive != null; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, 0f, 90f * i);
                _leaks[i] = GlowStrip.Make("Light Round Door", transform, turn * Vector3.up * (Half + 0.05f) + Vector3.forward * 0.066f, turn, Half * 2f + 0.06f, 0.1f, additive, true);
                _leaks[i].Colour = new Color(0.6f, 0.88f, 1f);
            }
        }

        /// <summary>Is this hand on (or almost on) the door?</summary>
        public bool Touching(Hand h) => _surface != null && _surface.Touching(h);

        void Update()
        {
            _leak = Mathf.MoveTowards(_leak, 0f, Time.deltaTime * 3.2f);
            foreach (var l in _leaks) if (l != null) l.Level = _leak;
            if (_dial == null || _dial.Open || _dial.Locked) return;

            if (_count > 0 && !_answering && Time.time - _surface.Last > Listen)
            {
                int n = Mathf.Min(_count, 10);
                _count = 0;
                if (!Hush) StartCoroutine(Answer(n));
                else Debug.Log($"{Tag} {n} knocks, no answer");
            }
        }

        void OnKnock()
        {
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

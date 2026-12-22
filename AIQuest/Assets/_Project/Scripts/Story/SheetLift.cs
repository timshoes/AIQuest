using System;
using System.Collections.Generic;
using Ri.AIQuest.Combat;
using Ri.AIQuest.Core;
using UnityEngine;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// A dust sheet that can be lifted: grip it and raise the hand, and its hem comes up with it. Let go
    /// and it falls back, so the real furniture under it never loses its cover for long. Editor: a click
    /// lifts it for a few seconds. Now and then a draught stirs the hem.
    /// </summary>
    public class SheetLift : MonoBehaviour
    {
        const string Tag = "[Sheet]";

        public Vector3 Size;                  // the furniture's, pivot at the middle of its foot
        public AudioClip Rustle;
        public event Action Lifted;           // first time it comes up far enough to look under
        public bool Up => _hem > Size.y * 0.4f;

        struct Part { public Transform T; public float Bottom, Top; }
        readonly List<Part> _parts = new List<Part>();
        float _hem, _editorUntil, _startY, _nextStir;
        int _by = -1;
        bool _told;

        void Start()
        {
            foreach (Transform t in transform)
                if (t.name == "Sheet") _parts.Add(new Part { T = t, Bottom = t.localPosition.y - t.localScale.y * 0.5f, Top = t.localPosition.y + t.localScale.y * 0.5f });
            _nextStir = Time.time + 6f;
            if (XRRig.XRActive) return;
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, Size.y * 0.5f, 0f);
            box.size = Size + new Vector3(0.05f, 0f, 0.05f);
            box.isTrigger = true;
            gameObject.AddComponent<Choosable>().Chosen = () => { _editorUntil = Time.time + 4f; Sound(0.7f); };
        }

        void OnDestroy()
        {
            Set(0f);
            Destroy(GetComponent<Choosable>());
            Destroy(GetComponent<BoxCollider>());
        }

        void Update()
        {
            float want = Time.time < _editorUntil ? Size.y * 0.75f : 0f;
            var grab = GrabInput.Instance;
            if (XRRig.XRActive && grab != null)
            {
                if (_by < 0)
                    for (int i = 0; i < 2 && _by < 0; i++)
                    {
                        Vector3 p = transform.InverseTransformPoint(grab.Anchor((Hand)i).position);
                        if (!grab.GrabStarted((Hand)i) || Mathf.Abs(p.x) > Size.x * 0.5f + 0.12f || Mathf.Abs(p.z) > Size.z * 0.5f + 0.12f || p.y < -0.1f || p.y > Size.y + 0.1f) continue;
                        _by = i;
                        _startY = p.y;
                        Sound(0.7f);
                        Haptics.Pulse((Hand)i, 0.3f, 0.04f);
                    }
                else if (!grab.IsGrabbing((Hand)_by)) { _by = -1; Sound(0.5f); }
                if (_by >= 0) want = Mathf.Clamp((transform.InverseTransformPoint(grab.Anchor((Hand)_by).position).y - _startY) * 1.3f, 0f, Size.y * 0.8f);
            }
            float hem = _hem;
            if (want > 0f || _hem > 0.03f) hem = Mathf.MoveTowards(_hem, want, Time.deltaTime * (want > _hem ? 2.2f : 1.6f));
            else
            {
                // A draught, for a second, every so often.
                float t = Time.time - _nextStir;
                hem = t > 0f && t < 1.4f && !_told ? 0.025f * Mathf.Sin(t / 1.4f * Mathf.PI) * (1f + 0.4f * Mathf.Sin(t * 19f)) : 0f;
                if (t >= 1.4f) { _nextStir = Time.time + UnityEngine.Random.Range(9f, 15f); if (!_told) Sound(0.25f); }
            }
            if (!Mathf.Approximately(hem, _hem)) Set(hem);
            if (Up && !_told) { _told = true; Debug.Log($"{Tag} {name} lifted"); Lifted?.Invoke(); }
        }

        /// <summary>The cloth gathers upward: every side keeps its top and loses its bottom.</summary>
        void Set(float hem)
        {
            _hem = hem;
            foreach (var p in _parts)
            {
                if (p.T == null) continue;
                bool flare = p.Top < Size.y * 0.5f;                   // the wider hem at the floor moves as it is
                float bottom = flare ? p.Bottom + hem : Mathf.Min(p.Bottom + hem, p.Top - 0.03f), top = flare ? p.Top + hem : p.Top;
                Vector3 at = p.T.localPosition, size = p.T.localScale;
                at.y = (bottom + top) * 0.5f;
                size.y = top - bottom;
                p.T.localPosition = at;
                p.T.localScale = size;
            }
        }

        void Sound(float volume) => Staging.PlayOnce(transform, Rustle, Vector3.up * Size.y * 0.5f, volume);
    }
}

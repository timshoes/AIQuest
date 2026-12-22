using Ri.AIQuest.Combat;
using Ri.AIQuest.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// Listening at a door: the head close to it for a second, and the room hushes while the other side
    /// comes clear. Editor: hold L while looking at it. Nothing says so on screen; the voices are already
    /// there, very low, for anyone who comes near.
    /// The door faces this object's +Z; its face is a rectangle standing on the pivot.
    /// </summary>
    public class EarToDoor : MonoBehaviour
    {
        const string Tag = "[Listen]";

        public Vector2 Size = new Vector2(1f, 2.1f);
        public float Near = 0.25f;        // head to the door (m); a small room lets the player stand further off
        public float Hold = 1f;
        /// <summary>What there is to hear: the next sound, and the quiet after it.</summary>
        public System.Func<(AudioClip clip, float gap)> Next;

        AudioSource _src;
        float _close, _level, _nextAt;
        bool _told;
        public float Level => _level;

        void Start()
        {
            _src = Staging.Source(transform, "Far Side", new Vector3(0f, Size.y * 0.65f, -0.5f), 1f, 6f);
            _src.bypassListenerEffects = true;        // the hush is for this side
        }

        void Update()
        {
            var cam = Camera.main;
            if (cam == null || Next == null) return;
            Vector3 p = transform.InverseTransformPoint(cam.transform.position);
            bool at;
            if (XRRig.XRActive) at = Mathf.Abs(p.x) < Size.x * 0.6f && p.y > 0f && p.y < Size.y + 0.1f && p.z > -0.2f && p.z < Near;
            else
            {
                Vector3 to = transform.TransformPoint(new Vector3(0f, Size.y * 0.55f, 0f)) - cam.transform.position;
                at = Keyboard.current != null && Keyboard.current.lKey.isPressed && Vector3.Angle(cam.transform.forward, to) < 30f && to.magnitude < 3f;
            }
            _close = at ? _close + Time.deltaTime : 0f;
            bool listening = _close >= Hold;
            _level = Mathf.MoveTowards(_level, listening ? 1f : 0f, Time.deltaTime * 1.6f);
            if (ScreenFx.Instance != null && (_level > 0f || _told)) ScreenFx.Instance.Hush(_level);
            if (listening && !_told) { _told = true; Debug.Log($"{Tag} at {name}"); }
            if (_level <= 0f) _told = false;

            // Close to the door but not at it: just enough to notice.
            float faint = Mathf.Clamp01(1.4f - new Vector3(p.x, 0f, p.z).magnitude) * 0.12f;
            _src.volume = Mathf.Lerp(faint, 1f, _level);
            if (_src.volume < 0.01f || Time.time < _nextAt) return;
            var (clip, gap) = Next();
            if (clip == null) { _nextAt = Time.time + 1f; return; }
            _src.PlayOneShot(clip);
            _nextAt = Time.time + clip.length + gap;
        }

        void OnDestroy() { if (ScreenFx.Instance != null && _level > 0f) ScreenFx.Instance.Hush(0f); }
    }
}

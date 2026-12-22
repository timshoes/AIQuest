using System;
using Ri.AIQuest.Combat;
using Ri.AIQuest.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// A hand-pulled lift (docs/design/freer-story.md, section 8). The player stands on their own real floor;
    /// only the shaft behind the closed gate moves, and only while hands pull the rope down. It never drifts,
    /// bounces or goes up, and never faster than <see cref="MaxSpeed"/>.
    /// Grip the rope with either hand (controllers or tracked hands) and pull down, again and again.
    /// Without pulling: hold a thumbstick down, close to the gate. Editor: hold the down arrow.
    /// This object stands on the floor line of the wall, +Z into the room.
    /// Sizes and speeds are starting values [UNVERIFIED]: comfort needs a headset.
    /// </summary>
    public class RopeLift : MonoBehaviour
    {
        const string Tag = "[Lift]";
        const float RopeOut = 0.35f, GripRadius = 0.13f, MarkGap = 0.3f, StickSpeed = 0.5f, Reach = 1.6f;

        public float Total = 4f, MaxSpeed = 0.8f;
        public bool Unlocked;                    // the brake is off
        public Transform Shaft;                  // moves up by the distance pulled
        public AudioClip CreakClip, BrakeClip;
        public float Down { get; private set; }
        public Transform Rope { get; private set; }
        /// <summary>Where a hand would take the rope.</summary>
        public Transform Grip { get; private set; }
        public event Action Started, Arrived;

        float _width, _height, _top, _shaftY, _nextCreak = 0.05f, _nextBuzz, _brakeAt, _stirAt;
        Transform _gate;
        readonly Transform[] _marks = new Transform[12];
        readonly bool[] _held = new bool[2];
        readonly float[] _low = new float[2];
        InputAction _left, _right;
        int _turnOf;

        public void Build(float width, float height, float ceiling, Transform shaft, Material iron, Material cloth)
        {
            _width = width;
            _height = height;
            _top = Mathf.Max(ceiling - 0.03f, height);
            Shaft = shaft;
            if (shaft != null) _shaftY = shaft.localPosition.y;

            // The gate: upright bars a hand can't pass, three rails, a frame. It stays shut until the bottom.
            _gate = new GameObject("Gate").transform;
            _gate.SetParent(transform, false);
            var dark = new Color(0.13f, 0.13f, 0.14f);
            int bars = Mathf.RoundToInt(width / 0.12f);
            for (int i = 0; i <= bars; i++) Part("Bar", PrimitiveType.Cube, _gate, new Vector3(-width * 0.5f + width * i / bars, height * 0.5f, 0.05f), new Vector3(0.016f, height, 0.016f), iron, dark);
            foreach (float y in new[] { 0.06f, height * 0.48f, height - 0.05f }) Part("Rail", PrimitiveType.Cube, _gate, new Vector3(0f, y, 0.062f), new Vector3(width, 0.04f, 0.012f), iron, dark);
            foreach (float s in new[] { -1f, 1f }) Part("Post", PrimitiveType.Cube, transform, new Vector3(s * (width * 0.5f + 0.03f), height * 0.5f, 0.045f), new Vector3(0.06f, height + 0.06f, 0.07f), iron, dark * 1.3f);
            Part("Lintel", PrimitiveType.Cube, transform, new Vector3(0f, height + 0.03f, 0.045f), new Vector3(width + 0.12f, 0.06f, 0.07f), iron, dark * 1.3f);

            // The rope hangs from the ceiling, turned about its top so that it can sway.
            Rope = new GameObject("Rope").transform;
            Rope.SetParent(transform, false);
            Rope.localPosition = new Vector3(0f, _top, RopeOut);
            float length = _top - 0.12f;
            var hemp = new Color(0.55f, 0.43f, 0.27f);
            Part("Strand", PrimitiveType.Cylinder, Rope, new Vector3(0f, -length * 0.5f, 0f), new Vector3(0.03f, length * 0.5f, 0.03f), cloth, hemp);
            Part("Ring", PrimitiveType.Cylinder, Rope, new Vector3(0f, -0.01f, 0f), new Vector3(0.1f, 0.012f, 0.1f), iron, dark);
            for (int i = 0; i < _marks.Length; i++) _marks[i] = Part("Twine", PrimitiveType.Cylinder, Rope, Vector3.zero, new Vector3(0.036f, 0.012f, 0.036f), cloth, hemp * 0.55f);
            Grip = new GameObject("Grip").transform;
            Grip.SetParent(Rope, false);
            Grip.localPosition = new Vector3(0f, 1.35f - _top, 0f);
            Marks();
        }

        void Awake()
        {
            _left = Stick("LeftHand");
            _right = Stick("RightHand");
        }

        static InputAction Stick(string hand)
        {
            var a = new InputAction("Lift " + hand, InputActionType.Value);
            a.AddBinding($"<XRController>{{{hand}}}/thumbstick/y");
            a.Enable();
            return a;
        }

        void OnDestroy() { _left?.Dispose(); _right?.Dispose(); }

        void Update()
        {
            if (Rope == null) return;
            Sway();
            float pull = Hands();
            bool near = Near();
            float stick = near ? Mathf.Max(-_left.ReadValue<float>(), -_right.ReadValue<float>()) : 0f;
            if (stick > 0.5f) pull = Mathf.Max(pull, StickSpeed * stick * Time.deltaTime);
            if (!XRRig.XRActive && near && Keyboard.current != null && Keyboard.current.downArrowKey.isPressed) pull = Mathf.Max(pull, StickSpeed * Time.deltaTime);
            if (pull <= 0f || Down >= Total) return;
            if (!Unlocked)
            {
                if (Time.time > _brakeAt) { _brakeAt = Time.time + 1.2f; Sound(BrakeClip, 0.4f, 1f); Debug.Log($"{Tag} the brake is on"); }
                return;
            }

            if (Down <= 0f) { Debug.Log($"{Tag} going down"); Started?.Invoke(); }
            Down = Mathf.Min(Total, Down + Mathf.Min(pull, MaxSpeed * Time.deltaTime));
            if (Shaft != null) { var p = Shaft.localPosition; p.y = _shaftY + Down; Shaft.localPosition = p; }
            Marks();
            if (Down > _nextCreak) { _nextCreak = Down + 0.45f; Sound(CreakClip, 0.55f, 0.75f + 0.12f * (_turnOf++ % 3)); }
            if (Down > _nextBuzz)
            {
                _nextBuzz = Down + 0.08f;
                for (int i = 0; i < 2; i++) if (_held[i]) Haptics.Pulse((Hand)i, 0.18f, 0.02f);
            }
            if (Down < Total) return;
            Debug.Log($"{Tag} at the bottom");
            Sound(BrakeClip, 0.8f, 0.8f);
            Haptics.Pulse(Hand.Left, 0.5f, 0.08f);
            Haptics.Pulse(Hand.Right, 0.5f, 0.08f);
            Arrived?.Invoke();
        }

        /// <summary>How far the hands on the rope have pulled it down since the last frame.</summary>
        float Hands()
        {
            var grab = GrabInput.Instance;
            if (!XRRig.XRActive || grab == null) return 0f;
            float pull = 0f;
            for (int i = 0; i < 2; i++)
            {
                var h = (Hand)i;
                Vector3 p = transform.InverseTransformPoint(grab.Anchor(h).position);
                float off = new Vector2(p.x, p.z - RopeOut).magnitude;
                if (!_held[i])
                {
                    if (!grab.GrabStarted(h) || off > GripRadius || p.y > _top) continue;
                    _held[i] = true;
                    _low[i] = p.y;
                    Haptics.Pulse(h, 0.35f, 0.04f);
                    continue;
                }
                if (!grab.IsGrabbing(h) || off > 0.4f) { _held[i] = false; continue; }
                // Counted from the lowest point of this grip, so a hand that trembles or goes up moves nothing.
                if (p.y >= _low[i]) continue;
                pull = Mathf.Max(pull, _low[i] - p.y);
                _low[i] = p.y;
            }
            return pull;
        }

        /// <summary>In front of the gate and looking its way.</summary>
        bool Near()
        {
            var cam = Camera.main;
            if (cam == null) return false;
            Vector3 p = transform.InverseTransformPoint(cam.transform.position);
            Vector3 look = transform.InverseTransformDirection(cam.transform.forward);
            float reach = XRRig.XRActive ? Reach : 4f;
            return p.z > 0f && p.z < reach && Mathf.Abs(p.x) < Mathf.Max(0.9f, reach * 0.5f) && look.z < -0.5f;
        }

        void Marks()
        {
            for (int i = 0; i < _marks.Length; i++)
            {
                float y = -0.05f - Mathf.Repeat(Down, MarkGap) - i * MarkGap;
                _marks[i].localPosition = new Vector3(0f, y, 0f);
                _marks[i].gameObject.SetActive(y > -(_top - 0.14f));
            }
        }

        /// <summary>A draught comes up the shaft: the rope stirs and creaks.</summary>
        public void Stir()
        {
            _stirAt = Time.time;
            Sound(CreakClip, 0.4f, 0.7f);
        }

        void Sway()
        {
            float t = Time.time - _stirAt;
            bool still = _held[0] || _held[1] || t > 5f || _stirAt <= 0f;
            float a = still ? 0f : 1.6f * Mathf.Sin(t * 2.3f) * Mathf.Exp(-t * 0.7f);
            Rope.localRotation = Quaternion.Euler(a * 0.6f, 0f, a);
        }

        /// <summary>Slides the gate to one side.</summary>
        public System.Collections.IEnumerator OpenGate(AudioClip clip)
        {
            Sound(clip, 0.7f, 0.9f);
            for (float t = 0f; t < 1f && _gate != null; t += Time.deltaTime / 0.9f)
            {
                float u = Mathf.SmoothStep(0f, 1f, t);
                _gate.localScale = new Vector3(1f - 0.88f * u, 1f, 1f);      // it folds up like a lift gate
                _gate.localPosition = new Vector3(-_width * 0.44f * u, 0f, 0f);
                yield return null;
            }
        }

        void Sound(AudioClip clip, float volume, float pitch)
        {
            if (clip != null) Staging.PlayOnce(transform, clip, new Vector3(0f, _height * 0.75f, 0.1f), volume, pitch);
        }

        static Transform Part(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, Color colour)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", new Color(colour.r, colour.g, colour.b, 1f));
            r.SetPropertyBlock(block);
            return go.transform;
        }
    }
}

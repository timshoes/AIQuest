using System;
using System.Collections;
using System.Collections.Generic;
using Ri.AIQuest.Combat;
using Ri.AIQuest.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// The combination dial on the mansion safe: numbers like a clock face, 12 at the top.
    ///   Headset: grip the knob and twist, or thumbstick left/right; hold still for a second or pull
    ///   the trigger to set a number.
    ///   Editor: left/right arrows or the mouse wheel to turn, Enter to set.
    /// Turned slowly, the right number for the position being set answers differently: a lower double click
    /// and a longer buzz, clearer with the head close or a hand flat on the door. Turned fast, all numbers
    /// click alike. A wrong code only spins back.
    /// </summary>
    public class SafeDial : MonoBehaviour
    {
        const string Tag = "[Safe]";

        public float GrabRadius = 0.16f;
        public float TwistGain = 1.6f;      // wrists only turn so far
        public float ReachMetres = 2f;      // thumbstick and trigger only count this close

        public bool Open { get; private set; }
        public int WrongTries { get; private set; }
        public int Value { get; private set; }
        /// <summary>Raised for every number set and every wrong try: the player is making progress.</summary>
        public event Action Touched;
        /// <summary>Raised when a whole wrong code was tried.</summary>
        public event Action Wrong;
        /// <summary>Nothing turns while there is something else to deal with.</summary>
        public bool Locked;
        /// <summary>Seconds a number needs before the next one, for the dial to give itself away.</summary>
        public float SlowSeconds = 0.4f;
        public SafeKnocks Knocks;
        public bool Twisting(Hand h) => _twisting == (int)h;

        int[] _code;
        int _min, _count;
        float _holdSeconds, _step, _angle;
        Transform _door, _dial;
        Text _dots;
        readonly List<int> _entered = new List<int>();
        bool _busy, _moved;
        float _still, _nextStick;
        int _twisting = -1;
        Vector3 _prevUp;
        AudioSource _audio;
        AudioClip _click, _clunk, _thud, _tumbler;
        float _changedAt;
        InputAction _trigger, _stick;

        public void Init(int[] code, int min, int max, float holdSeconds)
        {
            _code = code;
            _min = min;
            _count = Mathf.Max(2, max - min + 1);
            _step = 360f / _count;
            _holdSeconds = Mathf.Max(0.3f, holdSeconds);
            Value = max;

            var model = transform.Find("Model") ?? transform;
            _door = model.Find("Door") ?? model;
            _dial = _door.Find("Dial");
            if (_dial == null)
            {
                Debug.LogWarning($"{Tag} the safe model has no Door/Dial child: using an invisible dial at its centre");
                _dial = new GameObject("Dial").transform;
                _dial.SetParent(_door, false);
                _dial.localPosition = new Vector3(0f, 0f, 0.1f);
            }

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.spatialBlend = 1f;
            _audio.minDistance = 0.5f;
            _audio.maxDistance = 10f;
            _audio.rolloffMode = AudioRolloffMode.Linear;
            _click = ProceduralSfx.FobClick();
            _tumbler = ProceduralSfx.Tumbler();
            _clunk = ProceduralSfx.Clunk();
            _thud = ProceduralSfx.Thud();

            // The numbers sit on the door around the knob. Text faces the viewer (canvas forward = into the wall).
            var canvas = MansionSequence.WorldCanvas("Dial Numbers", _door, _dial.localPosition + new Vector3(0f, 0f, 0.004f), Quaternion.Euler(0f, 180f, 0f), new Vector2(800f, 1000f), 0.0005f, out _);
            for (int i = 0; i < _count; i++)
            {
                int number = _min + i;
                float a = (i + 1) * _step * Mathf.Deg2Rad;   // the highest number ends up at the top
                var t = MansionSequence.WorldText(number.ToString(), canvas, new Vector2(90f, 60f), new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * 225f, 46, new Color(0.85f, 0.85f, 0.8f));
                t.alignment = TextAnchor.MiddleCenter;
            }
            _dots = MansionSequence.WorldText("", canvas, new Vector2(600f, 80f), new Vector2(0f, 345f), 54, new Color(1f, 0.85f, 0.35f));
            _dots.alignment = TextAnchor.MiddleCenter;
            ShowDots();

            _trigger = new InputAction("SafeSet", InputActionType.Button);
            _trigger.AddBinding("<XRController>{LeftHand}/triggerPressed");
            _trigger.AddBinding("<XRController>{RightHand}/triggerPressed");
            _trigger.Enable();
            _stick = new InputAction("SafeTurn", InputActionType.Value);
            _stick.AddBinding("<XRController>{LeftHand}/thumbstick/x");
            _stick.AddBinding("<XRController>{RightHand}/thumbstick/x");
            _stick.Enable();
            Debug.Log($"{Tag} dial ready: {_min} to {max}, {code.Length} numbers");
        }

        void OnDestroy() { _trigger?.Dispose(); _stick?.Dispose(); }

        void Update()
        {
            if (_code == null || Open || _busy) return;
            if (Locked) { _twisting = -1; return; }
            if (XRRig.XRActive) UpdateXR(); else UpdateEditor();
        }

        void UpdateEditor()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            float wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
            if (kb.rightArrowKey.wasPressedThisFrame || wheel > 0.01f) Turn(_step);
            if (kb.leftArrowKey.wasPressedThisFrame || wheel < -0.01f) Turn(-_step);
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) StartCoroutine(Commit());
        }

        void UpdateXR()
        {
            var grab = GrabInput.Instance;
            if (grab == null) return;
            if (_twisting < 0)
            {
                for (int i = 0; i < 2; i++)
                    if (grab.GrabStarted((Hand)i) && Vector3.Distance(grab.Anchor((Hand)i).position, _dial.position) < GrabRadius)
                    {
                        _twisting = i;
                        _prevUp = grab.Anchor((Hand)i).up;
                        _moved = false;
                        _still = 0f;
                        break;
                    }
            }
            else if (!grab.IsGrabbing((Hand)_twisting))
            {
                _twisting = -1;
                Snap();
            }
            else
            {
                Vector3 axis = _door.forward;   // out of the wall, toward the player
                Vector3 up = grab.Anchor((Hand)_twisting).up;
                Vector3 a = Vector3.ProjectOnPlane(_prevUp, axis), b = Vector3.ProjectOnPlane(up, axis);
                _prevUp = up;
                if (a.sqrMagnitude > 0.05f && b.sqrMagnitude > 0.05f) Turn(Vector3.SignedAngle(a, b, axis) * TwistGain);
                _still += Time.deltaTime;       // Turn resets it whenever the number changes
                if (_moved && _still >= _holdSeconds) { StartCoroutine(Commit()); return; }
            }

            var cam = Camera.main;
            if (cam == null || Vector3.Distance(cam.transform.position, _dial.position) > ReachMetres) return;
            float x = _stick.ReadValue<float>();
            if (Mathf.Abs(x) > 0.6f && Time.time >= _nextStick) { _nextStick = Time.time + 0.25f; Turn(Mathf.Sign(x) * _step); }
            bool onDoor = _twisting < 0 && Knocks != null && (Knocks.Touching(Hand.Left) || Knocks.Touching(Hand.Right));   // that trigger is a knock
            if (_trigger.WasPressedThisFrame() && !onDoor) StartCoroutine(Commit());
        }

        /// <summary>Positive = clockwise as the player sees it (a positive turn about the axis pointing at them).</summary>
        void Turn(float degrees)
        {
            _angle += degrees;
            _dial.localRotation = Quaternion.Euler(0f, 0f, _angle);
            int v = ValueAt(_angle);
            if (v == Value) return;
            Value = v;
            _moved = true;
            _still = 0f;
            bool slow = Time.time - _changedAt >= SlowSeconds * 0.95f;
            _changedAt = Time.time;
            if (slow && _entered.Count < _code.Length && v == _code[_entered.Count]) Tumble();
            else Click(0.25f);
        }

        int ValueAt(float angle)
        {
            int k = Mathf.RoundToInt(angle / _step) % _count;
            if (k < 0) k += _count;
            return k == 0 ? _min + _count - 1 : _min + k - 1;
        }

        void Snap()
        {
            _angle = Mathf.Round(_angle / _step) * _step;
            _dial.localRotation = Quaternion.Euler(0f, 0f, _angle);
        }

        /// <summary>The right number, passed slowly. Close by it is plain; from arm's length it is easy to miss.</summary>
        void Tumble()
        {
            var cam = Camera.main;
            bool close = cam != null && Vector3.Distance(cam.transform.position, _dial.position) < 0.6f;
            if (Knocks != null) for (int i = 0; i < 2; i++) close |= _twisting != i && Knocks.Touching((Hand)i);
            _audio.PlayOneShot(_tumbler, close ? 1f : 0.5f);
            Haptics.Pulse(Hand.Left, close ? 0.7f : 0.4f, 0.12f);
            Haptics.Pulse(Hand.Right, close ? 0.7f : 0.4f, 0.12f);
            Debug.Log($"{Tag} {Value} clicks twice{(close ? " (listening close)" : "")}");
        }

        void Click(float strength)
        {
            _audio.PlayOneShot(_click, 0.6f);
            Haptics.Pulse(Hand.Left, strength, 0.03f);
            Haptics.Pulse(Hand.Right, strength, 0.03f);
        }

        void ShowDots()
        {
            string s = "";
            for (int i = 0; i < _code.Length; i++) s += i < _entered.Count ? $" {_entered[i]} " : " - ";
            _dots.text = s;
        }

        IEnumerator Commit()
        {
            _busy = true;
            _moved = false;
            _still = 0f;
            Snap();
            _entered.Add(Value);
            Debug.Log($"{Tag} number {_entered.Count} set: {Value}");
            Click(0.6f);
            ShowDots();
            Touched?.Invoke();
            yield return new WaitForSeconds(0.25f);
            if (_entered.Count >= _code.Length)
            {
                bool right = true;
                for (int i = 0; i < _code.Length; i++) right &= _entered[i] == _code[i];
                if (right)
                {
                    Debug.Log($"{Tag} open after {WrongTries} wrong tries");
                    _audio.PlayOneShot(_clunk, 1f);
                    _dots.text = "";
                    yield return new WaitForSeconds(0.5f);
                    for (float t = 0f; t < 1.4f; t += Time.deltaTime)
                    {
                        _door.localRotation = Quaternion.Euler(0f, Mathf.SmoothStep(0f, 105f, t / 1.4f), 0f);
                        yield return null;
                    }
                    Open = true;
                    yield break;
                }
                WrongTries++;
                Wrong?.Invoke();
                Debug.Log($"{Tag} wrong code (try {WrongTries}): dial spins back");
                _audio.PlayOneShot(_thud, 0.7f);
                float from = Mathf.Repeat(_angle, 360f);
                for (float t = 0f; t < 0.7f; t += Time.deltaTime)
                {
                    _dial.localRotation = Quaternion.Euler(0f, 0f, Mathf.SmoothStep(from, 0f, t / 0.7f));
                    yield return null;
                }
                _angle = 0f;
                Value = ValueAt(0f);
                _dial.localRotation = Quaternion.identity;
                _entered.Clear();
                ShowDots();
            }
            _twisting = -1;   // grip again for the next number
            _busy = false;
        }
    }
}

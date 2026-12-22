using System;
using System.Collections;
using System.Collections.Generic;
using Ri.AIQuest.Core;
using Ri.AIQuest.Hands;
using UnityEngine;
using UnityEngine.UI;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// The phone: the player's dossier and ticket in one prop. Lies on a table, rings and buzzes,
    /// and is picked up with either hand: grip or pinch near it (controllers or tracked hands), or a
    /// click in the Editor. Let go and it returns to where it was lying. Shows messages from an
    /// unlisted number and buttons (thumbs up, the ticket) that can be pressed with the pointer,
    /// a click, or by touching them with a fingertip or controller.
    /// </summary>
    public class PhoneProp : MonoBehaviour
    {
        const string Tag = "[Phone]";
        const float CanvasW = 680f, CanvasH = 1450f, HalfWidth = 0.0375f;

        public float GrabRadius = 0.2f;
        public AudioClip RingClip, MessageClip;

        public bool Held { get; private set; }
        public Hand HeldBy { get; private set; }
        public event Action PickedUp;

        Transform _space;
        Vector3 _restPos;
        Quaternion _restRot;
        Transform _model;
        Text _header, _status, _messages;
        RectTransform _buttons;
        readonly List<Choosable> _live = new List<Choosable>();
        AudioSource _audio;
        Coroutine _ringing;
        Choosable _editorPick;
        bool _editorHeld;
        Collider _pickCollider;
        float _pokeCooldown;
        readonly Collider[] _poke = new Collider[6];

        /// <summary>Hand that is not allowed to grab (the gun hand once armed).</summary>
        public Hand? Blocked;

        public void Init(Transform space, Vector3 restPos, Quaternion restRot)
        {
            _space = space;
            _restPos = restPos;
            _restRot = restRot;
            _model = transform.Find("Model");
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.spatialBlend = 1f;
            _audio.minDistance = 0.5f;
            _audio.maxDistance = 8f;
            _audio.rolloffMode = AudioRolloffMode.Linear;
            BuildScreen();
            // Editor: click the phone to pick it up or put it down.
            Placeholders.AddBoundsCollider(gameObject, 0.03f);
            _pickCollider = GetComponent<Collider>();
            if (_pickCollider != null) _pickCollider.enabled = !XRRig.XRActive;   // headset: grab, not click
            _editorPick = gameObject.AddComponent<Choosable>();
            _editorPick.PulseOnHover = _model;
            _editorPick.Chosen = ToggleEditorHold;
        }

        void BuildScreen()
        {
            var go = new GameObject("Screen", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.0105f, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // face up, top toward +Z
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(CanvasW, CanvasH);
            rt.localScale = Vector3.one * 0.0001f;   // 68 x 145 mm

            var bg = Child<Image>("Background", go.transform);
            bg.color = new Color(0.03f, 0.03f, 0.05f, 1f);
            SpeechPanel.Stretch((RectTransform)bg.transform, 0f);

            _header = Label("Header", go.transform, 54, new Color(0.7f, 0.75f, 0.85f), FontStyle.Bold, 40f, 60f, 100f);
            _header.alignment = TextAnchor.UpperCenter;
            _status = Label("Status", go.transform, 64, Color.white, FontStyle.Bold, 40f, 200f, 200f);
            _status.alignment = TextAnchor.UpperCenter;
            _messages = Label("Messages", go.transform, 58, Color.white, FontStyle.Normal, 40f, 300f, 700f);
            var b = new GameObject("Buttons", typeof(RectTransform));
            b.transform.SetParent(go.transform, false);
            _buttons = (RectTransform)b.transform;
            SpeechPanel.Place(_buttons, 40f, 1010f, CanvasW - 80f, 400f);
            Show("", "", "");
        }

        /// <summary>Set the screen: header (who), status (big line), messages (body).</summary>
        public void Show(string header, string status, string messages)
        {
            _header.text = header;
            _status.text = status;
            _messages.text = messages;
        }

        public void SetStatus(string status) { _status.text = status; }

        public void AddMessage(string from, string text)
        {
            _header.text = from;
            _messages.text = (_messages.text.Length > 0 ? _messages.text + "\n\n" : "") + text;
            if (MessageClip != null) _audio.PlayOneShot(MessageClip, 0.9f);
            StartCoroutine(Buzz(0.4f));
            Haptics(0.4f, 0.2f);
            Debug.Log($"{Tag} message from {from}: \"{text}\"");
        }

        /// <summary>A button on the screen; returns when pressed. Style "ticket" draws a boarding pass.</summary>
        public Choosable AddButton(string label, string style, Action pressed)
        {
            var img = Child<Image>(label, _buttons);
            var rt = (RectTransform)img.transform;
            bool ticket = style == "ticket";
            float h = ticket ? 300f : 150f;
            SpeechPanel.Place(rt, 0f, _live.Count * 170f, CanvasW - 80f, h);
            var c = img.gameObject.AddComponent<Choosable>();
            c.Highlight = img;
            c.Normal = ticket ? new Color(0.95f, 0.93f, 0.86f, 1f) : new Color(0.15f, 0.45f, 0.95f, 1f);
            c.Hover = ticket ? new Color(1f, 1f, 0.8f, 1f) : new Color(0.35f, 0.65f, 1f, 1f);
            img.color = c.Normal;
            c.Chosen = () =>
            {
                Debug.Log($"{Tag} pressed '{label}'");
                foreach (var x in _live) if (x != null) x.Interactable = false;
                pressed?.Invoke();
            };
            var box = img.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(CanvasW - 80f, h, 60f);
            box.center = new Vector3((CanvasW - 80f) * 0.5f, -h * 0.5f, 0f);
            box.isTrigger = true;
            var t = Label("Text", img.transform, ticket ? 44 : 64, ticket ? new Color(0.1f, 0.1f, 0.15f) : Color.white, FontStyle.Bold, 20f, 20f, h - 40f);
            t.alignment = ticket ? TextAnchor.UpperLeft : TextAnchor.MiddleCenter;
            t.text = label;
            SpeechPanel.Place((RectTransform)t.transform, 20f, 20f, CanvasW - 120f, h - 40f);
            _live.Add(c);
            return c;
        }

        public void ClearButtons()
        {
            foreach (var c in _live) if (c != null) Destroy(c.gameObject);
            _live.Clear();
        }

        public void Ring(bool on)
        {
            if (on && _ringing == null) _ringing = StartCoroutine(RingLoop());
            if (!on && _ringing != null) { StopCoroutine(_ringing); _ringing = null; _audio.Stop(); if (_model != null) _model.localPosition = Vector3.zero; }
        }

        IEnumerator RingLoop()
        {
            while (true)
            {
                if (RingClip != null) _audio.PlayOneShot(RingClip, 1f);
                Haptics(0.3f, 0.4f);
                yield return Buzz(1.0f);
                yield return new WaitForSeconds(1.4f);
            }
        }

        IEnumerator Buzz(float seconds)
        {
            if (_model == null) yield break;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                _model.localPosition = new Vector3(Mathf.Sin(t * 180f) * 0.0015f, 0f, Mathf.Cos(t * 150f) * 0.0015f);
                yield return null;
            }
            _model.localPosition = Vector3.zero;
        }

        void Haptics(float amp, float seconds)
        {
            if (Held) Combat.Haptics.Pulse(HeldBy, amp, seconds);
        }

        void Update()
        {
            var grab = GrabInput.Instance;
            if (grab != null && XRRig.XRActive)
            {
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
                Poke(grab);
            }
        }

        /// <summary>Fingertip or controller touching a screen button presses it.</summary>
        void Poke(GrabInput grab)
        {
            if (_live.Count == 0 || Time.time < _pokeCooldown) return;
            for (int i = 0; i < 2; i++)
            {
                var h = (Hand)i;
                if (Held && h == HeldBy) continue;   // the holding hand cannot poke its own phone
                int n = Physics.OverlapSphereNonAlloc(grab.Fingertip(h), 0.012f, _poke, ~0, QueryTriggerInteraction.Collide);
                for (int k = 0; k < n; k++)
                {
                    var c = _poke[k].GetComponent<Choosable>();
                    if (c != null && _live.Contains(c) && c.Interactable)
                    {
                        _pokeCooldown = Time.time + 0.5f;
                        c.Choose();
                        return;
                    }
                }
            }
        }

        void ToggleEditorHold()
        {
            if (XRRig.XRActive) return;
            var cam = Camera.main;
            if (cam == null) return;
            _editorHeld = true;
            Hold(cam.transform, Hand.Left, false);
        }

        void Hold(Transform anchor, Hand hand, bool xr)
        {
            Held = true;
            HeldBy = hand;
            transform.SetParent(anchor, false);
            if (xr)
            {
                PlayerHands.PlaceFlat(hand, transform, HalfWidth, new Vector3(0f, 0.02f, 0.06f), new Vector3(-45f, 0f, 0f));   // screen toward the face
            }
            else
            {
                transform.localPosition = new Vector3(-0.1f, -0.08f, 0.3f);
                transform.localRotation = Quaternion.Euler(-75f, 0f, 0f);   // screen toward the camera
            }
            PlayerHands.HoldFlat(hand, transform, HalfWidth);
            Ring(false);
            if (_pickCollider != null) _pickCollider.enabled = false;   // so the screen buttons can be clicked
            Debug.Log($"{Tag} picked up ({hand}{(xr ? "" : ", Editor")})");
            PickedUp?.Invoke();
        }

        void PutDown()
        {
            Held = false;
            _editorHeld = false;
            PlayerHands.LetGo(HeldBy, transform);
            transform.SetParent(_space, false);
            transform.localPosition = _restPos;
            transform.localRotation = _restRot;
            if (_pickCollider != null) _pickCollider.enabled = !XRRig.XRActive;
            Debug.Log($"{Tag} put down");
        }

        static T Child<T>(string name, Transform parent) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.AddComponent<T>();
        }

        static Text Label(string name, Transform parent, int size, Color colour, FontStyle style, float x, float y, float h)
        {
            var t = Child<Text>(name, parent);
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size;
            t.fontStyle = style;
            t.color = colour;
            t.alignment = TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            SpeechPanel.Place((RectTransform)t.transform, x, y, CanvasW - 2f * x, h);
            return t;
        }
    }
}

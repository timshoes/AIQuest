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
    ///
    /// It speaks by itself at five moments only (<see cref="Moment"/>). Between them it is a tool: LIGHT,
    /// PHOTOS and the ticket, on a row at the bottom of the screen.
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

        class Tool { public string Name; public Choosable Button; public Image Back; public Text Label; public Color Colour; public bool Glow; }
        readonly List<Tool> _tools = new List<Tool>();
        readonly List<(Texture picture, string caption)> _photos = new List<(Texture, string)>();
        RectTransform _overlay;
        RawImage _overlayPicture;
        Image _overlayBack;
        Text _overlayText, _stamp;
        int _photoShown = -1;
        bool _ticketShown;
        string _ticket;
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
            BuildOverlay(go.transform);
            Show("", "", "");
        }

        /// <summary>Photos and the ticket cover the messages, not the tools below them.</summary>
        void BuildOverlay(Transform screen)
        {
            _overlayBack = Child<Image>("Overlay", screen);
            _overlay = (RectTransform)_overlayBack.transform;
            SpeechPanel.Place(_overlay, 20f, 150f, CanvasW - 40f, 1150f);
            _overlayPicture = Child<RawImage>("Picture", _overlay);
            _overlayPicture.raycastTarget = false;
            SpeechPanel.Place((RectTransform)_overlayPicture.transform, 0f, 60f, CanvasW - 40f, CanvasW - 40f + 220f);
            _overlayText = Label("Text", _overlay, 50, Color.white, FontStyle.Bold, 20f, 60f, 200f);
            _stamp = Label("Stamp", _overlay, 92, new Color(0.75f, 0.08f, 0.08f, 0.9f), FontStyle.Bold, 20f, 760f, 160f);
            _stamp.alignment = TextAnchor.MiddleCenter;
            var st = (RectTransform)_stamp.transform;
            st.pivot = new Vector2(0.5f, 0.5f);
            st.anchoredPosition = new Vector2((CanvasW - 40f) * 0.5f, -840f);
            st.localRotation = Quaternion.Euler(0f, 0f, 14f);
            _overlay.gameObject.SetActive(false);
        }

        /// <summary>Set the screen: header (who), status (big line), messages (body).</summary>
        public void Show(string header, string status, string messages)
        {
            HideOverlay();
            _header.text = header;
            _status.text = status;
            _messages.text = messages;
        }

        public void SetStatus(string status) { _status.text = status; }

        // ------------------------------------------------------------------ the five moments

        public const int Moments = 5;

        /// <summary>The last of the five moments the phone has reached (0 = none yet).</summary>
        public int LastMoment { get; private set; }

        /// <summary>
        /// The phone lights up by itself. There are five of these in the whole story, each once; anything
        /// more is a bug. <paramref name="text"/> may be null (a call, or a button).
        /// </summary>
        public void Moment(int n, string from, string text = null)
        {
            if (n > Moments || n <= LastMoment) Debug.LogError($"{Tag} unprompted message outside the five moments (asked for {n}, already at {LastMoment}): \"{text}\"");
            LastMoment = Mathf.Max(LastMoment, n);
            Debug.Log($"{Tag} moment {n}/{Moments}");
            HideOverlay();
            if (!string.IsNullOrEmpty(text)) Message(from, text);
        }

        /// <summary>More words within the moment that is already open.</summary>
        public void Continue(string from, string text)
        {
            if (LastMoment == 0) Debug.LogError($"{Tag} unprompted message before the first moment: \"{text}\"");
            Message(from, text);
        }

        /// <summary>What the player answered, shown on the screen. No sound.</summary>
        public void Echo(string text) { _messages.text = (_messages.text.Length > 0 ? _messages.text + "\n\n" : "") + text; }

        void Message(string from, string text)
        {
            _header.text = from;
            _messages.text = (_messages.text.Length > 0 ? _messages.text + "\n\n" : "") + text;
            if (MessageClip != null) _audio.PlayOneShot(MessageClip, 0.9f);
            StartCoroutine(Buzz(0.4f));
            Haptics(0.4f, 0.2f);
            Debug.Log($"{Tag} message from {from}: \"{text}\"");
        }

        // ------------------------------------------------------------------ the tools

        public bool LightOn { get; private set; }
        /// <summary>The player opened the ticket again after it was accepted.</summary>
        public event Action TicketOpened;

        /// <summary>The LIGHT button. The story moves the light itself with the phone.</summary>
        public void AddLight(bool on)
        {
            if (Find("LIGHT") == null) AddTool("LIGHT", ToggleLight);
            LightOn = on;
            Paint(Find("LIGHT"));
        }

        void ToggleLight()
        {
            LightOn = !LightOn;
            var t = Find("LIGHT");
            t.Glow = false;
            Paint(t);
            Debug.Log($"{Tag} light {(LightOn ? "on" : "off")}");
        }

        /// <summary>The LIGHT button glows until it is first pressed.</summary>
        public void GlowLight() { var t = Find("LIGHT"); if (t != null && !LightOn) t.Glow = true; }

        /// <summary>A picture the player took. <paramref name="picture"/> may be null (caption only).</summary>
        public void AddPhoto(Texture picture, string caption)
        {
            if (Find("PHOTOS") == null) AddTool("PHOTOS", NextPhoto);
            _photos.Add((picture, caption));
            Debug.Log($"{Tag} photo {_photos.Count}: {caption}");
        }

        void NextPhoto()
        {
            _ticketShown = false;
            _photoShown = _photoShown + 1 < _photos.Count ? _photoShown + 1 : -1;
            if (_photoShown < 0) { HideOverlay(); return; }
            var (picture, caption) = _photos[_photoShown];
            Overlay(new Color(0.02f, 0.02f, 0.03f), $"{_photoShown + 1} / {_photos.Count}   {caption}", new Color(0.8f, 0.82f, 0.88f), picture, 980f);
        }

        /// <summary>The accepted ticket stamps itself and stays on the phone as a tool.</summary>
        public void KeepTicket(string text, AudioClip stamp)
        {
            _ticket = text;
            if (Find("TICKET") == null) AddTool("TICKET", ToggleTicket);
            ShowTicket();
            StartCoroutine(StampDown(stamp));
        }

        void ToggleTicket()
        {
            if (_ticketShown) { HideOverlay(); return; }
            ShowTicket();
            TicketOpened?.Invoke();
        }

        void ShowTicket()
        {
            _photoShown = -1;
            Overlay(new Color(0.95f, 0.93f, 0.86f), _ticket, new Color(0.1f, 0.1f, 0.15f), null, 60f);
            _ticketShown = true;
            _stamp.text = "BOARDED";
        }

        IEnumerator StampDown(AudioClip clip)
        {
            _stamp.text = "";
            yield return new WaitForSeconds(0.8f);
            _stamp.text = "BOARDED";
            for (float t = 0f; t < 0.12f; t += Time.deltaTime)
            {
                _stamp.transform.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, t / 0.12f);
                yield return null;
            }
            _stamp.transform.localScale = Vector3.one;
            if (clip != null) _audio.PlayOneShot(clip, 1f);
            Haptics(0.6f, 0.08f);
            Debug.Log($"{Tag} the ticket stamps itself");
        }

        void Overlay(Color back, string text, Color ink, Texture picture, float textY)
        {
            _overlay.gameObject.SetActive(true);
            _buttons.gameObject.SetActive(false);   // nothing under a photo can be pressed
            _overlayBack.color = back;
            _overlayPicture.enabled = picture != null;
            _overlayPicture.texture = picture;
            _overlayText.text = text;
            _overlayText.color = ink;
            SpeechPanel.Place((RectTransform)_overlayText.transform, 40f, picture != null || textY < 100f ? textY : 420f, CanvasW - 80f, 200f);
            _stamp.text = "";
        }

        public void HideOverlay()
        {
            _photoShown = -1;
            _ticketShown = false;
            if (_overlay != null) _overlay.gameObject.SetActive(false);
            if (_buttons != null) _buttons.gameObject.SetActive(true);
        }

        Tool Find(string name) => _tools.Find(t => t.Name == name);

        void AddTool(string name, Action pressed)
        {
            const float w = 190f, h = 110f;
            var img = Child<Image>(name, _header.transform.parent);
            SpeechPanel.Place((RectTransform)img.transform, 40f + _tools.Count * (w + 15f), 1320f, w, h);
            var c = img.gameObject.AddComponent<Choosable>();
            var box = img.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(w, h, 60f);
            box.center = new Vector3(w * 0.5f, -h * 0.5f, 0f);
            box.isTrigger = true;
            var t = Label("Text", img.transform, 38, Color.white, FontStyle.Bold, 0f, 0f, h);
            SpeechPanel.Place((RectTransform)t.transform, 0f, 0f, w, h);
            t.alignment = TextAnchor.MiddleCenter;
            t.text = name;
            var tool = new Tool { Name = name, Button = c, Back = img, Label = t };
            c.Highlight = img;
            c.Chosen = pressed;
            _tools.Add(tool);
            Paint(tool);
        }

        void Paint(Tool t)
        {
            bool lit = t.Name == "LIGHT" && LightOn;
            t.Button.Normal = lit ? new Color(1f, 0.95f, 0.75f, 1f) : new Color(0.16f, 0.17f, 0.22f, 1f);
            t.Button.Hover = lit ? Color.white : new Color(0.32f, 0.35f, 0.45f, 1f);
            t.Back.color = t.Button.Normal;
            t.Label.color = lit ? new Color(0.1f, 0.1f, 0.1f) : Color.white;
        }

        void GlowTools()
        {
            foreach (var t in _tools)
                if (t.Glow) t.Back.color = Color.Lerp(t.Button.Normal, new Color(1f, 0.85f, 0.45f, 1f), 0.5f + 0.5f * Mathf.Sin(Time.time * 3f));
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
            GlowTools();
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
            if (_live.Count + _tools.Count == 0 || Time.time < _pokeCooldown) return;
            for (int i = 0; i < 2; i++)
            {
                var h = (Hand)i;
                if (Held && h == HeldBy) continue;   // the holding hand cannot poke its own phone
                int n = Physics.OverlapSphereNonAlloc(grab.Fingertip(h), 0.012f, _poke, ~0, QueryTriggerInteraction.Collide);
                for (int k = 0; k < n; k++)
                {
                    var c = _poke[k].GetComponent<Choosable>();
                    if (c != null && c.Interactable && (_live.Contains(c) || _tools.Exists(t => t.Button == c)))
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

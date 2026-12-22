using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// A world-space panel for one speaker: name, line (typed out), and up to four answer buttons the
    /// player picks with the pointer, a click, or keys 1-4. Built in code so it needs no prefab.
    /// Until voice arrives (STT/TTS vendors are still open) this is how the Director talks.
    /// </summary>
    public class SpeechPanel : MonoBehaviour
    {
        public const float Width = 900f;
        public float CharsPerSecond = 45f;
        public Color Background = new Color(0.08f, 0.05f, 0.13f, 0.9f);
        public Color NameColour = new Color(0.78f, 0.6f, 1f);

        Text _name, _body;
        readonly List<Choosable> _buttons = new List<Choosable>();
        RectTransform _rect;
        Coroutine _typing;
        Action<int> _onAnswer;
        bool _built;
        int _turn;   // goes up with every line and every Hide, so an interrupted line can't add its buttons later

        public bool IsTyping => _typing != null;

        void Build()
        {
            if (_built) return;
            _built = true;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            _rect = (RectTransform)transform;
            _rect.pivot = new Vector2(0.5f, 1f);   // anchored at the top edge, grows downward
            _rect.sizeDelta = new Vector2(Width, 300f);
            _rect.localScale = Vector3.one * 0.001f;

            var bg = Child<Image>("Background", transform);
            bg.color = Background;
            Stretch((RectTransform)bg.transform, 0f);

            _name = Child<Text>("Speaker", transform);
            Style(_name, 26, NameColour, FontStyle.Bold);
            Place((RectTransform)_name.transform, 30f, 20f, Width - 60f, 36f);

            _body = Child<Text>("Line", transform);
            Style(_body, 34, Color.white, FontStyle.Normal);
            Place((RectTransform)_body.transform, 30f, 62f, Width - 60f, 200f);
        }

        /// <summary>Show a line. Returns after it has finished typing out.</summary>
        public IEnumerator Say(string speaker, string line)
        {
            Build();
            gameObject.SetActive(true);
            ClearButtons();
            _name.text = speaker;
            Resize(0);
            if (_typing != null) StopCoroutine(_typing);
            int turn = ++_turn;
            _typing = StartCoroutine(Type(line));
            while (_typing != null && turn == _turn) yield return null;
        }

        /// <summary>Show a line with answer buttons; <paramref name="onAnswer"/> gets the picked index.</summary>
        public IEnumerator Ask(string speaker, string line, IList<string> options, Action<int> onAnswer)
        {
            int turn = _turn + 1;
            yield return Say(speaker, line);
            if (turn != _turn) yield break;   // hidden, or someone else spoke, before the line was out
            _onAnswer = onAnswer;
            for (int i = 0; i < options.Count && i < 4; i++) AddButton(i, options[i]);
            Resize(_buttons.Count);
            ChoicePointer.NumberPressed += OnNumber;
        }

        public void Hide()
        {
            ClearButtons();
            _turn++;
            if (_typing != null) { StopCoroutine(_typing); _typing = null; }
            gameObject.SetActive(false);
        }

        void OnNumber(int i)
        {
            if (i < _buttons.Count) _buttons[i].Choose();
        }

        void Answer(int i)
        {
            var cb = _onAnswer;
            _onAnswer = null;
            ChoicePointer.NumberPressed -= OnNumber;
            foreach (var b in _buttons) b.Interactable = false;
            Debug.Log($"[SpeechPanel] answer {i + 1}");
            cb?.Invoke(i);
        }

        void AddButton(int i, string label)
        {
            var img = Child<Image>($"Option {i + 1}", transform);
            var rt = (RectTransform)img.transform;
            Place(rt, 30f, 280f + i * 84f, Width - 60f, 70f);
            var c = img.gameObject.AddComponent<Choosable>();
            c.Highlight = img;
            img.color = c.Normal;
            int index = i;
            c.Chosen = () => Answer(index);
            var box = img.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(Width - 60f, 70f, 20f);
            box.center = new Vector3((Width - 60f) * 0.5f, -35f, 0f);   // the rect's pivot is its top-left corner
            box.isTrigger = true;
            var t = Child<Text>("Label", img.transform);
            Style(t, 30, Color.white, FontStyle.Normal);
            t.alignment = TextAnchor.MiddleLeft;
            t.text = $"  {i + 1}.  {label}";
            Stretch((RectTransform)t.transform, 8f);
            _buttons.Add(c);
        }

        void ClearButtons()
        {
            ChoicePointer.NumberPressed -= OnNumber;
            _onAnswer = null;
            foreach (var b in _buttons) if (b != null) Destroy(b.gameObject);
            _buttons.Clear();
        }

        void Resize(int buttons)
        {
            float h = buttons == 0 ? 280f : 290f + buttons * 84f;
            _rect.sizeDelta = new Vector2(Width, h);
        }

        IEnumerator Type(string line)
        {
            line = line ?? "";
            _body.text = "";
            float shown = 0f;
            while (shown < line.Length)
            {
                shown += CharsPerSecond * Time.deltaTime;
                _body.text = line.Substring(0, Mathf.Min(line.Length, Mathf.FloorToInt(shown)));
                yield return null;
            }
            _body.text = line;
            _typing = null;
        }

        void OnDestroy() { ChoicePointer.NumberPressed -= OnNumber; }

        // ---- small UI helpers (top-left anchored layout in canvas units)

        static T Child<T>(string name, Transform parent) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.AddComponent<T>();
        }

        static void Style(Text t, int size, Color colour, FontStyle style)
        {
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size;
            t.fontStyle = style;
            t.color = colour;
            t.alignment = TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
        }

        public static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static void Stretch(RectTransform rt, float pad)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad);
            rt.offsetMax = new Vector2(-pad, -pad);
        }
    }
}

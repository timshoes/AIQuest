using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// The mission briefing as a readable surface: fitted to the player's TV (style "screen"), or as a
    /// paper sheet floating over the dossier on the table (style "paper"). Built in code; lines reveal
    /// one at a time and a stamp lands when the player accepts.
    /// </summary>
    public class BriefingBoard : MonoBehaviour
    {
        const float DesignWidth = 1300f, DesignHeight = 760f;

        Text _header, _title, _agent, _objective, _body, _threat, _stamp;
        Image _bg;
        CanvasGroup _group;

        public static BriefingBoard Create(Transform parent, string style, float widthMetres)
        {
            var go = new GameObject("Briefing Board", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var board = go.AddComponent<BriefingBoard>();
            board.Build(style == "screen", widthMetres);
            return board;
        }

        void Build(bool screen, float widthMetres)
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(DesignWidth, DesignHeight);
            rt.localScale = Vector3.one * (widthMetres / DesignWidth);

            Color ink = screen ? new Color(0.85f, 0.95f, 1f) : new Color(0.12f, 0.1f, 0.08f);
            Color red = new Color(0.85f, 0.12f, 0.1f);
            _bg = Child<Image>("Background");
            _bg.color = screen ? new Color(0.02f, 0.05f, 0.1f, 0.97f) : new Color(0.93f, 0.87f, 0.7f, 1f);
            SpeechPanel.Stretch((RectTransform)_bg.transform, 0f);

            _header = Line("Header", 26, red, FontStyle.Bold, 60, 36, 40);
            _header.text = "CLASSIFIED  //  EYES ONLY";
            _title = Line("Title", 64, ink, FontStyle.Bold, 60, 80, 80);
            _agent = Line("Agent", 30, screen ? new Color(0.6f, 0.8f, 1f) : new Color(0.35f, 0.3f, 0.25f), FontStyle.Normal, 60, 165, 40);
            _objective = Line("Objective", 34, ink, FontStyle.Italic, 60, 220, 100);
            _body = Line("Lines", 32, ink, FontStyle.Normal, 60, 330, 300);
            _threat = Line("Threat", 30, red, FontStyle.Bold, 60, 650, 60);
            _stamp = Line("Stamp", 96, new Color(0.1f, 0.6f, 0.25f, 0.9f), FontStyle.Bold, 520, 470, 140);
            SpeechPanel.Place((RectTransform)_stamp.transform, 380f, 470f, 880f, 140f);
            _stamp.transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
            _stamp.text = "";
        }

        /// <summary>Fade in and reveal the briefing; returns when every line is shown.</summary>
        public IEnumerator Show(MissionBriefing b, float secondsPerLine)
        {
            _title.text = b.mission_title;
            _agent.text = string.IsNullOrEmpty(b.codename) ? "" : $"AGENT: {b.codename.ToUpperInvariant()}";
            _objective.text = b.objective;
            _body.text = "";
            _threat.text = "";
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                _group.alpha = Mathf.Clamp01(t / 0.8f) * (Random.value > 0.15f ? 1f : 0.4f);   // a little flicker
                yield return null;
            }
            _group.alpha = 1f;
            yield return new WaitForSeconds(secondsPerLine * 0.6f);
            foreach (var line in b.lines)
            {
                _body.text += (_body.text.Length > 0 ? "\n\n" : "") + "\u2014 " + line;
                yield return new WaitForSeconds(secondsPerLine);
            }
        }

        public void ShowThreat(string threat) { _threat.text = threat; }

        public void Stamp(string text) { _stamp.text = text; }

        Text Line(string name, int size, Color colour, FontStyle style, float x, float y, float h)
        {
            var t = Child<Text>(name);
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size;
            t.fontStyle = style;
            t.color = colour;
            t.alignment = TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            SpeechPanel.Place((RectTransform)t.transform, x, y, DesignWidth - 2 * x, h);
            return t;
        }

        T Child<T>(string name) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            return go.AddComponent<T>();
        }
    }
}

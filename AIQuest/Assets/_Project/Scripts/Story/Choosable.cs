using System;
using UnityEngine;
using UnityEngine.UI;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// Anything the player can point at and pick with the trigger (or click in the Editor): an answer
    /// button, the mission's Accept button, the hidden weapon. Needs a collider on the same object.
    /// </summary>
    public class Choosable : MonoBehaviour
    {
        public Action Chosen;
        public bool Interactable = true;
        public Image Highlight;            // optional: buttons tint on hover
        public Color Normal = new Color(0.22f, 0.12f, 0.34f, 0.95f);
        public Color Hover = new Color(0.55f, 0.3f, 0.85f, 1f);
        public Transform PulseOnHover;     // optional: props grow slightly on hover

        Vector3 _baseScale;
        bool _hover, _scaleCaptured;

        public void SetHover(bool on)
        {
            if (_hover == on) return;
            _hover = on;
            if (PulseOnHover != null && !_scaleCaptured) { _baseScale = PulseOnHover.localScale; _scaleCaptured = true; }
            if (Highlight != null) Highlight.color = on ? Hover : Normal;
            if (PulseOnHover != null) PulseOnHover.localScale = on ? _baseScale * 1.15f : _baseScale;
        }

        public void Choose()
        {
            if (!Interactable) return;
            Chosen?.Invoke();
        }
    }
}

using System.Collections;
using UnityEngine;

namespace Ri.AIQuest.Combat
{
    /// <summary>
    /// What happens to the player's eyes and ears: a red vignette when hit, one white flash for the
    /// blast, and muffled hearing with ear ringing after it (volume-limited). Lives on the camera.
    /// </summary>
    public class ScreenFx : MonoBehaviour
    {
        public static ScreenFx Instance { get; private set; }

        public Renderer FlashQuad;          // Ri/ScreenFlash, child of the camera
        [Range(0f, 1f)] public float RingingVolume = 0.35f;

        MaterialPropertyBlock _block;
        AudioLowPassFilter _lowPass;
        AudioSource _ringing;
        Coroutine _flash, _deaf;
        static readonly int ColourId = Shader.PropertyToID("_BaseColor");
        static readonly int StrengthId = Shader.PropertyToID("_Strength");
        static readonly int EdgeId = Shader.PropertyToID("_Edge");

        void Awake()
        {
            Instance = this;
            _block = new MaterialPropertyBlock();
            if (FlashQuad != null) { Set(Color.clear, 1f, 0f); FlashQuad.enabled = false; }
        }

        public void Hurt() => Flash(new Color(0.75f, 0f, 0f, 1f), 1f, 0.8f, 0.5f);

        public void BlastFlash() => Flash(new Color(1f, 0.95f, 0.85f, 1f), 0f, 0.85f, 0.7f);

        public void Flash(Color colour, float edge, float strength, float seconds)
        {
            if (FlashQuad == null) return;
            if (_flash != null) StopCoroutine(_flash);
            _flash = StartCoroutine(DoFlash(colour, edge, strength, seconds));
        }

        IEnumerator DoFlash(Color colour, float edge, float strength, float seconds)
        {
            FlashQuad.enabled = true;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                Set(colour, edge, strength * (1f - t / seconds));
                yield return null;
            }
            Set(colour, edge, 0f);
            FlashQuad.enabled = false;
            _flash = null;
        }

        /// <summary>Fade the whole view to black (to = 1) or back (to = 0). Wait on it.</summary>
        public IEnumerator Fade(float from, float to, float seconds)
        {
            if (FlashQuad == null) yield break;
            if (_flash != null) { StopCoroutine(_flash); _flash = null; }
            FlashQuad.enabled = true;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                Set(Color.black, 0f, Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }
            Set(Color.black, 0f, to);
            FlashQuad.enabled = to > 0.001f;
        }

        /// <summary>Knocked down: grey and dull, then sight and hearing come back over <paramref name="seconds"/>. No sound of its own.</summary>
        public void Daze(float seconds)
        {
            Flash(new Color(0.42f, 0.42f, 0.44f, 1f), 0f, 0.85f, seconds);
            Muffle(seconds);
        }

        void Set(Color c, float edge, float strength)
        {
            FlashQuad.GetPropertyBlock(_block);
            _block.SetColor(ColourId, c);
            _block.SetFloat(EdgeId, edge);
            _block.SetFloat(StrengthId, strength);
            FlashQuad.SetPropertyBlock(_block);
        }

        /// <summary>Muffle every sound and ring the ears, then recover over <paramref name="seconds"/>.</summary>
        public void Deafen(AudioClip ringing, float seconds)
        {
            if (_ringing == null)
            {
                _ringing = gameObject.AddComponent<AudioSource>();
                _ringing.playOnAwake = false;
                _ringing.spatialBlend = 0f;
                _ringing.bypassListenerEffects = true;   // the ringing itself is not muffled
            }
            _ringing.clip = ringing;
            _ringing.volume = RingingVolume;
            _ringing.Play();
            Muffle(seconds);
        }

        /// <summary>0 = normal hearing, 1 = the near world hushed. Sources with bypassListenerEffects stay clear. Set it every frame while it changes.</summary>
        public void Hush(float level)
        {
            if (_deaf != null) return;
            if (_lowPass == null) _lowPass = gameObject.AddComponent<AudioLowPassFilter>();
            _lowPass.cutoffFrequency = Mathf.Lerp(22000f, 600f, Mathf.Sqrt(Mathf.Clamp01(level)));
            _lowPass.enabled = level > 0.01f;
        }

        void Muffle(float seconds)
        {
            if (_lowPass == null) _lowPass = gameObject.AddComponent<AudioLowPassFilter>();
            if (_deaf != null) StopCoroutine(_deaf);
            _deaf = StartCoroutine(Recover(seconds));
        }

        IEnumerator Recover(float seconds)
        {
            _lowPass.enabled = true;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float u = t / seconds;
                _lowPass.cutoffFrequency = Mathf.Lerp(450f, 22000f, u * u);
                yield return null;
            }
            _lowPass.cutoffFrequency = 22000f;
            _lowPass.enabled = false;
            _deaf = null;
        }
    }
}

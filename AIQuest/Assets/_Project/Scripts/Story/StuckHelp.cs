using System;
using System.Collections.Generic;
using Ri.AIQuest.Core;
using UnityEngine;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// When the player is stuck, the world helps, never a message: after a while the next useful thing
    /// makes a small sound, and later does so again with a light on it. Looking at or touching anything
    /// new starts the wait again. Never text, never an arrow, never the answer.
    /// </summary>
    public class StuckHelp : MonoBehaviour
    {
        const string Tag = "[Stuck]";
        const float LookAngle = 9f, LookSeconds = 0.5f, TouchDistance = 0.12f, RepeatSeconds = 50f, GlowSeconds = 5f;

        /// <summary>How many times it has helped (sound or light) in this run.</summary>
        public static int Given { get; private set; }

        class Thing { public Transform T; public float Looked; }

        Func<(Transform at, AudioClip sound)> _next;
        readonly List<Thing> _new = new List<Thing>();
        float _wait;
        int _step;
        AudioSource _audio;
        Light _light;
        float _glow;

        public static StuckHelp On(Component owner)
        {
            var h = owner.GetComponent<StuckHelp>();
            return h != null ? h : owner.gameObject.AddComponent<StuckHelp>();
        }

        /// <summary>Start waiting. <paramref name="next"/> is asked at the time for the next useful thing; a null place means nothing yet.</summary>
        public void Watch(Func<(Transform at, AudioClip sound)> next) { _next = next; Progress(); }

        public void Stop() { _next = null; _new.Clear(); _glow = 0f; if (_light != null) _light.intensity = 0f; }

        /// <summary>Something the player may look at or touch for the first time.</summary>
        public void Notice(Transform thing) { if (thing != null) _new.Add(new Thing { T = thing }); }

        public void Progress() { _wait = 0f; _step = 0; }

        void Update()
        {
            if (_light != null && _glow > 0f)
            {
                _glow -= Time.deltaTime;
                _light.intensity = 1.6f * Mathf.Clamp01(Mathf.Min(_glow, GlowSeconds - _glow) / 1.2f);
            }
            if (_next == null) return;
            LookAround();
            _wait += Time.deltaTime;
            var times = FreerStory.Current.stuck;
            float due = _step == 0 ? times.sound_seconds : times.light_seconds + (_step - 1) * RepeatSeconds;
            if (_wait < due) return;
            var (at, sound) = _next();
            if (at == null) { Progress(); return; }
            Help(at, sound, _step > 0);
            _step++;
        }

        void Help(Transform at, AudioClip sound, bool light)
        {
            Given++;
            Debug.Log($"{Tag} {at.name} makes a small sound{(light ? ", with a light on it" : "")} ({_wait:F0} s without progress)");
            if (_audio == null)
            {
                var go = new GameObject("Stuck Help");
                go.transform.SetParent(transform, false);
                _audio = go.AddComponent<AudioSource>();
                _audio.playOnAwake = false;
                _audio.spatialBlend = 1f;
                _audio.rolloffMode = AudioRolloffMode.Linear;
                _audio.minDistance = 1f;
                _audio.maxDistance = 14f;
                _light = go.AddComponent<Light>();
                _light.type = LightType.Point;
                _light.range = 1.6f;
                _light.color = new Color(1f, 0.86f, 0.62f);
                _light.shadows = LightShadows.None;
                _light.intensity = 0f;
            }
            var cam = Camera.main;
            Vector3 toEyes = cam != null ? (cam.transform.position - at.position).normalized : Vector3.up;
            _audio.transform.position = at.position + toEyes * 0.35f;   // in front of it, so the light falls on the side the player sees
            if (sound != null) _audio.PlayOneShot(sound, 0.7f);
            if (light) _glow = GlowSeconds;
        }

        void LookAround()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var grab = GrabInput.Instance;
            for (int i = _new.Count - 1; i >= 0; i--)
            {
                var n = _new[i];
                if (n.T == null) { _new.RemoveAt(i); continue; }
                Vector3 to = n.T.position - cam.transform.position;
                n.Looked = to.magnitude < 6f && Vector3.Angle(cam.transform.forward, to) < LookAngle ? n.Looked + Time.deltaTime : 0f;
                bool touched = false;
                if (grab != null && XRRig.XRActive)
                    for (int h = 0; h < 2; h++) touched |= Vector3.Distance(grab.Fingertip((Hand)h), n.T.position) < TouchDistance;
                if (n.Looked < LookSeconds && !touched) continue;
                Debug.Log($"{Tag} noticed {n.T.name}");
                _new.RemoveAt(i);
                Progress();
            }
        }

#if UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => Given = 0;
#endif
    }
}

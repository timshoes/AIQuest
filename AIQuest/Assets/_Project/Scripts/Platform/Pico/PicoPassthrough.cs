using System.Collections;
using Ri.AIQuest.Core;
using UnityEngine;
#if ENABLE_PICO_OPENXR_SDK && !UNITY_EDITOR
using ByteDance.PICO.OpenXR;
#endif

namespace Ri.AIQuest.Platform.Pico
{
    /// <summary>
    /// Turns on PICO video see-through and clears the camera to transparent black so the real room
    /// shows behind our content. In the Editor (no XR runtime) it clears to a dark grey instead, and
    /// the simulated room is drawn by the debug view. Adapted from Disc Golf's PassthroughBackdrop,
    /// which proved this call in PICO Emulator 6.3.
    /// </summary>
    public class PicoPassthrough : MonoBehaviour
    {
        const string Tag = "[Passthrough]";
        public Camera TargetCamera;
        public Color EditorBackground = new Color(0.12f, 0.12f, 0.14f, 1f);

        public bool Active { get; private set; }
        public string Status { get; private set; } = "starting";

        IEnumerator Start()
        {
            if (TargetCamera == null) TargetCamera = Camera.main;
            // Give the XR runtime a few frames to start its session before asking for passthrough.
            for (int i = 0; i < 30; i++) yield return null;
            Apply();
        }

        public void Apply()
        {
            Active = TryEnable(out string why);
            TargetCamera.clearFlags = CameraClearFlags.SolidColor;
            TargetCamera.backgroundColor = Active ? new Color(0f, 0f, 0f, 0f) : EditorBackground;
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            Status = (Active ? "ON: " : "off: ") + why;
            Debug.Log($"{Tag} {Status}");
        }

        bool TryEnable(out string why)
        {
            if (!XRRig.XRActive) { why = "no XR runtime (Editor or desktop)"; return false; }
#if ENABLE_PICO_OPENXR_SDK && !UNITY_EDITOR
            bool extension = PassthroughFeature.isExtensionEnable;
            bool supported = false;
            try { supported = PassthroughFeature.IsPassthroughSupported(); }
            catch (System.Exception e) { why = "IsPassthroughSupported threw " + e.GetType().Name; return false; }
            if (!extension || !supported)
            {
                why = $"PICO runtime reports passthrough unavailable (extension {extension}, supported {supported})";
                return false;
            }
            PassthroughFeature.EnableVideoSeeThrough = true;
            why = $"PICO video see-through enabled on '{SystemInfo.deviceModel}'";
            return true;
#else
            // Quest passthrough needs Meta's OpenXR package and AR Foundation (Spike C).
            why = "no passthrough provider for this platform yet";
            return false;
#endif
        }
    }
}

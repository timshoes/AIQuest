using UnityEngine;
using UnityEngine.InputSystem;

namespace Ri.AIQuest.Core
{
    /// <summary>
    /// When no XR runtime is running (Editor play mode without a headset), stand the camera at eye
    /// height: hold the right mouse button to look around, WASD to walk, Q/E to crouch and rise.
    /// Does nothing on a headset or in the emulator. (Adapted from the Disc Golf project.)
    /// </summary>
    public class DesktopRig : MonoBehaviour
    {
        public float EyeHeight = 1.6f;
        public float LookSpeed = 0.15f;
        public float WalkSpeed = 1.5f;
        public Vector3 StartPosition = new Vector3(0f, 0f, -1.2f);

        float _yaw, _pitch;
        bool _placed;

        void Update()
        {
            if (XRRig.XRActive) { _placed = false; return; }
            if (!_placed)
            {
                transform.localPosition = StartPosition + Vector3.up * EyeHeight;
                _yaw = transform.eulerAngles.y;
                _pitch = 10f;
                _placed = true;
            }
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 d = mouse.delta.ReadValue() * LookSpeed;
                _yaw += d.x;
                _pitch = Mathf.Clamp(_pitch - d.y, -80f, 80f);
            }
            transform.localRotation = Quaternion.Euler(_pitch, _yaw, 0f);

            var kb = Keyboard.current;
            if (kb == null) return;
            Vector3 move = Vector3.zero;
            if (kb.wKey.isPressed) move += Vector3.forward;
            if (kb.sKey.isPressed) move += Vector3.back;
            if (kb.aKey.isPressed) move += Vector3.left;
            if (kb.dKey.isPressed) move += Vector3.right;
            Vector3 flat = Quaternion.Euler(0f, _yaw, 0f) * move;
            Vector3 p = transform.localPosition + flat * (WalkSpeed * Time.deltaTime);
            if (kb.qKey.isPressed) p.y -= WalkSpeed * Time.deltaTime;
            if (kb.eKey.isPressed) p.y += WalkSpeed * Time.deltaTime;
            p.y = Mathf.Clamp(p.y, 0.5f, 2.2f);
            transform.localPosition = p;
        }
    }
}

using Ri.AIQuest.Core;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;

namespace Ri.AIQuest.Combat
{
    /// <summary>Controller rumble through the Input System (no vendor SDK). Does nothing without controllers.</summary>
    public static class Haptics
    {
        public static void Pulse(Hand hand, float amplitude, float seconds)
        {
            var device = InputSystem.GetDevice<XRControllerWithRumble>(hand == Hand.Left ? CommonUsages.LeftHand : CommonUsages.RightHand);
            device?.SendImpulse(amplitude, seconds);
        }
    }
}

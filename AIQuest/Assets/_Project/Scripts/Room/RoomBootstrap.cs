using System;
using Ri.AIQuest.Core;
using Ri.AIQuest.Platform.Pico;
using Ri.AIQuest.Platform.Sim;
using UnityEngine;

namespace Ri.AIQuest.Room
{
    /// <summary>
    /// Picks the room provider for a scene: PICO scene data on a build, the simulated living room in
    /// the Editor, and the simulated room as a fallback when PICO gives nothing within the timeout.
    /// Systems subscribe to <see cref="ProviderChosen"/> and bind before the provider begins, so no
    /// room event is missed. (Same rules as the Week 0 Room Probe.)
    /// </summary>
    public class RoomBootstrap : MonoBehaviour
    {
        const string Tag = "[RoomBootstrap]";

        public PicoRoomProvider Pico;
        public SimRoomProvider Sim;
        public RoomOccluder Occluder;
        [Tooltip("Room roles and stand-ins. Bound first, so the stand-ins are in the room before anything else looks.")]
        public RoomPlan Plan;
        [Tooltip("Seconds to wait for PICO room data before falling back to the simulated room.")]
        public float PicoTimeout = 20f;

        public IRoomProvider Active { get; private set; }
        /// <summary>Raised once per provider (twice if PICO times out and the Sim room takes over).</summary>
        public event Action<IRoomProvider> ProviderChosen;

        float _startedAt;
        bool _fellBack;

        void Start()
        {
            _startedAt = Time.time;
            Debug.Log($"{Tag} start: XR {(XRRig.XRActive ? "running" : "not running")}, loader {XRRig.ActiveLoaderName}, emulator {XRRig.IsEmulator}");
            if (!XRRig.XRActive && Occluder != null) Occluder.SetShowMesh(true);   // no passthrough in the Editor
            Use(PicoRoomProvider.Available ? (IRoomProvider)Pico : Sim);
        }

        void Use(IRoomProvider provider)
        {
            Active = provider;
            Debug.Log($"{Tag} using provider: {provider.Name}");
            if (Plan != null) Plan.Bind(provider);
            if (Occluder != null) Occluder.Bind(provider);
            ProviderChosen?.Invoke(provider);
            provider.Begin();
        }

        void Update()
        {
            if (_fellBack || Active != (IRoomProvider)Pico || Pico.Room != null) return;
            if (Time.time - _startedAt < PicoTimeout) return;
            _fellBack = true;
            Debug.LogWarning($"{Tag} no PICO room data after {PicoTimeout:F0} s ({Pico.Status}): falling back to the SIMULATED room");
            Use(Sim);
        }
    }
}

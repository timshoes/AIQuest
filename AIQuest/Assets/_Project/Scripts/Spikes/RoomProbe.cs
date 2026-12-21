using System.IO;
using System.Linq;
using System.Text;
using Ri.AIQuest.Core;
using Ri.AIQuest.Platform.Pico;
using Ri.AIQuest.Platform.Sim;
using Ri.AIQuest.Room;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ri.AIQuest.Spikes
{
    /// <summary>
    /// Week 0 Room Probe (Spikes A, B and E). Picks the room provider (PICO on a build, simulated in
    /// the Editor, simulated as a fallback if PICO gives nothing), wires it to the occluder, the debug
    /// view and the two Spike E demos, shows a status panel, logs a [RoomProbe] summary every 5 s and
    /// writes room_probe.json to the app's data folder once the room has loaded.
    ///
    /// Controls: A / right primary button or key 1 = room boxes on/off;
    ///           B / right secondary button or key 2 = room mesh visible/invisible;
    ///           left X or key 3 = panel on/off; left Y or key 4 = open/close the wall window;
    ///           right trigger or key 5 = ask the Director through the relay (Spike D).
    /// </summary>
    public class RoomProbe : MonoBehaviour
    {
        const string Tag = "[RoomProbe]";

        public PicoRoomProvider Pico;
        public SimRoomProvider Sim;
        public RoomOccluder Occluder;
        public RoomDebugView DebugView;
        public CoverWalkerSpike CoverWalker;
        public FurnitureOverlaySpike Overlay;
        public WallWindowSpike WallWindow;
        public RelayPingSpike Relay;
        public PicoPassthrough Passthrough;
        public Text PanelText;
        public GameObject Panel;
        [Tooltip("Seconds to wait for PICO room data before falling back to the simulated room.")]
        public float PicoTimeout = 20f;

        IRoomProvider _active;
        float _startedAt, _nextLog, _nextPanel;
        bool _reportWritten, _fellBack;
        InputAction _toggleBoxes, _toggleMesh, _togglePanel, _toggleWindow, _pingRelay;

        void Awake()
        {
            _toggleBoxes = new InputAction("ToggleBoxes", InputActionType.Button);
            _toggleBoxes.AddBinding("<XRController>{RightHand}/primaryButton");
            _toggleBoxes.AddBinding("<Keyboard>/1");
            _toggleMesh = new InputAction("ToggleMesh", InputActionType.Button);
            _toggleMesh.AddBinding("<XRController>{RightHand}/secondaryButton");
            _toggleMesh.AddBinding("<Keyboard>/2");
            _togglePanel = new InputAction("TogglePanel", InputActionType.Button);
            _togglePanel.AddBinding("<XRController>{LeftHand}/primaryButton");
            _togglePanel.AddBinding("<Keyboard>/3");
            _toggleWindow = new InputAction("ToggleWindow", InputActionType.Button);
            _toggleWindow.AddBinding("<XRController>{LeftHand}/secondaryButton");
            _toggleWindow.AddBinding("<Keyboard>/4");
            _pingRelay = new InputAction("PingRelay", InputActionType.Button);
            _pingRelay.AddBinding("<XRController>{RightHand}/triggerPressed");
            _pingRelay.AddBinding("<Keyboard>/5");
        }

        void OnEnable() { _toggleBoxes.Enable(); _toggleMesh.Enable(); _togglePanel.Enable(); _toggleWindow.Enable(); _pingRelay.Enable(); }
        void OnDisable() { _toggleBoxes.Disable(); _toggleMesh.Disable(); _togglePanel.Disable(); _toggleWindow.Disable(); _pingRelay.Disable(); }

        void Start()
        {
            _startedAt = Time.time;
            Debug.Log($"{Tag} start: XR {(XRRig.XRActive ? "running" : "not running")}, loader {XRRig.ActiveLoaderName}, device '{SystemInfo.deviceModel}', emulator {XRRig.IsEmulator}");
            // In the Editor there is no passthrough, so show the simulated room's mesh in grey.
            if (!XRRig.XRActive) Occluder.SetShowMesh(true);
            Use(PicoRoomProvider.Available ? (IRoomProvider)Pico : Sim);
        }

        void Use(IRoomProvider provider)
        {
            _active = provider;
            Debug.Log($"{Tag} using provider: {provider.Name}");
            // Bind before Begin so no mesh block or room event is missed.
            Occluder.Bind(provider);
            DebugView.Bind(provider);
            CoverWalker.Bind(provider);
            Overlay.Bind(provider);
            if (WallWindow != null) WallWindow.Bind(provider);
            if (Relay != null) Relay.Bind(provider);
            provider.Begin();
        }

        void Update()
        {
            if (!_fellBack && _active == (IRoomProvider)Pico && Pico.Room == null && Time.time - _startedAt > PicoTimeout)
            {
                _fellBack = true;
                Debug.LogWarning($"{Tag} no PICO room data after {PicoTimeout:F0} s ({Pico.Status}): falling back to the SIMULATED room");
                Use(Sim);
            }

            if (_toggleBoxes.WasPressedThisFrame()) DebugView.SetVisible(!DebugView.Visible);
            if (_toggleMesh.WasPressedThisFrame()) Occluder.SetShowMesh(!Occluder.ShowMesh);
            if (_togglePanel.WasPressedThisFrame() && Panel != null) Panel.SetActive(!Panel.activeSelf);
            if (_toggleWindow.WasPressedThisFrame() && WallWindow != null) WallWindow.Toggle();
            if (_pingRelay.WasPressedThisFrame() && Relay != null) Relay.Ping();

            if (!_reportWritten && _active?.Room != null && Time.time - _startedAt > 8f) WriteReport();
            if (Time.time >= _nextLog) { _nextLog = Time.time + 5f; Debug.Log($"{Tag} {StatusLine()}"); }
            if (Time.time >= _nextPanel && PanelText != null) { _nextPanel = Time.time + 0.5f; PanelText.text = PanelBody(); }
        }

        string StatusLine() =>
            $"provider {_active?.Name}: {_active?.Status} | occluder {Occluder.Mode}, {Occluder.MeshBlocks} blocks | passthrough {Passthrough?.Status}";

        string PanelBody()
        {
            var sb = new StringBuilder();
            sb.AppendLine("<b>AIQuest · Room Probe (week 0)</b>");
            sb.AppendLine($"XR: {(XRRig.XRActive ? "running" : "not running")} · {XRRig.ActiveLoaderName} · {(XRRig.IsEmulator ? "PICO Emulator" : SystemInfo.deviceModel)}");
            sb.AppendLine($"Passthrough: {Passthrough?.Status}");
            sb.AppendLine($"Room source: {_active?.Name}{(_active != null && _active.IsSimulated ? " [SIMULATED]" : "")}");
            sb.AppendLine($"Status: {_active?.Status}");
            var room = _active?.Room;
            if (room != null)
            {
                sb.AppendLine("Labels: " + string.Join(", ", room.CountByLabel().Select(kv => $"{kv.Key} {kv.Value}")));
                sb.AppendLine($"Doors found: {(room.WithLabel("DOOR").Any() ? "YES" : "no")}   Walls: {room.WithLabel("WALL").Count()}");
            }
            sb.AppendLine($"Occluder: {Occluder.Mode} ({Occluder.MeshBlocks} mesh blocks), mesh {(Occluder.ShowMesh ? "VISIBLE" : "hidden")}");
            sb.AppendLine($"Capsule: {CoverWalker.Status}");
            sb.AppendLine($"Table: {Overlay.Status}");
            sb.AppendLine($"Wall window: {(WallWindow != null ? WallWindow.Status : "not in scene")}");
            if (Relay != null)
            {
                sb.AppendLine($"Relay: {Relay.Status}");
                if (!string.IsNullOrEmpty(Relay.LastLine)) sb.AppendLine($"<i>Director: \"{Relay.LastLine}\"</i>");
            }
            sb.AppendLine(_reportWritten ? "Report: room_probe.json written" : "Report: waiting");
            sb.AppendLine();
            sb.AppendLine("A / 1: room boxes · B / 2: show mesh · X / 3: panel · Y / 4: wall window · trigger / 5: ask the Director");
            return sb.ToString();
        }

        void WriteReport()
        {
            _reportWritten = true;
            var room = _active.Room;
            string path = Path.Combine(Application.persistentDataPath, "room_probe.json");
            try
            {
                File.WriteAllText(path, JsonUtility.ToJson(room, true));
                Debug.Log($"{Tag} wrote {path}: {room.Summary()}");
            }
            catch (System.Exception e) { Debug.LogWarning($"{Tag} could not write {path}: {e.Message}"); }
        }
    }
}

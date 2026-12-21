using System;
using System.Linq;
using Ri.AIQuest.Net;
using Ri.AIQuest.Room;
using UnityEngine;

namespace Ri.AIQuest.Spikes
{
    /// <summary>
    /// Spike D: app → relay → Claude → text in the headset. Sends the room's labels to /api/hello once
    /// the room has loaded (and again on key 5 / right trigger via RoomProbe), shows the Director's
    /// line and the round-trip time. On failure it shows a canned line, as every network call must.
    /// </summary>
    public class RelayPingSpike : MonoBehaviour
    {
        const string Tag = "[Spike:Relay]";
        const string CannedLine = "Agent. Line's bad, but I can see you. Stay put; we'll talk soon.";

        public string PlayerName = "agent";
        public string Status { get; private set; } = "waiting for room";
        public string LastLine { get; private set; } = "";

        RelayConfig _config;
        IRoomProvider _provider;
        bool _busy, _sentFirst;

        [Serializable] class HelloRequest { public string player; public string[] room; }
        [Serializable] class HelloReply { public string say; public string model; public float ms; public string stop_reason; public string error; }

        void Awake() { _config = RelayConfig.Load(); }

        public void Bind(IRoomProvider provider)
        {
            if (_provider != null) _provider.RoomChanged -= OnRoom;
            _provider = provider;
            _provider.RoomChanged += OnRoom;
            if (_provider.Room != null) OnRoom(_provider.Room);
        }

        void OnDestroy()
        {
            if (_provider != null) _provider.RoomChanged -= OnRoom;
        }

        void OnRoom(RoomModel room)
        {
            if (_sentFirst) return;
            _sentFirst = true;
            Ping();
        }

        public void Ping()
        {
            if (_busy) return;
            if (_config == null || !_config.IsSet)
            {
                Status = "relay URL not set (Resources/RelayConfig)";
                LastLine = CannedLine + " [canned]";
                Debug.LogWarning($"{Tag} {Status}");
                return;
            }
            _busy = true;
            Status = "asking the Director...";
            var labels = _provider?.Room?.entities.Select(e => e.label).Distinct().OrderBy(l => l).ToArray() ?? new string[0];
            string json = JsonUtility.ToJson(new HelloRequest { player = PlayerName, room = labels });
            StartCoroutine(RelayClient.Post(_config, "/api/hello", json, OnReply));
        }

        void OnReply(RelayResult r)
        {
            _busy = false;
            HelloReply reply = null;
            if (r.Ok) { try { reply = JsonUtility.FromJson<HelloReply>(r.Body); } catch (Exception e) { Debug.LogWarning($"{Tag} bad JSON: {e.Message}"); } }
            if (reply != null && !string.IsNullOrWhiteSpace(reply.say))
            {
                LastLine = reply.say;
                Status = $"round trip {r.Ms:F0} ms (relay+Claude {reply.ms:F0} ms, {reply.model})";
            }
            else
            {
                LastLine = CannedLine + " [canned]";
                Status = $"failed after {r.Ms:F0} ms: {(reply?.error ?? r.Error)}";
            }
            Debug.Log($"{Tag} {Status} | \"{LastLine}\"");
        }
    }
}

using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Ri.AIQuest.Net
{
    /// <summary>Result of one relay call. Status 0 means no HTTP response (timeout, no network).</summary>
    public struct RelayResult
    {
        public bool Ok;
        public long Status;
        public string Body;
        public string Error;
        public float Ms;
    }

    /// <summary>
    /// Posts JSON to the relay with a timeout and logs every call ([Relay] tag: path, duration,
    /// status, characters). Callers own the fallback when Ok is false.
    /// </summary>
    public static class RelayClient
    {
        public static IEnumerator Post(RelayConfig config, string path, string json, Action<RelayResult> done, float timeoutSeconds = 0f)
        {
            if (config == null || !config.IsSet)
            {
                var r0 = new RelayResult { Ok = false, Error = "relay URL not set (Resources/RelayConfig)" };
                Debug.LogWarning($"[Relay] {path}: {r0.Error}");
                done?.Invoke(r0);
                yield break;
            }

            string url = config.BaseUrl.TrimEnd('/') + path;
            var started = Time.realtimeSinceStartup;
            using (var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json ?? "{}"));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(config.AppToken)) req.SetRequestHeader("X-AIQuest-Token", config.AppToken);
                req.timeout = Mathf.CeilToInt(timeoutSeconds > 0f ? timeoutSeconds : config.TimeoutSeconds);
                yield return req.SendWebRequest();

                var r = new RelayResult
                {
                    Status = req.responseCode,
                    Body = req.downloadHandler?.text,
                    Ms = (Time.realtimeSinceStartup - started) * 1000f,
                };
                r.Ok = req.result == UnityWebRequest.Result.Success && r.Status >= 200 && r.Status < 300;
                if (!r.Ok) r.Error = string.IsNullOrEmpty(req.error) ? $"HTTP {r.Status}" : req.error;
                Debug.Log($"[Relay] POST {path} -> {(r.Ok ? "ok" : "FAILED")} {r.Status} in {r.Ms:F0} ms, sent {json?.Length ?? 0} chars, got {r.Body?.Length ?? 0} chars{(r.Ok ? "" : " (" + r.Error + ")")}");
                done?.Invoke(r);
            }
        }
    }
}

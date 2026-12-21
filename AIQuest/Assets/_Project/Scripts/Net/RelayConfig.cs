using UnityEngine;

namespace Ri.AIQuest.Net
{
    /// <summary>
    /// Where the relay lives. One asset at Assets/_Project/Resources/RelayConfig.asset, created by
    /// AIQuest > Setup All. Holds no API keys: those stay in the relay's environment. The app token
    /// only keeps casual callers out; it ships inside the APK, so it is not a secret.
    /// </summary>
    [CreateAssetMenu(menuName = "AIQuest/Relay Config", fileName = "RelayConfig")]
    public class RelayConfig : ScriptableObject
    {
        [Tooltip("Base URL of the relay site, e.g. https://aiquest-relay.netlify.app (no trailing slash).")]
        public string BaseUrl = "";
        [Tooltip("Must match RELAY_APP_TOKEN in the relay's environment variables.")]
        public string AppToken = "";
        public float TimeoutSeconds = 15f;

        public bool IsSet => !string.IsNullOrWhiteSpace(BaseUrl);

        public static RelayConfig Load() => Resources.Load<RelayConfig>("RelayConfig");
    }
}

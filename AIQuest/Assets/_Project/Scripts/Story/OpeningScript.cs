using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Ri.AIQuest.Story
{
    [Serializable]
    public class OpeningQuestion
    {
        public string id;
        public string ask;
        public string[] options;
    }

    /// <summary>The mission briefing: written by the Director through the relay, or the canned one.</summary>
    [Serializable]
    public class MissionBriefing
    {
        public string codename;
        public string mission_title;
        public string objective;
        public string[] lines;
        public string threat;
        public string accept_prompt;

        /// <summary>True when every field the game shows is present (the game never trusts the LLM blindly).</summary>
        public bool IsValid =>
            !string.IsNullOrWhiteSpace(mission_title) && !string.IsNullOrWhiteSpace(objective) &&
            lines != null && lines.Length > 0 && !string.IsNullOrWhiteSpace(accept_prompt);
    }

    /// <summary>
    /// Everything the opening says, as data: StreamingAssets/story/opening_spy.json. Strings, not enums,
    /// so writers (and later the Director) can change it without code. Also the canned fallback when
    /// the relay is down.
    /// </summary>
    [Serializable]
    public class OpeningScript
    {
        public string theme = "spy";
        public string director_name = "The Director";
        public string[] greeting = { "Agent. We need to talk." };
        public OpeningQuestion[] questions = new OpeningQuestion[0];
        public string fetching_line = "One moment.";
        public string briefing_on_screen = "Your briefing is on the screen.";
        public string briefing_on_table = "Your briefing is on the table.";
        public MissionBriefing briefing = new MissionBriefing();
        public string[] accept_options = { "Accept the mission", "Tell me more first" };
        public string accepted_line = "Good.";
        public string warning_line = "You're not alone. Find a weapon.";
        public string armed_line = "Good. Wait for my signal.";
        public string fallback_line = "Line's bad, agent.";

        public static IEnumerator Load(string fileName, Action<OpeningScript> done)
        {
            string path = Path.Combine(Application.streamingAssetsPath, "story", fileName);
            string json = null;
            if (path.Contains("://") || path.Contains("jar:"))
            {
                // On Android, StreamingAssets live inside the APK and must be read with a web request.
                using (var req = UnityWebRequest.Get(path))
                {
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success) json = req.downloadHandler.text;
                }
            }
            else if (File.Exists(path)) json = File.ReadAllText(path);

            OpeningScript script = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { script = JsonUtility.FromJson<OpeningScript>(json); }
                catch (Exception e) { Debug.LogError($"[Opening] {fileName} is not valid JSON: {e.Message}"); }
            }
            if (script == null)
            {
                Debug.LogError($"[Opening] could not load StreamingAssets/story/{fileName}: using built-in lines");
                script = new OpeningScript();
            }
            Debug.Log($"[Opening] script loaded: {script.greeting.Length} greeting lines, {script.questions.Length} questions");
            done(script);
        }
    }
}

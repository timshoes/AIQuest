using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Ri.AIQuest.Story
{
    // The freer story as data: StreamingAssets/story/freer_story.json (build sheet: docs/design/freer-story.md).
    // The defaults below are the sheet's own values, so the story still plays if the file is missing.

    [Serializable] public class StuckTimes { public float sound_seconds = 60f; public float light_seconds = 110f; }
    [Serializable] public class TicketData { public int issued_days_before = 3; }

    [Serializable] public class TenthManReplies { public string lie = "You were in my house."; public string downstairs = "What's downstairs?"; public string sent = "Who sent you?"; }
    [Serializable]
    public class TenthManAnswers
    {
        public string lie = "Yes. The order was loud, not dead. I don't do that to people in their own homes.";
        public string downstairs = "A safe. It opens, and nothing happens. The night shift says it knocks back.";
        public string sent = "A voice. No name. It knew when you'd be home.";
    }

    [Serializable]
    public class TenthManData
    {
        public int wave = 3;
        public float leave_seconds = 12f;
        public float min_distance = 2.5f;
        public string order_card = "Go in loud.\nThe owner must be able to travel.";
        public int order_card_strokes = 10;                   // on its back, the last one circled
        public string plan_note = "Owner will be home.";   // same hand, on the plan in the basement
        public string opens = "I've never seen you before.";
        public float silence_seconds = 8f;
        public TenthManReplies replies = new TenthManReplies();
        public TenthManAnswers answers = new TenthManAnswers();
    }

    [Serializable] public class CourierReplies { public string who = "Who sent it?"; public string leave = "Leave it."; }
    [Serializable] public class CourierAnswers { public string who = "Paid in advance. Three days ago."; }

    [Serializable]
    public class CourierData
    {
        public string opens = "Envelope for 2507.";
        public float silence_seconds = 10f;
        public CourierReplies replies = new CourierReplies();
        public CourierAnswers answers = new CourierAnswers();
    }

    [Serializable]
    public class SafeRoutes
    {
        public float listen_seconds_per_number = 0.4f;
        public float knock_gap = 0.4f;
        public float knock_pause = 1.5f;
        public int wrong_codes_before_guard = 3;
    }

    [Serializable]
    public class SpaiAsks
    {
        public string question = "Now one for you. Who do you think sent them?";
        public string[] replies = { "The crew in this house.", "Kuroda.", "The voice on my phone.", "I don't know." };
        public int right = 2;
        public string if_right = "Yes. You worked it out.";
        public string if_other = "I thought so too, once.";
    }

    [Serializable]
    public class DeedLines
    {
        public string named_director = "", called_the_lie = "", tenth_man_spared = "", safe_reason = "", safe_feel = "", safe_contact = "", watcher_seen = "", ticket_date = "";
    }

    [Serializable]
    public class DeedsData
    {
        public string[] order = { "named_director", "called_the_lie", "tenth_man_spared", "safe_route", "watcher_seen", "ticket_date" };
        public int max = 3;
        public DeedLines free = new DeedLines
        {
            named_director = "You worked out who sent them before I said it.",
            called_the_lie = "He lied to you, and you saw it.",
            tenth_man_spared = "One man didn't fire. In all that smoke, you let him go.",
            safe_reason = "A clock, a painting, a plan of your own room. You put them together.",
            safe_feel = "You opened that door by listening.",
            safe_contact = "You knocked. Nobody ever had.",
            watcher_seen = "You noticed the one who was standing still.",
            ticket_date = "You checked the date on the ticket.",
        };
        public DeedLines send = new DeedLines
        {
            named_director = "Subject knew it was us. Opened the safe anyway.",
            called_the_lie = "Subject reads people well.",
            tenth_man_spared = "Subject let one of ours go. We will find him.",
            safe_reason = "Subject solved the code unaided.",
            safe_feel = "Subject opened the safe by touch.",
            safe_contact = "Subject made it answer. Nobody else has.",
            watcher_seen = "Subject notices when watched.",
            ticket_date = "Subject checks dates. Be more careful.",
        };
    }

    [Serializable]
    public class FreerStory
    {
        const string FileName = "freer_story.json";

        public int version;
        public StuckTimes stuck = new StuckTimes();
        public TicketData ticket = new TicketData();
        public string letter_back = "It knocks back.\nDo not answer.";   // the crew's blue ink, on the back of the study letter
        public TenthManData tenth_man = new TenthManData();
        public CourierData courier = new CourierData();
        public SafeRoutes safe = new SafeRoutes();
        public SpaiAsks spai_asks = new SpaiAsks();
        public DeedsData deeds = new DeedsData();

        /// <summary>The loaded story, or the built-in values until (or unless) the file is read.</summary>
        public static FreerStory Current { get; private set; } = new FreerStory();

        public static IEnumerator Load()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "story", FileName);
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

            FreerStory read = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { read = JsonUtility.FromJson<FreerStory>(json); }
                catch (Exception e) { Debug.LogError($"[Story] {FileName} is not valid JSON: {e.Message}"); }
            }
            if (read != null) { Current = read; Debug.Log($"[Story] {FileName} v{read.version} loaded"); }
            else Debug.LogWarning($"[Story] {FileName} not read: using the built-in lines");
        }
    }
}

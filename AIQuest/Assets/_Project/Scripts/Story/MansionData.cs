using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Ri.AIQuest.Story
{
    // The mansion as data: StreamingAssets/story/mansion.json (from the design thread's build sheet,
    // docs/design/mansion.md). Rooms, pieces, clues, the code, hints and SPAI's lines can all change
    // without code. Field names match the JSON (snake_case); everything AI-facing is a string.

    [Serializable] public class MansionDial { public int min = 1; public int max = 12; public float hold_seconds = 1f; }
    [Serializable] public class MansionHints { public float first_seconds = 60f; public float second_seconds = 110f; }

    [Serializable]
    public class MansionPiece
    {
        public string kind;            // door, clock, letter, painting, safe, home_plan
        public string role;            // entrance, clear_stretch, main_surface, beside_safe
        public string fallback;        // e.g. main_surface for the plan
        public float[] size;           // width, height in metres
        public float centre_height;    // metres above the floor (0 = default for the kind)
        public string shows;           // clock time, e.g. "7:00"
        public float tilt_degrees;     // painting
        public string hides;           // what is behind the painting
        public int marks;              // red marks on the home plan

        public float Width(float fallbackWidth) => size != null && size.Length > 0 && size[0] > 0f ? size[0] : fallbackWidth;
        public float Height(float fallbackHeight) => size != null && size.Length > 1 && size[1] > 0f ? size[1] : fallbackHeight;
    }

    [Serializable] public class MansionWave { public int count; public int melee; public string[] entrances; }

    [Serializable]
    public class MansionRoom
    {
        public string id;              // front_door, study, gallery, basement
        public string view;            // none, garden_window, painting_hall, concrete_corridor
        public string light;           // headlights, moonlight, near_dark, bulb
        public MansionPiece[] pieces = new MansionPiece[0];
        public MansionWave[] guards = new MansionWave[0];
        public int max_standing = 2;
        public float fight_delay_seconds = 3f;
        public string[] clues = new string[0];
        public string letter;
        public string[] hints = new string[0];

        public MansionPiece Piece(string kind) => Array.Find(pieces ?? new MansionPiece[0], p => p.kind == kind);
    }

    [Serializable] public class SpaiQuestions { public string what = "What are you?"; public string who = "Who attacked my home?"; public string why = "Why me?"; }
    [Serializable] public class SpaiLines { public string opening = ""; public string answer_what = ""; public string answer_who = ""; public string answer_why = ""; }

    [Serializable]
    public class SpaiScript
    {
        public SpaiQuestions questions = new SpaiQuestions();
        public SpaiLines canned = new SpaiLines();
        public string truth = "";
        public string choice_prompt = "";
        public string send_button = "SEND TO DIRECTOR";
        public string farewell_free = "";
        public string farewell_send = "";
    }

    [Serializable] public class MansionText { public string from; public string text; }
    [Serializable] public class MansionEndings { public MansionText free = new MansionText(); public MansionText send = new MansionText(); }

    [Serializable]
    public class MansionData
    {
        public int version;
        public int[] code = { 7, 4, 10 };
        public MansionDial dial = new MansionDial();
        public MansionHints hints = new MansionHints();
        public MansionRoom[] rooms = new MansionRoom[0];
        public SpaiScript spai = new SpaiScript();
        public MansionEndings endings = new MansionEndings();
        public string title = "SPAI";

        public MansionRoom Room(string id) => Array.Find(rooms ?? new MansionRoom[0], r => r.id == id);

        /// <summary>Reads StreamingAssets/story/<paramref name="fileName"/>; null on failure (logged).</summary>
        public static IEnumerator Load(string fileName, Action<MansionData> done)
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

            MansionData data = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { data = JsonUtility.FromJson<MansionData>(json); }
                catch (Exception e) { Debug.LogError($"[Mansion] {fileName} is not valid JSON: {e.Message}"); }
            }
            if (data == null || data.rooms == null || data.rooms.Length == 0)
                Debug.LogError($"[Mansion] could not load StreamingAssets/story/{fileName}");
            else
                Debug.Log($"[Mansion] data v{data.version} loaded: {data.rooms.Length} rooms, code length {data.code.Length}");
            done(data);
        }
    }
}

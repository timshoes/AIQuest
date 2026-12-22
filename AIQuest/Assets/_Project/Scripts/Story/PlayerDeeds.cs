using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// What the player really did, as plain facts kept on the device: used by SPAI's ending and, for a
    /// few of them, by the live call. A deed is only set when it happened. No score.
    /// </summary>
    public static class PlayerDeeds
    {
        public static string TenthMan { get; private set; } = "";     // "spared", "shot", or "" (not met)
        public static string SafeRoute { get; private set; } = "";    // "contact", "reason", "feel"
        public static string Choice { get; private set; } = "";       // "free", "send"

        static readonly HashSet<string> _done = new HashSet<string>();

        /// <summary>True for "ticket_date", "handwriting", "watcher_seen", "called_the_lie", "named_director" once done.</summary>
        public static bool Has(string deed) => _done.Contains(deed);

        public static void Reset()
        {
            TenthMan = SafeRoute = Choice = "";
            _done.Clear();
            _hand.Clear();
        }

        public static void Set(string deed)
        {
            if (_done.Add(deed)) Debug.Log($"[Deeds] {deed}");
        }

        static readonly HashSet<string> _hand = new HashSet<string>();
        /// <summary>The same red pencil in two places: the deed is done once both have been read.</summary>
        public static void Handwriting(string where)
        {
            if (_hand.Add(where)) Debug.Log($"[Deeds] read the red pencil on {where}");
            if (_hand.Count >= 2) Set("handwriting");
        }

        public static void SetTenthMan(string how) { if (TenthMan == how) return; TenthMan = how; Debug.Log($"[Deeds] tenth_man = {how}"); }
        public static void SetSafeRoute(string how) { SafeRoute = how; Debug.Log($"[Deeds] safe_route = {how}"); }
        public static void SetChoice(string how) { Choice = how; Debug.Log($"[Deeds] choice = {how}"); }

        /// <summary>Up to <c>max</c> true lines for the ending, in the data's order.</summary>
        public static List<string> Lines(DeedsData data, bool free)
        {
            var from = free ? data.free : data.send;
            var lines = new List<string>();
            foreach (var deed in data.order)
            {
                if (lines.Count >= data.max) break;
                string line = deed switch
                {
                    "named_director" => Has(deed) ? from.named_director : null,
                    "called_the_lie" => Has(deed) ? from.called_the_lie : null,
                    "tenth_man_spared" => TenthMan == "spared" ? from.tenth_man_spared : null,
                    "safe_route" => SafeRoute == "contact" ? from.safe_contact : SafeRoute == "reason" ? from.safe_reason : SafeRoute == "feel" ? from.safe_feel : null,
                    "watcher_seen" => Has(deed) ? from.watcher_seen : null,
                    "ticket_date" => Has(deed) ? from.ticket_date : null,
                    _ => null,
                };
                if (!string.IsNullOrEmpty(line)) lines.Add(line);
            }
            return lines;
        }

#if UNITY_EDITOR
        // The Editor can keep statics between plays (domain reload off).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => Reset();
#endif
    }
}

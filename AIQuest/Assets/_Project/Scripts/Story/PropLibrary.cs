using System;
using UnityEngine;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// The swap point for real models. Each story object is looked up by a string key ("director",
    /// "dossier", "pistol", "intruder_shadow", ...). If a prefab is assigned, the game uses it;
    /// if not, it builds a grey-box placeholder from primitives. To bring in a Tripo model: import it,
    /// make a prefab, drag it into the matching slot on Assets/_Project/Config/SpyPropLibrary.asset.
    ///
    /// Prefab convention (same as the placeholders): pivot at the bottom centre (feet for people),
    /// facing +Z, real-world size in metres (1 unit = 1 m). Use Scale to correct a model exported at
    /// the wrong size and Offset to fix a pivot that is not at the bottom.
    /// </summary>
    [CreateAssetMenu(menuName = "AIQuest/Prop Library", fileName = "SpyPropLibrary")]
    public class PropLibrary : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public string Key;
            [Tooltip("Leave empty to use the grey-box placeholder.")]
            public GameObject Prefab;
            public float Scale = 1f;
            public Vector3 Offset = Vector3.zero;
            public Vector3 Rotation = Vector3.zero;
            [TextArea] public string Notes;
        }

        public Entry[] Entries = new Entry[0];

        public Entry Find(string key)
        {
            foreach (var e in Entries)
                if (e != null && string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }
    }
}

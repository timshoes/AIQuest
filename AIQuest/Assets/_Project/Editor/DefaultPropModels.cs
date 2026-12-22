using System.Linq;
using Ri.AIQuest.Story;
using UnityEditor;
using UnityEngine;

namespace Ri.AIQuest.EditorTools
{
    /// <summary>
    /// Fills empty prop slots with the models that ship in the repository. The prop library asset is
    /// created on each machine by AIQuest > Setup All and is not committed, so this runs when the Editor
    /// loads or the library changes. A slot that already has a prefab is never touched.
    /// To add a model: put its prefab in Prefabs/Props and add a line to <see cref="Defaults"/>.
    /// </summary>
    public class DefaultPropModels : AssetPostprocessor
    {
        const string LibraryPath = "Assets/_Project/Config/SpyPropLibrary.asset";

        static readonly (string key, string prefab)[] Defaults =
        {
            ("pistol", "Assets/_Project/Prefabs/Props/Pistol/Pistol.prefab"),
            ("infiltrator", "Assets/_Project/Characters/Infiltrator/Infiltrator.prefab"),
        };

        [InitializeOnLoadMethod]
        static void OnEditorLoad() => EditorApplication.delayCall += Fill;

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Contains(LibraryPath) || imported.Any(p => Defaults.Any(d => d.prefab == p)))
                EditorApplication.delayCall += Fill;
        }

        public static void Fill()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var lib = AssetDatabase.LoadAssetAtPath<PropLibrary>(LibraryPath);
            if (lib == null || lib.Entries == null) return;   // Setup All has not run yet
            bool changed = false;
            foreach (var (key, path) in Defaults)
            {
                var entry = lib.Find(key);
                if (entry == null || entry.Prefab != null) continue;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                entry.Prefab = prefab;
                changed = true;
                Debug.Log($"[Setup] prop slot '{key}' now uses {path}");
            }
            if (!changed) return;
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssetIfDirty(lib);
        }
    }
}

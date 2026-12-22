using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace Ri.AIQuest.EditorTools
{
    /// <summary>
    /// Makes sure an Android build packs exactly one OpenXR loader (libopenxr_loader.so).
    ///
    /// Unity's OpenXR package ships one (RuntimeLoaders/android/openxr_loader.aar) and the PICO SDK
    /// ships its own (Runtime/Android/LoaderForUnitySDK.aar). OpenXR's own build step is meant to keep
    /// only PICO's when "PICO XR Support" is on, but a PICO build failed in Gradle with
    /// "2 files found with path 'lib/arm64-v8a/libopenxr_loader.so'" (22 Dec), so both got through.
    /// This runs after OpenXR's and PICO's build steps (order 0 and 10000) and settles it:
    /// PICO feature on -> PICO's loader only; off (Quest build) -> Unity's loader only.
    /// </summary>
    public class RiLoaderGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => 20000;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platformGroup != BuildTargetGroup.Android) return;

            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            var picoFeature = settings == null ? null :
                settings.GetFeatures<OpenXRFeature>().FirstOrDefault(f => f.GetType().Name == "PICOFeature");
            bool pico = picoFeature != null && picoFeature.enabled;

            int unityKept = 0, picoKept = 0;
            foreach (var importer in PluginImporter.GetAllImporters())
            {
                string path = importer.assetPath.Replace('\\', '/');
                if (!importer.GetCompatibleWithPlatform(BuildTarget.Android)) continue;

                bool isUnityLoader = path.Contains("com.unity.xr.openxr/") && path.EndsWith("openxr_loader.aar");
                bool isPicoLoader = path.EndsWith("LoaderForUnitySDK.aar");
                if (!isUnityLoader && !isPicoLoader) continue;

                bool keep = isPicoLoader ? pico : !pico;
                importer.SetIncludeInBuildDelegate(_ => keep);
                if (keep && isUnityLoader) unityKept++;
                if (keep && isPicoLoader) picoKept++;
                Debug.Log($"[Build] OpenXR loader {(keep ? "INCLUDED" : "excluded")}: {path}");
            }

            Debug.Log($"[Build] PICO XR Support feature {(picoFeature == null ? "not found" : pico ? "ON" : "off")}; " +
                      $"loaders kept: PICO {picoKept}, Unity {unityKept}");
            if (unityKept + picoKept != 1)
                Debug.LogWarning("[Build] Expected exactly one OpenXR loader in the build. Check the [Build] lines above.");
        }
    }
}

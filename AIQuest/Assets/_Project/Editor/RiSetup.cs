using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ri.AIQuest.Core;
using Ri.AIQuest.Net;
using Ri.AIQuest.Platform.Pico;
using Ri.AIQuest.Platform.Sim;
using Ri.AIQuest.Room;
using Ri.AIQuest.Spikes;
using Ri.AIQuest.Story;
using Ri.AIQuest.World;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.XR.OpenXR;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Hands.OpenXR;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.CompositionLayers;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace Ri.AIQuest.EditorTools
{
    /// <summary>
    /// Repeatable project setup, scene generation and builds, so the setup is code (reviewable in the
    /// repo) rather than clicks. Adapted from the Disc Golf project's DiscGolfSetup. Every step has a
    /// menu item under AIQuest and a static method for batch mode:
    ///   Unity.exe -batchmode -quit -projectPath AIQuest -executeMethod Ri.AIQuest.EditorTools.RiSetup.SetupAll
    ///   Unity.exe -batchmode -quit -projectPath AIQuest -executeMethod Ri.AIQuest.EditorTools.RiSetup.BuildPico
    /// </summary>
    public static class RiSetup
    {
        const string Root = "Assets/_Project";
        const string MaterialsDir = Root + "/Materials";
        public const string ScenePath = Root + "/Scenes/Week0_RoomProbe.unity";
        public const string OpeningScenePath = Root + "/Scenes/Week1_SpyOpening.unity";
        /// <summary>Committed (not generated): Tim drops Tripo prefabs into its slots.</summary>
        public const string PropLibraryPath = Root + "/Config/SpyPropLibrary.asset";
        const string BuildDir = "../Builds";
        public const string PackageId = "com.ruscellaimmersive.aiquest";
        /// <summary>Printed by Setup All and every build so Tim can see which script version Unity is running.</summary>
        public const string ScriptVersion = "2026-12-22 v5 (spy opening scene)";
        const string OpenXRSettingsPath = "Assets/XR/Settings/OpenXR Package Settings.asset";

        // ------------------------------------------------------------------ menu + batch entry points

        [MenuItem("AIQuest/Setup All (project settings + scenes)")]
        public static void SetupAll()
        {
            ConfigureProject();
            BuildRoomProbeScene();
            BuildSpyOpeningScene();   // built last, so it is the scene left open: press Play
            EnsureSceneInBuild();
            Debug.Log("[Setup] SetupAll done: Spy Opening scene is open, press Play");
        }

        [MenuItem("AIQuest/Configure Project Settings")]
        public static void ConfigureProject()
        {
            PlayerSettings.companyName = "Ruscella Immersive";
            PlayerSettings.productName = "AIQuest";
            PlayerSettings.bundleVersion = "0.0.1";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, PackageId);
            PlayerSettings.Android.forceInternetPermission = true;   // relay calls from week 1
            PlayerSettings.Android.bundleVersionCode = Mathf.Max(PlayerSettings.Android.bundleVersionCode, 1);

            // PICO OpenXR project settings: declare hand tracking alongside controllers.
            var pico = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Resources/PICOProjectSetting.asset");
            if (pico != null)
            {
                var so = new SerializedObject(pico);
                SetBool(so, "isHandTracking", true);
                SetEnum(so, "handTrackingSupportType", 0); // ControllersAndHands
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pico);
            }
            else Debug.LogWarning("[Setup] Assets/Resources/PICOProjectSetting.asset not found");

            ApplyXRFeatures(XRTarget.Pico);
            EnsureSceneInBuild();
            FixOpenXRValidation(BuildTargetGroup.Android);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Setup] Project configured. RiSetup version {ScriptVersion}");
        }

        [MenuItem("AIQuest/Build/PICO APK")]
        public static void BuildPico() => Build(XRTarget.Pico, "AIQuest-pico.apk");

        [MenuItem("AIQuest/Build/Quest APK")]
        public static void BuildQuest()
        {
            try { Build(XRTarget.Quest, "AIQuest-quest.apk"); }
            finally { ApplyXRFeatures(XRTarget.Pico); AssetDatabase.SaveAssets(); } // PICO stays the default
        }

        // ------------------------------------------------------------------ XR features per target

        public enum XRTarget { Pico, Quest }

        /// <summary>
        /// One project, two OpenXR feature sets. PICO's features and Meta's features cannot both be on
        /// in the Android OpenXR settings, so the build script swaps them. Unlike Disc Golf, PICO Scene
        /// Capture and Spatial Mesh are ON: they give us the room and add the SPATIAL_DATA permission.
        /// </summary>
        public static void ApplyXRFeatures(XRTarget target)
        {
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (settings == null) { Debug.LogError("[Setup] No OpenXR settings for Android"); return; }

            bool pico = target == XRTarget.Pico;
            // PICO's features live in the same settings asset but are not always returned by
            // settings.GetFeatures(), so walk the asset's Android sub-assets directly (Disc Golf finding).
            var androidFeatures = AssetDatabase.LoadAllAssetsAtPath(OpenXRSettingsPath)
                .OfType<OpenXRFeature>().Where(f => f.name.EndsWith(" Android")).ToList();
            foreach (var f in androidFeatures)
            {
                var ns = f.GetType().Namespace ?? "";
                if (ns.StartsWith("ByteDance")) Enable(f, pico);
            }
            // Never on: PICO features we don't use and that add permissions or cost.
            foreach (var f in androidFeatures)
            {
                string n = f.GetType().Name;
                if (n == "BodyTrackingFeature" || n == "FacialSimulationFeature" || n == "LayerSecureContentFeature" || n == "PICOSpatialAnchor")
                    Enable(f, false);
            }

            // Composition Layers Support: the com.unity.xr.compositionlayers package is installed
            // (PICO passthrough depends on it), and OpenXR's build validation fails if this feature is
            // off. Turned on for every build target group so the check passes whichever one it reads.
            foreach (var f in AssetDatabase.LoadAllAssetsAtPath(OpenXRSettingsPath).OfType<OpenXRFeature>())
                if (f.GetType().Name == "OpenXRCompositionLayersFeature") Enable(f, true);

            Enable(settings.GetFeature<HandTracking>(), true);
            Enable(settings.GetFeature<HandInteractionProfile>(), true);
            Enable(settings.GetFeature<MetaHandTrackingAim>(), !pico);
            Enable(settings.GetFeature<MetaQuestFeature>(), !pico);
            Enable(settings.GetFeature<OculusTouchControllerProfile>(), !pico);
            Enable(settings.GetFeature<MetaQuestTouchPlusControllerProfile>(), !pico);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            var room = androidFeatures.Where(f => f.GetType().Name == "PICOSceneCapture" || f.GetType().Name == "PICOSpatialMesh").ToList();
            if (pico && room.Count < 2)
                Debug.LogWarning("[Setup] PICOSceneCapture / PICOSpatialMesh OpenXR features not found: room data will not reach the app");
            Debug.Log($"[Setup] OpenXR Android features for {target}: " +
                      string.Join(", ", androidFeatures.Select(f => $"{f.GetType().Name}={(f.enabled ? "ON" : "off")}")));
        }

        /// <summary>
        /// Runs OpenXR's Project Validation (the list behind "Double click to fix OpenXR Project
        /// Validation Issues"), applies every automatic fix for an error, and logs what is left.
        /// OpenXR's own checks read EditorUserBuildSettings.selectedBuildTargetGroup (the platform
        /// highlighted in Build Profiles), not the build's target, so we select Android first.
        /// </summary>
        [MenuItem("AIQuest/Fix OpenXR Validation (Android)")]
        public static void FixOpenXRValidationMenu() => FixOpenXRValidation(BuildTargetGroup.Android);

        public static void FixOpenXRValidation(BuildTargetGroup group)
        {
            if (EditorUserBuildSettings.selectedBuildTargetGroup != group)
            {
                Debug.Log($"[Setup] selected build target group {EditorUserBuildSettings.selectedBuildTargetGroup} -> {group}");
                EditorUserBuildSettings.selectedBuildTargetGroup = group;
            }
            var groupSettings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (groupSettings != null)
                foreach (var f in groupSettings.GetFeatures<OpenXRCompositionLayersFeature>()) Enable(f, true);

            List<OpenXRFeature.ValidationRule> Issues()
            {
                var list = new List<OpenXRFeature.ValidationRule>();
                OpenXRProjectValidation.GetCurrentValidationIssues(list, group);
                return list;
            }

            int fixedCount = 0;
            foreach (var rule in Issues())
            {
                if (!rule.error || !rule.fixItAutomatic || rule.fixIt == null) continue;
                try { rule.fixIt(); fixedCount++; Debug.Log($"[Setup] OpenXR validation fixed: {rule.message}"); }
                catch (System.Exception e) { Debug.LogWarning($"[Setup] OpenXR validation fix failed: {rule.message} ({e.Message})"); }
            }
            AssetDatabase.SaveAssets();

            var left = Issues();
            foreach (var rule in left)
            {
                if (rule.error) Debug.LogError($"[Setup] OpenXR validation ERROR still open: {rule.message}");
                else Debug.Log($"[Setup] OpenXR validation warning: {rule.message}");
            }
            Debug.Log($"[Setup] OpenXR validation ({group}): fixed {fixedCount}, {left.Count(r => r.error)} errors and {left.Count(r => !r.error)} warnings left");
        }

        static void Enable(OpenXRFeature f, bool on)
        {
            if (f == null || f.enabled == on) return;
            f.enabled = on;
            EditorUtility.SetDirty(f);
        }

        // ------------------------------------------------------------------ builds

        static void Build(XRTarget target, string fileName)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.selectedBuildTargetGroup = BuildTargetGroup.Android;
            if (!File.Exists(ScenePath) || !File.Exists(OpeningScenePath)) SetupAll();   // scenes are generated, not committed
            ApplyXRFeatures(target);
            EnsureSceneInBuild();
            AssetDatabase.SaveAssets();

            Directory.CreateDirectory(BuildDir);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { OpeningScenePath, ScenePath },   // the opening runs first
                locationPathName = Path.Combine(BuildDir, fileName),
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.Development,
            };
            Debug.Log($"[Setup] Building {target} with RiSetup version {ScriptVersion}");
            FixOpenXRValidation(BuildTargetGroup.Android);
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"[Setup] Build {target}: {s.result}, {s.totalSize / (1024 * 1024)} MB, {s.totalErrors} errors, {s.totalTime} -> {s.outputPath}");
            if (Application.isBatchMode && s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        static void EnsureSceneInBuild()
        {
            var ours = new[] { OpeningScenePath, ScenePath }.Where(File.Exists).ToList();
            var scenes = EditorBuildSettings.scenes.Where(s => !ours.Contains(s.path)).ToList();
            scenes.InsertRange(0, ours.Select(p => new EditorBuildSettingsScene(p, true)));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ------------------------------------------------------------------ the Room Probe scene

        [MenuItem("AIQuest/Rebuild Room Probe Scene")]
        public static void BuildRoomProbeScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var mats = CreateMaterials();

            var cam = BuildRig(mats, out var offset, out _);

            // Room root lives in tracking space, beside the camera, because PICO reports anchors there
            // [UNVERIFIED: confirm in the emulator that the boxes line up with the room].
            var roomRoot = new GameObject("Room (tracking space)").transform;
            roomRoot.SetParent(offset.transform, false);

            var occluder = new GameObject("Occluder").AddComponent<RoomOccluder>();
            occluder.transform.SetParent(roomRoot, false);
            occluder.OccluderMaterial = mats["Occluder"];
            occluder.VisibleMaterial = mats["RoomMesh"];

            var debugView = new GameObject("Room Debug View").AddComponent<RoomDebugView>();
            debugView.transform.SetParent(roomRoot, false);
            debugView.BoxMaterial = mats["DebugBox"];

            var walker = new GameObject("Spike E · Cover Walker").AddComponent<CoverWalkerSpike>();
            walker.transform.SetParent(roomRoot, false);
            var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            capsule.name = "Stand-in Character";
            Object.DestroyImmediate(capsule.GetComponent<Collider>());
            capsule.transform.SetParent(roomRoot, false);
            capsule.GetComponent<MeshRenderer>().sharedMaterial = mats["Character"];
            var visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visor.name = "Visor (shows facing)";
            Object.DestroyImmediate(visor.GetComponent<Collider>());
            visor.transform.SetParent(capsule.transform, false);
            visor.transform.localPosition = new Vector3(0f, 0.7f, 0.42f);
            visor.transform.localScale = new Vector3(0.7f, 0.12f, 0.2f);
            visor.GetComponent<MeshRenderer>().sharedMaterial = mats["Visor"];
            walker.Body = capsule.transform;

            var overlay = new GameObject("Spike E · Table Overlay").AddComponent<FurnitureOverlaySpike>();
            overlay.transform.SetParent(roomRoot, false);
            overlay.OverlayMaterial = mats["Overlay"];

            var revealer = new GameObject("Wall Revealer").AddComponent<WallRevealer>();
            revealer.transform.SetParent(roomRoot, false);
            revealer.WindowMaterial = mats["Window"];
            revealer.FrameMaterial = mats["WindowFrame"];
            var windowSpike = new GameObject("Spike E · Wall Window").AddComponent<WallWindowSpike>();
            windowSpike.transform.SetParent(roomRoot, false);
            windowSpike.Revealer = revealer;

            // Providers, passthrough and the probe itself
            var probeGo = new GameObject("Room Probe");
            var picoProvider = probeGo.AddComponent<PicoRoomProvider>();
            var simProvider = probeGo.AddComponent<SimRoomProvider>();
            var passthrough = probeGo.AddComponent<PicoPassthrough>();
            passthrough.TargetCamera = cam;
            var probe = probeGo.AddComponent<RoomProbe>();
            probe.Pico = picoProvider;
            probe.Sim = simProvider;
            probe.Occluder = occluder;
            probe.DebugView = debugView;
            probe.CoverWalker = walker;
            probe.Overlay = overlay;
            probe.WallWindow = windowSpike;
            probe.Relay = probeGo.AddComponent<RelayPingSpike>();
            EnsureRelayConfig();
            probe.Passthrough = passthrough;
            BuildPanel(probe, offset.transform, new Vector3(-0.9f, 1.4f, 1.1f));

            EditorSceneManager.SaveScene(scene, ScenePath);
            EnsureSceneInBuild();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Room Probe scene saved to " + ScenePath);
        }

        /// <summary>Light, ambient and the XR rig (same layout as Disc Golf, proven in PICO Emulator 6.3).</summary>
        static Camera BuildRig(Dictionary<string, Material> mats, out GameObject offset, out Transform rightHand)
        {
            // Light (for the capsule; passthrough is unlit video)
            var sun = new GameObject("Key Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.None;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
            RenderSettings.skybox = null;

            // XR rig (same layout as Disc Golf, proven in PICO Emulator 6.3)
            var originGo = new GameObject("XR Origin");
            offset = new GameObject("Camera Offset");
            offset.transform.SetParent(originGo.transform, false);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(offset.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            camGo.AddComponent<AudioListener>();
            var hmd = camGo.AddComponent<TrackedPoseDriver>();
            hmd.positionInput = Prop("<XRHMD>/centerEyePosition", "Vector3");
            hmd.rotationInput = Prop("<XRHMD>/centerEyeRotation", "Quaternion");
            hmd.trackingStateInput = Prop("<XRHMD>/trackingState", "Integer");
            camGo.AddComponent<DesktopRig>();
            var origin = originGo.AddComponent<XROrigin>();
            origin.Origin = originGo;
            origin.CameraFloorOffsetObject = offset;
            origin.Camera = cam;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            origin.CameraYOffset = 1.6f;
            var rig = originGo.AddComponent<XRRig>();
            rig.Origin = origin;
            rig.Head = cam;
            AddControllerMarker(offset.transform, "Left Controller", "{LeftHand}", mats["Marker"]);
            rightHand = AddControllerMarker(offset.transform, "Right Controller", "{RightHand}", mats["Marker"]);
            return cam;
        }

        static InputActionProperty Prop(string binding, string controlType) =>
            new InputActionProperty(new InputAction(binding: binding, expectedControlType: controlType));

        static Transform AddControllerMarker(Transform parent, string name, string hand, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tpd = go.AddComponent<TrackedPoseDriver>();
            tpd.positionInput = Prop($"<XRController>{hand}/devicePosition", "Vector3");
            tpd.rotationInput = Prop($"<XRController>{hand}/deviceRotation", "Quaternion");
            tpd.trackingStateInput = Prop($"<XRController>{hand}/trackingState", "Integer");
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = "Marker";
            Object.DestroyImmediate(marker.GetComponent<Collider>());
            marker.transform.SetParent(go.transform, false);
            marker.transform.localScale = new Vector3(0.03f, 0.03f, 0.08f);
            var r = marker.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        static void BuildPanel(RoomProbe probe, Transform parent, Vector3 localPos)
        {
            var canvasGo = new GameObject("Probe Panel", typeof(RectTransform));
            canvasGo.transform.SetParent(parent, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)canvasGo.transform;
            rt.sizeDelta = new Vector2(1000f, 640f);
            rt.localScale = Vector3.one * 0.001f;
            rt.localPosition = localPos;
            rt.localRotation = Quaternion.Euler(0f, -35f, 0f);
            canvasGo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;

            var bg = new GameObject("Background", typeof(RectTransform)).AddComponent<Image>();
            bg.transform.SetParent(canvasGo.transform, false);
            bg.color = new Color(0.12f, 0.06f, 0.2f, 0.85f);   // Ri purple, dark
            Stretch((RectTransform)bg.transform, 0f);

            var text = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
            text.transform.SetParent(canvasGo.transform, false);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 24;
            text.color = Color.white;
            text.supportRichText = true;
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.text = "AIQuest Room Probe starting...";
            Stretch((RectTransform)text.transform, 24f);

            probe.Panel = canvasGo;
            probe.PanelText = text;
        }

        static void Stretch(RectTransform rt, float pad)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad);
            rt.offsetMax = new Vector2(-pad, -pad);
        }

        // ------------------------------------------------------------------ the Spy Opening scene

        /// <summary>
        /// Week 1: the spy opening (Director, questions, briefing on the TV or table, accept, shadow at
        /// the window, footsteps, find the weapon). Same rig, room and occluder as the Room Probe.
        /// </summary>
        [MenuItem("AIQuest/Rebuild Spy Opening Scene")]
        public static void BuildSpyOpeningScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OpeningScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var mats = CreateMaterials();
            var cam = BuildRig(mats, out var offset, out var rightHand);

            var roomRoot = new GameObject("Room (tracking space)").transform;
            roomRoot.SetParent(offset.transform, false);
            var occluder = new GameObject("Occluder").AddComponent<RoomOccluder>();
            occluder.transform.SetParent(roomRoot, false);
            occluder.OccluderMaterial = mats["Occluder"];
            occluder.VisibleMaterial = mats["RoomMesh"];

            var roomGo = new GameObject("Room Data");
            var boot = roomGo.AddComponent<RoomBootstrap>();
            boot.Pico = roomGo.AddComponent<PicoRoomProvider>();
            boot.Sim = roomGo.AddComponent<SimRoomProvider>();
            boot.Occluder = occluder;
            var passthrough = roomGo.AddComponent<PicoPassthrough>();
            passthrough.TargetCamera = cam;

            var propsGo = new GameObject("Props");
            var props = propsGo.AddComponent<Placeholders>();
            props.Library = EnsurePropLibrary();
            props.Suit = mats["Suit"];
            props.Skin = mats["Skin"];
            props.Dark = mats["Dark"];
            props.Paper = mats["Paper"];
            props.Accent = mats["Accent"];
            props.Shadow = mats["Shadow"];
            props.Glint = mats["Glint"];

            var pointer = new GameObject("Choice Pointer").AddComponent<ChoicePointer>();
            pointer.Hand = rightHand;
            var line = pointer.gameObject.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.widthMultiplier = 0.004f;
            line.sharedMaterial = mats["Marker"];
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.enabled = false;
            pointer.Line = line;

            var directorPanel = new GameObject("Director Panel", typeof(RectTransform)).AddComponent<SpeechPanel>();
            var radioPanel = new GameObject("Radio Panel", typeof(RectTransform)).AddComponent<SpeechPanel>();

            var seq = new GameObject("Opening Sequence").AddComponent<OpeningSequence>();
            seq.transform.SetParent(roomRoot, false);
            seq.Rooms = boot;
            seq.Props = props;
            seq.DirectorPanel = directorPanel;
            seq.RadioPanel = radioPanel;
            seq.RightHand = rightHand;
            EnsureRelayConfig();

            EditorSceneManager.SaveScene(scene, OpeningScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Spy Opening scene saved to " + OpeningScenePath);
        }

        static readonly (string key, string notes)[] PropSlots =
        {
            ("director", "The Director. Rigged humanoid, about 1.8 m, feet at the pivot, facing +Z."),
            ("dossier", "Closed mission folder lying flat, about 31 x 23 cm. Pivot at the bottom centre."),
            ("pistol", "The one allowed pistol mesh, lying on its side. Pivot at the bottom centre."),
            ("intruder_shadow", "Dark silhouette seen through the window. Must use a Ri/Dissolve material to fade in and out."),
            ("glint", "Small sparkle that marks the hidden weapon."),
            ("phone", "Next beat: the phone with the flight ticket (not used yet)."),
        };

        /// <summary>
        /// Creates the prop library if it is missing and adds any missing slots. Never clears a slot:
        /// it is committed, and Tim's prefab assignments live in it.
        /// </summary>
        public static PropLibrary EnsurePropLibrary()
        {
            var lib = AssetDatabase.LoadAssetAtPath<PropLibrary>(PropLibraryPath);
            if (lib == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PropLibraryPath));
                lib = ScriptableObject.CreateInstance<PropLibrary>();
                AssetDatabase.CreateAsset(lib, PropLibraryPath);
                Debug.Log("[Setup] created " + PropLibraryPath);
            }
            var entries = lib.Entries?.ToList() ?? new List<PropLibrary.Entry>();
            foreach (var (key, notes) in PropSlots)
                if (entries.All(e => e.Key != key)) entries.Add(new PropLibrary.Entry { Key = key, Notes = notes });
            lib.Entries = entries.ToArray();
            EditorUtility.SetDirty(lib);
            return lib;
        }

        [MenuItem("AIQuest/Select Prop Library (swap in real models)")]
        public static void SelectPropLibrary()
        {
            Selection.activeObject = EnsurePropLibrary();
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        // ------------------------------------------------------------------ materials (created here, never at runtime)

        static Dictionary<string, Material> CreateMaterials()
        {
            Directory.CreateDirectory(MaterialsDir);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var depthOnly = Shader.Find("Ri/DepthOnly");
            var dissolve = Shader.Find("Ri/Dissolve");
            var window = Shader.Find("Ri/WindowBackdrop");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (depthOnly == null || dissolve == null || window == null)
                Debug.LogError("[Setup] a Ri/* shader is missing or failed to compile: check the Console for shader errors");

            var m = new Dictionary<string, Material>
            {
                ["Occluder"] = Mat("RoomOccluder", depthOnly, Color.black),
                ["RoomMesh"] = Mat("RoomMeshVisible", lit, new Color(0.55f, 0.55f, 0.58f), 0.1f),
                ["DebugBox"] = Mat("RoomDebugBox", dissolve, new Color(0.7f, 0.5f, 1f, 0.25f)),
                ["Overlay"] = Mat("FurnitureOverlay", dissolve, new Color(0.1f, 0.85f, 0.9f, 0.55f)),
                ["Character"] = Mat("StandInCharacter", lit, new Color(0.95f, 0.45f, 0.15f), 0.4f),
                ["Visor"] = Mat("StandInVisor", lit, new Color(0.1f, 0.1f, 0.12f), 0.8f),
                ["Marker"] = Mat("ControllerMarker", lit, new Color(0.9f, 0.9f, 0.95f), 0.4f),
                ["Window"] = Mat("WallWindowSkyline", window, Color.white),
                ["WindowFrame"] = Mat("WallWindowFrame", lit, new Color(0.16f, 0.14f, 0.2f), 0.5f),
                // Spy opening placeholders (grey-box until Tripo models arrive)
                ["Suit"] = Mat("PropSuit", lit, new Color(0.13f, 0.13f, 0.15f), 0.35f),
                ["Skin"] = Mat("PropSkin", lit, new Color(0.8f, 0.62f, 0.5f), 0.3f),
                ["Dark"] = Mat("PropDarkMetal", lit, new Color(0.06f, 0.06f, 0.07f), 0.7f),
                ["Paper"] = Mat("PropPaper", lit, new Color(0.85f, 0.75f, 0.52f), 0.1f),
                ["Accent"] = Mat("PropAccentRed", lit, new Color(0.7f, 0.08f, 0.08f), 0.3f),
                ["Shadow"] = Mat("PropShadowSilhouette", dissolve, new Color(0.01f, 0.01f, 0.02f, 0.8f)),
                ["Glint"] = Mat("PropGlint", unlit, new Color(1f, 0.85f, 0.35f)),
            };
            if (m["Shadow"].HasProperty("_EdgeColor")) m["Shadow"].SetColor("_EdgeColor", new Color(0.05f, 0.05f, 0.08f, 0.6f));
            return m;
        }

        static Material Mat(string name, Shader shader, Color color, float smoothness = 0f)
        {
            var path = $"{MaterialsDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (shader != null) mat.shader = shader;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ relay config

        const string RelayConfigPath = Root + "/Resources/RelayConfig.asset";

        /// <summary>
        /// Creates an empty relay config if there is none. Never overwrites one: Tim pastes the relay
        /// URL and app token into it in the Inspector. The asset is gitignored because the repo is
        /// public and the token gates the relay.
        /// </summary>
        [MenuItem("AIQuest/Select Relay Config")]
        public static void EnsureRelayConfig()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<RelayConfig>(RelayConfigPath);
            if (cfg == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(RelayConfigPath));
                cfg = ScriptableObject.CreateInstance<RelayConfig>();
                AssetDatabase.CreateAsset(cfg, RelayConfigPath);
                AssetDatabase.SaveAssets();
                Debug.Log("[Setup] created " + RelayConfigPath + ": set BaseUrl and AppToken in the Inspector");
            }
            if (!Application.isBatchMode) Selection.activeObject = cfg;
        }

        // ------------------------------------------------------------------ helpers

        static void SetBool(SerializedObject so, string field, bool value)
        {
            var p = so.FindProperty(field);
            if (p != null) p.boolValue = value;
            else Debug.LogWarning($"[Setup] {so.targetObject.name} has no field {field}");
        }

        static void SetEnum(SerializedObject so, string field, int value)
        {
            var p = so.FindProperty(field);
            if (p != null) p.enumValueIndex = value;
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ri.AIQuest.Core;
using Ri.AIQuest.Hands;
using Ri.AIQuest.Net;
using Ri.AIQuest.Platform.Pico;
using Ri.AIQuest.Platform.Sim;
using Ri.AIQuest.Room;
using Ri.AIQuest.Spikes;
using Ri.AIQuest.Story;
using Ri.AIQuest.Combat;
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
        public const string HomeAttackScenePath = Root + "/Scenes/SPAI_01_HomeAttack.unity";
        /// <summary>Committed (not generated): Tim drops Tripo prefabs into its slots.</summary>
        public const string PropLibraryPath = Root + "/Config/SpyPropLibrary.asset";
        const string BuildDir = "../Builds";
        public const string PackageId = "com.ruscellaimmersive.aiquest";
        /// <summary>Printed by Setup All and every build so Tim can see which script version Unity is running.</summary>
        public const string ScriptVersion = "2026-12-22 v15 (the phone speaks five times; night over the real room)";
        const string OpenXRSettingsPath = "Assets/XR/Settings/OpenXR Package Settings.asset";

        // ------------------------------------------------------------------ menu + batch entry points

        [MenuItem("AIQuest/Setup All (project settings + scenes)")]
        public static void SetupAll()
        {
            ConfigureProject();
            BuildRoomProbeScene();
            BuildHomeAttackScene();   // built last, so it is the scene left open: press Play
            EnsureSceneInBuild();
            Debug.Log("[Setup] SetupAll done: SPAI Home Attack scene is open, press Play");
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
            if (!File.Exists(ScenePath) || !File.Exists(HomeAttackScenePath)) SetupAll();   // scenes are generated, not committed
            ApplyXRFeatures(target);
            EnsureSceneInBuild();
            AssetDatabase.SaveAssets();

            Directory.CreateDirectory(BuildDir);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { HomeAttackScenePath, ScenePath },   // the home attack runs first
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
            var ours = new[] { HomeAttackScenePath, ScenePath }.Where(File.Exists).ToList();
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

        // ------------------------------------------------------------------ SPAI 01: the home attack

        /// <summary>
        /// SPAI story steps 3-14: room check, the phone rings, "Take cover", a runner at the window,
        /// the wall breach, the gun, ten infiltrators, "Are you alive?", the Tokyo boarding pass.
        /// </summary>
        [MenuItem("AIQuest/Rebuild SPAI Home Attack Scene")]
        public static void BuildHomeAttackScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(HomeAttackScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var mats = CreateMaterials();
            var cam = BuildRig(mats, out var offset, out var rightHand);
            var leftHand = offset.transform.Find("Left Controller");

            var roomRoot = new GameObject("Room (tracking space)").transform;
            roomRoot.SetParent(offset.transform, false);
            var occluder = new GameObject("Occluder").AddComponent<RoomOccluder>();
            occluder.transform.SetParent(roomRoot, false);
            occluder.OccluderMaterial = mats["Occluder"];
            occluder.VisibleMaterial = mats["RoomMesh"];
            occluder.FurnitureMarkMaterial = mats["FurnitureMark"];
            var plan = new GameObject("Room Plan").AddComponent<RoomPlan>();
            plan.transform.SetParent(roomRoot, false);
            plan.StandInMaterial = mats["StandIn"];
            plan.FadeMaterial = mats["StandInFade"];

            var roomGo = new GameObject("Room Data");
            var boot = roomGo.AddComponent<RoomBootstrap>();
            boot.Pico = roomGo.AddComponent<PicoRoomProvider>();
            boot.Sim = roomGo.AddComponent<SimRoomProvider>();
            boot.Occluder = occluder;
            boot.Plan = plan;
            var passthrough = roomGo.AddComponent<PicoPassthrough>();
            passthrough.TargetCamera = cam;

            var props = new GameObject("Props").AddComponent<Placeholders>();
            props.Library = EnsurePropLibrary();
            props.Suit = mats["Suit"]; props.Skin = mats["Skin"]; props.Dark = mats["Dark"];
            props.Paper = mats["Paper"]; props.Accent = mats["Accent"]; props.Shadow = mats["Shadow"];
            props.Glint = mats["Glint"]; props.Tactical = mats["Tactical"]; props.Visor = mats["Visor"];
            props.Screen = mats["Screen"];
            props.Paint = mats["CarPaint"];
            props.Wood = mats["Wood"];

            // Input: hands and controllers, pointer for buttons.
            var grab = new GameObject("Grab Input").AddComponent<GrabInput>();
            grab.LeftController = leftHand;
            grab.RightController = rightHand;
            var hands = new GameObject("Player Hands").AddComponent<PlayerHands>();
            hands.transform.SetParent(offset.transform, false);
            hands.LeftMesh = SaveMesh(GloveMesh.Build(true));
            hands.RightMesh = SaveMesh(GloveMesh.Build(false));
            hands.GloveMaterial = mats["Glove"];
            hands.GuardMaterial = mats["GloveGuard"];
            var pointer = new GameObject("Choice Pointer").AddComponent<ChoicePointer>();
            pointer.Hand = rightHand;
            var line = pointer.gameObject.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.widthMultiplier = 0.003f;
            line.sharedMaterial = mats["Marker"];
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.enabled = false;
            pointer.Line = line;

            // The player: health, gun, fists, and what happens to eyes and ears.
            var playerGo = new GameObject("Player");
            var health = playerGo.AddComponent<PlayerHealth>();
            var gun = playerGo.AddComponent<Gun>();
            gun.FlashMaterial = mats["Spark"];
            gun.TracerMaterial = mats["Spark"];
            playerGo.AddComponent<MeleeHands>();
            var fx = cam.gameObject.AddComponent<ScreenFx>();
            var flash = GameObject.CreatePrimitive(PrimitiveType.Quad);
            flash.name = "Screen Flash";
            Object.DestroyImmediate(flash.GetComponent<Collider>());
            flash.transform.SetParent(cam.transform, false);
            flash.transform.localPosition = new Vector3(0f, 0f, 0.12f);
            flash.transform.localScale = new Vector3(0.9f, 0.9f, 1f);
            var flashR = flash.GetComponent<MeshRenderer>();
            flashR.sharedMaterial = mats["ScreenFlash"];
            flashR.shadowCastingMode = ShadowCastingMode.Off;
            fx.FlashQuad = flashR;

            // The room's openings and the infiltrators (both in tracking space).
            var breacher = new GameObject("Wall Breacher").AddComponent<WallBreacher>();
            breacher.transform.SetParent(roomRoot, false);
            breacher.MaskMaterial = mats["BreachMask"];
            breacher.EdgeMaterial = mats["BreachEdge"];
            breacher.VoidMaterial = mats["BreachVoid"];
            breacher.HallMaterial = mats["BreachHall"];
            breacher.SmokeMaterial = mats["Smoke"];
            breacher.FlashMaterial = mats["Spark"];
            breacher.DebrisMaterial = mats["Debris"];
            var infiltration = new GameObject("Infiltration").AddComponent<InfiltrationDirector>();
            infiltration.transform.SetParent(roomRoot, false);
            infiltration.Props = props;
            infiltration.Breacher = breacher;
            infiltration.ProjectileMaterial = mats["Projectile"];

            var roomFx = new GameObject("Room Fx").AddComponent<RoomFx>();
            roomFx.transform.SetParent(roomRoot, false);
            roomFx.DustMaterial = mats["Smoke"];
            roomFx.SparkMaterial = mats["Spark"];
            roomFx.MarkMaterial = mats["DarkPatch"];
            roomFx.CasingMaterial = mats["Brass"];
            roomFx.Breacher = breacher;

            var panel = new GameObject("SPAI Panel", typeof(RectTransform)).AddComponent<SpeechPanel>();

            var seq = new GameObject("SPAI Home Attack").AddComponent<HomeAttackSequence>();
            seq.transform.SetParent(roomRoot, false);
            seq.Rooms = boot;
            seq.Props = props;
            seq.Panel = panel;
            seq.Breacher = breacher;
            seq.Infiltration = infiltration;
            seq.Gun = gun;
            seq.Player = health;
            seq.RightHand = rightHand;

            // Tokyo (steps 15-21): the city behind the glass walls, and the hotel sequence.
            var city = new GameObject("Tokyo City").AddComponent<TokyoCity>();
            city.transform.SetParent(roomRoot, false);
            city.CityMaterial = mats["City"];
            city.SkyMaterial = mats["NightSky"];
            city.GlowMaterial = mats["CityGlow"];
            city.GlassMaterial = mats["Glass"];
            city.FrameMaterial = mats["WindowFrame"];
            city.GarageMaterial = mats["Garage"];
            city.Breacher = breacher;
            var tokyo = new GameObject("SPAI Tokyo").AddComponent<TokyoSequence>();
            tokyo.transform.SetParent(roomRoot, false);
            tokyo.Rooms = boot;
            tokyo.Props = props;
            tokyo.Breacher = breacher;
            tokyo.City = city;
            tokyo.Gun = gun;
            tokyo.Infiltration = infiltration;
            tokyo.BandMaterial = mats["Spark"];
            tokyo.Panel = panel;
            seq.Tokyo = tokyo;

            // The mansion (steps 26 onward): views behind openings, and the mansion sequence.
            var views = new GameObject("Mansion Views").AddComponent<MansionViews>();
            views.transform.SetParent(roomRoot, false);
            views.ViewMaterial = mats["MansionView"];
            views.SkyMaterial = mats["NightSky"];
            views.FrameMaterial = mats["WindowFrame"];
            var mansion = new GameObject("SPAI Mansion").AddComponent<MansionSequence>();
            mansion.transform.SetParent(roomRoot, false);
            mansion.Rooms = boot;
            mansion.Props = props;
            mansion.Breacher = breacher;
            mansion.Views = views;
            mansion.SheetMaterial = mats["DustSheet"];
            mansion.GlowMaterial = mats["Glint"];
            mansion.HaloMaterial = mats["Spark"];
            mansion.Gun = gun;
            mansion.RightHand = rightHand;
            mansion.Guards = infiltration;
            mansion.Player = health;
            mansion.Panel = panel;
            mansion.BrassMaterial = mats["Brass"];
            mansion.Night = new GameObject("Night Veil").AddComponent<NightVeil>();
            mansion.Night.transform.SetParent(roomRoot, false);
            mansion.Night.Material = mats["Night"];
            tokyo.Mansion = mansion;
            seq.Mansion = mansion;

            EditorSceneManager.SaveScene(scene, HomeAttackScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] SPAI Home Attack scene saved to " + HomeAttackScenePath);
        }

        // ------------------------------------------------------------------ the Spy Opening scene (superseded)

        /// <summary>
        /// Week 1: the spy opening (Director, questions, briefing on the TV or table, accept, shadow at
        /// the window, footsteps, find the weapon). Same rig, room and occluder as the Room Probe.
        /// </summary>
        [MenuItem("AIQuest/Old/Rebuild Spy Opening Scene (superseded by the home attack)")]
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
            ("phone", "The phone (dossier and ticket). Lying flat, screen up (+Y), top toward +Z, about 7.5 x 15.5 cm. Pivot at the bottom centre."),
            ("pistol", "The one allowed pistol mesh, as held: barrel along +Z, pivot at the grip. Needs a child named Muzzle at the barrel tip."),
            ("infiltrator", "Enemy, about 1.8 m, feet at the pivot, facing +Z, T-pose or A-pose, rigged (Mixamo or Tripo bone names). No gun and no animations needed: the game moves the bones. Optional child mesh Visor."),
            ("intruder_shadow", "Dark silhouette seen through the window. Must use a Ri/Dissolve material to fade in and out."),
            ("glint", "Small sparkle that marks the hidden weapon."),
            ("envelope", "Tokyo: envelope slid under the door. Lying flat, face up (+Y), about 23 x 12 cm. Optional child named Flap (hinged at its +Z edge)."),
            ("car_keys", "Tokyo: car key fob and key, about 9 cm, button up (+Y). Optional child named Button."),
            ("mansion_door", "Mansion: door on a wall, 1.0 x 2.1 m (scaled to the data's size). Pivot at the bottom centre, facing +Z into the room. Child Handle (touch or click to open)."),
            ("wall_clock", "Mansion study: wall clock, 35 cm across. Pivot at the centre of the face, facing +Z. Children HourHand and MinuteHand, turning about Z, pointing at 12 when unrotated."),
            ("painting", "Mansion gallery: the crooked painting, 60 x 45 cm. Pivot at its centre, facing +Z."),
            ("safe", "Mansion basement: wall safe, 50 x 50 cm. Pivot at its centre, facing +Z. Child Door with its pivot on the +X hinge; Door child Dial turning about Z, pointer up when unrotated."),
            ("home_plan", "Mansion basement: a blank sheet of paper, 60 x 45 cm. Pivot at its centre, facing +Z. The story draws the player's room on it."),
            ("letter", "Mansion study: a letter lying flat, about 15 x 21 cm, top toward +Z. The story writes the text on it."),
            ("open_car", "Garage: open-top car built around the player's seat. Pivot = driver's seat on the floor, facing +Z, driver on the right. Optional children StartButton and Headlight."),
            ("hotel_door", "Tokyo: hotel door used when the room has no mapped door. 0.95 x 2.1 m, pivot at the bottom centre, facing +Z into the room."),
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

        // ------------------------------------------------------------------ test rooms (Editor)

        // Simulated rooms in StreamingAssets/rooms/, picked for the next Play in the Editor.
        static readonly (string file, string menu)[] TestRooms =
        {
            ("sim_livingroom.json", "Living Room (default)"),
            ("sim_bedroom_small.json", "Small Bedroom"),
            ("sim_lshape.json", "L-Shaped Room"),
            ("sim_sparse.json", "Nearly Empty Room"),
            ("sim_openplan.json", "Open Plan (two walls)"),
        };

        static void PickRoom(int i)
        {
            EditorPrefs.SetString(SimRoomProvider.EditorRoomKey, TestRooms[i].file);
            Debug.Log($"[Setup] simulated room for the next Play: {TestRooms[i].menu} ({TestRooms[i].file})");
        }

        static bool RoomIs(int i)
        {
            string cur = EditorPrefs.GetString(SimRoomProvider.EditorRoomKey, TestRooms[0].file);
            Menu.SetChecked("AIQuest/Simulated Room/" + TestRooms[i].menu, cur == TestRooms[i].file);
            return true;
        }

        [MenuItem("AIQuest/Simulated Room/Living Room (default)")] static void Room0() => PickRoom(0);
        [MenuItem("AIQuest/Simulated Room/Living Room (default)", true)] static bool Room0Check() => RoomIs(0);
        [MenuItem("AIQuest/Simulated Room/Small Bedroom")] static void Room1() => PickRoom(1);
        [MenuItem("AIQuest/Simulated Room/Small Bedroom", true)] static bool Room1Check() => RoomIs(1);
        [MenuItem("AIQuest/Simulated Room/L-Shaped Room")] static void Room2() => PickRoom(2);
        [MenuItem("AIQuest/Simulated Room/L-Shaped Room", true)] static bool Room2Check() => RoomIs(2);
        [MenuItem("AIQuest/Simulated Room/Nearly Empty Room")] static void Room3() => PickRoom(3);
        [MenuItem("AIQuest/Simulated Room/Nearly Empty Room", true)] static bool Room3Check() => RoomIs(3);
        [MenuItem("AIQuest/Simulated Room/Open Plan (two walls)")] static void Room4() => PickRoom(4);
        [MenuItem("AIQuest/Simulated Room/Open Plan (two walls)", true)] static bool Room4Check() => RoomIs(4);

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
            var roomVisible = Shader.Find("Ri/RoomVisible");
            var breach = Shader.Find("Ri/Breach");
            var breachVoid = Shader.Find("Ri/BreachVoid");
            var soft = Shader.Find("Ri/SoftParticle");
            var screenFlash = Shader.Find("Ri/ScreenFlash");
            var stencilMark = Shader.Find("Ri/StencilMark");
            var city = Shader.Find("Ri/City");
            var nightSky = Shader.Find("Ri/NightSky");
            var night = Shader.Find("Ri/Night");
            var glass = Shader.Find("Ri/Glass");
            if (stencilMark == null || city == null || nightSky == null || glass == null || night == null)
                Debug.LogError("[Setup] a Ri/* Tokyo shader is missing or failed to compile: check the Console for shader errors");
            if (roomVisible == null || breach == null || breachVoid == null || soft == null || screenFlash == null)
                Debug.LogError("[Setup] a Ri/* home-attack shader is missing or failed to compile: check the Console for shader errors");
            if (depthOnly == null || dissolve == null || window == null)
                Debug.LogError("[Setup] a Ri/* shader is missing or failed to compile: check the Console for shader errors");

            var m = new Dictionary<string, Material>
            {
                ["Occluder"] = Mat("RoomOccluder", depthOnly, Color.black),
                ["RoomMesh"] = Mat("RoomMeshVisible", roomVisible != null ? roomVisible : lit, new Color(0.55f, 0.55f, 0.58f), 0.1f),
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
                // SPAI home attack
                ["Tactical"] = Mat("InfiltratorGear", lit, new Color(0.16f, 0.18f, 0.2f), 0.3f),
                ["Visor"] = Mat("InfiltratorVisor", unlit, new Color(0.8f, 0.1f, 0.05f)),
                ["Fade"] = Mat("InfiltratorFade", dissolve, new Color(0.16f, 0.18f, 0.2f, 1f)),
                ["Projectile"] = Mat("EnemyTracer", unlit, new Color(1f, 0.3f, 0.12f)),
                ["Screen"] = Mat("PhoneGlass", lit, new Color(0.02f, 0.02f, 0.03f), 0.9f),
                ["BreachMask"] = Mat("BreachMask", breach, Color.white),
                ["BreachEdge"] = Mat("BreachEdge", breach, Color.white),
                ["BreachVoid"] = Mat("BreachDaylight", breachVoid, new Color(0.78f, 0.8f, 0.84f)),
                ["BreachHall"] = Mat("BreachHallway", breachVoid, new Color(0.04f, 0.04f, 0.05f)),
                ["Smoke"] = Mat("Smoke", soft, new Color(1f, 1f, 1f, 1f)),
                ["Spark"] = Mat("SparkAdditive", soft, new Color(1f, 1f, 1f, 1f)),
                ["Debris"] = Mat("Debris", lit, new Color(0.75f, 0.72f, 0.66f), 0.05f),
                ["ScreenFlash"] = Mat("ScreenFlash", screenFlash, new Color(0.8f, 0f, 0f, 1f)),
                ["Glove"] = Mat("PlayerGlove", lit, new Color(0.055f, 0.057f, 0.062f), 0.22f),
                ["GloveGuard"] = Mat("PlayerGloveGuard", lit, new Color(0.02f, 0.02f, 0.022f), 0.55f),
                ["DarkPatch"] = Mat("DarkPatch", soft, new Color(0f, 0f, 0f, 0.5f)),
                ["Brass"] = Mat("Brass", lit, new Color(0.72f, 0.52f, 0.2f), 0.75f),
                // SPAI Tokyo
                ["FurnitureMark"] = Mat("FurnitureStencilMark", stencilMark, Color.white),
                ["City"] = Mat("TokyoCity", city, Color.white),
                ["NightSky"] = Mat("TokyoNightSky", nightSky, Color.white),
                ["CityGlow"] = Mat("TokyoCityGlow", soft, new Color(1f, 1f, 1f, 1f)),
                ["Glass"] = Mat("HotelGlass", glass, new Color(0.55f, 0.7f, 0.8f, 0.07f)),
                ["Garage"] = Mat("TokyoGarage", city, Color.white),
                ["CarPaint"] = Mat("CarPaint", lit, new Color(0.05f, 0.09f, 0.2f), 0.85f),
                // SPAI Mansion
                ["Wood"] = Mat("MansionWood", lit, new Color(0.2f, 0.11f, 0.06f), 0.6f),
                ["DustSheet"] = Mat("DustSheet", lit, new Color(0.78f, 0.77f, 0.73f), 0.05f),
                ["Night"] = Mat("NightVeil", night, Color.black),
                ["MansionView"] = Mat("MansionView", city, Color.white),
                // Room plan stand-ins (walls, table stand, crates): visible, and cut by wall openings.
                ["StandIn"] = Mat("StandIn", roomVisible != null ? roomVisible : lit, new Color(0.7f, 0.68f, 0.64f), 0.1f),
                ["StandInFade"] = Mat("StandInFade", dissolve, new Color(0.3f, 0.33f, 0.27f, 1f)),
            };
            ConfigureHomeAttackMaterials(m);
            if (m["Shadow"].HasProperty("_EdgeColor")) m["Shadow"].SetColor("_EdgeColor", new Color(0.05f, 0.05f, 0.08f, 0.6f));
            m["Night"].renderQueue = (int)RenderQueue.Background;   // before everything else
            EditorUtility.SetDirty(m["Night"]);
            return m;
        }

        static void ConfigureHomeAttackMaterials(Dictionary<string, Material> m)
        {
            void F(string key, string prop, float v) { if (m[key].HasProperty(prop)) m[key].SetFloat(prop, v); }
            void C(string key, string prop, Color c) { if (m[key].HasProperty(prop)) m[key].SetColor(prop, c); }
            // Breach mask: stencil 1, no colour, drawn before the occluder (Geometry-10).
            F("BreachMask", "_Mode", 0f); F("BreachMask", "_ColorMask", 0f); F("BreachMask", "_StencilPass", (float)StencilOp.Replace);
            F("BreachMask", "_SrcBlend", (float)BlendMode.One); F("BreachMask", "_DstBlend", (float)BlendMode.Zero);
            m["BreachMask"].renderQueue = 1980;
            // Breach edge: charred rim, alpha blended, after opaque.
            F("BreachEdge", "_Mode", 1f); F("BreachEdge", "_ColorMask", 15f); F("BreachEdge", "_StencilPass", (float)StencilOp.Keep);
            F("BreachEdge", "_SrcBlend", (float)BlendMode.SrcAlpha); F("BreachEdge", "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m["BreachEdge"].renderQueue = 3000;
            // Behind the hole: daylight and smoke. Behind a door: a dim hallway.
            C("BreachVoid", "_SmokeColor", new Color(0.62f, 0.62f, 0.64f)); C("BreachVoid", "_FireColor", new Color(0.35f, 0.18f, 0.06f));
            C("BreachHall", "_SmokeColor", new Color(0.14f, 0.13f, 0.13f)); C("BreachHall", "_FireColor", new Color(0.25f, 0.1f, 0.03f));
            // Particles: smoke alpha-blended, sparks and flashes additive.
            F("Smoke", "_SrcBlend", (float)BlendMode.SrcAlpha); F("Smoke", "_DstBlend", (float)BlendMode.OneMinusSrcAlpha); F("Smoke", "_Softness", 0.9f);
            // Bullet marks and the shadows under people: black, soft, drawn before any smoke.
            F("DarkPatch", "_SrcBlend", (float)BlendMode.SrcAlpha); F("DarkPatch", "_DstBlend", (float)BlendMode.OneMinusSrcAlpha); F("DarkPatch", "_Noise", 0f); F("DarkPatch", "_Softness", 0.85f);
            m["DarkPatch"].renderQueue = 2960;
            F("Spark", "_SrcBlend", (float)BlendMode.SrcAlpha); F("Spark", "_DstBlend", (float)BlendMode.One); F("Spark", "_Noise", 0f); F("Spark", "_Softness", 0.5f);
            C("Fade", "_EdgeColor", new Color(1f, 0.45f, 0.1f, 1f));
            // Tokyo street lights and traffic: additive glows, only through an opened wall (stencil == 1).
            F("CityGlow", "_SrcBlend", (float)BlendMode.SrcAlpha); F("CityGlow", "_DstBlend", (float)BlendMode.One);
            F("CityGlow", "_Noise", 0f); F("CityGlow", "_Softness", 0.6f); F("CityGlow", "_StencilComp", (float)CompareFunction.Equal);
            m["CityGlow"].renderQueue = 3000;
            // The garage: same shader as the city, lit by strip lights, dark haze.
            C("Garage", "_Ambient", new Color(0.5f, 0.52f, 0.55f)); C("Garage", "_FogColor", new Color(0.05f, 0.05f, 0.06f)); F("Garage", "_FogDensity", 0.03f);
            EditorUtility.SetDirty(m["Garage"]);
            C("StandInFade", "_EdgeColor", new Color(0.6f, 0.62f, 0.55f, 1f));
            EditorUtility.SetDirty(m["StandInFade"]);
            foreach (var key in new[] { "BreachMask", "BreachEdge", "Smoke", "Spark", "Fade", "CityGlow", "DarkPatch" }) EditorUtility.SetDirty(m[key]);
        }

        /// <summary>Keeps a mesh made in code as an asset, next to the generated materials.</summary>
        static Mesh SaveMesh(Mesh mesh)
        {
            var path = $"{MaterialsDir}/{mesh.name}.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, old);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(old);
            return old;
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

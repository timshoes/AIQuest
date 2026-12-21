using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Ri.AIQuest.Room;
using UnityEngine;
#if ENABLE_PICO_OPENXR_SDK && !UNITY_EDITOR
using ByteDance.PICO.OpenXR;
using ByteDance.PICO.XR;
using UnityEngine.XR;
#endif

namespace Ri.AIQuest.Platform.Pico
{
    /// <summary>
    /// Reads the room from the PICO OS 6 SDK on Unity OpenXR:
    ///  - Scene Capture anchors (FLOOR, WALL, DOOR, TABLE, SOFA, ...) with their boxes and planes;
    ///  - Spatial Mesh blocks (the room mesh, used as the occluder).
    /// Both need the PICOSceneCapture and PICOSpatialMesh OpenXR features (RiSetup turns them on),
    /// which also add the SPATIAL_DATA permission; the SDK asks the player for it on first start.
    /// Everything is reported in tracking space. In the Editor this does nothing: use SimRoomProvider.
    /// </summary>
    public class PicoRoomProvider : MonoBehaviour, IRoomProvider
    {
        const string Tag = "[RoomProvider:PICO]";

        public string Name => "PICO scene capture";
        public bool IsSimulated => false;
        public string Status { get; private set; } = "not started";
        public RoomModel Room { get; private set; }
        public event Action<RoomModel> RoomChanged;
        public event Action<RoomMeshBlock> MeshBlockChanged;

        /// <summary>True on an Android build with the PICO OpenXR SDK compiled in.</summary>
        public static bool Available
        {
            get
            {
#if ENABLE_PICO_OPENXR_SDK && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();
        int _meshTriangles;
        bool _begun;
        CancellationTokenSource _cts;

        void OnDestroy()
        {
            _cts?.Cancel();
#if ENABLE_PICO_OPENXR_SDK && !UNITY_EDITOR
            OpenXRExtensions.SceneAnchorDataUpdated -= OnSceneAnchorDataUpdated;
            OpenXRExtensions.SpatialMeshDataUpdated -= OnSpatialMeshDataUpdated;
            if (_meshSubsystem != null && _meshSubsystem.running) _meshSubsystem.Stop();
#endif
        }

        public void Begin()
        {
            if (_begun) return;
            _begun = true;
            _cts = new CancellationTokenSource();
#if ENABLE_PICO_OPENXR_SDK && !UNITY_EDITOR
            Log($"features: SceneCapture={PICOSceneCapture.isEnable}, SpatialMesh={PICOSpatialMesh.isEnable}, device '{SystemInfo.deviceModel}'");
            OpenXRExtensions.SceneAnchorDataUpdated += OnSceneAnchorDataUpdated;
            StartSceneCapture();
            StartSpatialMesh();
#else
            Status = "PICO SDK not available in this build (Editor or non-PICO target)";
            Log(Status);
#endif
        }

        static void Log(string msg) => Debug.Log($"{Tag} {msg}");
        static void Warn(string msg) => Debug.LogWarning($"{Tag} {msg}");

#if ENABLE_PICO_OPENXR_SDK && !UNITY_EDITOR
        // ------------------------------------------------------------------ scene capture (labelled anchors)

        bool _captureRequested;
        bool _loading;

        async void StartSceneCapture()
        {
            Status = "starting scene capture provider (asks for spatial data permission)";
            Log(Status);
            var t0 = Time.realtimeSinceStartup;
            PxrResult start;
            try { start = await PXR_MixedReality.StartSenseDataProvider(PxrSenseDataProviderType.SceneCapture, _cts.Token); }
            catch (Exception e) { Status = "scene capture provider threw " + e.GetType().Name; Warn(Status + ": " + e.Message); return; }
            Log($"StartSenseDataProvider(SceneCapture) -> {start} in {(Time.realtimeSinceStartup - t0) * 1000f:F0} ms");
            if (start != PxrResult.SUCCESS)
            {
                Status = $"scene capture provider failed: {start}";
                return;
            }
            LoadSceneAnchors();
        }

        void OnSceneAnchorDataUpdated()
        {
            Log("SceneAnchorDataUpdated event");
            LoadSceneAnchors();
        }

        async void LoadSceneAnchors()
        {
            if (_loading) return;
            _loading = true;
            try
            {
                var t0 = Time.realtimeSinceStartup;
                var result = await PXR_MixedReality.QuerySceneAnchorAsync(_cts.Token);
                Log($"QuerySceneAnchorAsync -> {result.result}, {result.anchorDictionary?.Count ?? 0} anchors in {(Time.realtimeSinceStartup - t0) * 1000f:F0} ms");
                if (result.result != PxrResult.SUCCESS)
                {
                    Status = $"scene anchor query failed: {result.result}";
                    return;
                }
                if (result.anchorDictionary.Count == 0)
                {
                    if (!_captureRequested)
                    {
                        // No saved room. On a headset this opens PICO's room capture; in the emulator
                        // the built-in rooms should already have data. Ask once only.
                        _captureRequested = true;
                        Status = "no saved room: requesting scene capture";
                        Log(Status);
                        var cap = await PXR_MixedReality.StartSceneCaptureAsync(_cts.Token);
                        Log($"StartSceneCaptureAsync -> {cap}");
                        _loading = false;
                        if (cap == PxrResult.SUCCESS) LoadSceneAnchors();
                        else Status = $"no room data; scene capture returned {cap}";
                    }
                    else Status = "no room data after scene capture";
                    return;
                }

                var model = new RoomModel
                {
                    source = Name + (Core.XRRig.IsEmulator ? " (PICO Emulator built-in room: simulated data)" : ""),
                    simulated = Core.XRRig.IsEmulator,
                    capturedAtUtc = DateTime.UtcNow.ToString("o"),
                };
                foreach (var kv in result.anchorDictionary)
                {
                    var e = ReadAnchor(kv.Key, kv.Value);
                    if (e != null) model.entities.Add(e);
                }
                model.meshBlocks = _meshes.Count;
                model.meshTriangles = _meshTriangles;
                Room = model;
                Status = "room loaded: " + model.Summary();
                Log(Status);
                foreach (var e in model.entities) Log("  " + e + "  raw: " + e.raw);
                RoomChanged?.Invoke(model);
            }
            catch (Exception e)
            {
                Status = "scene anchor load threw " + e.GetType().Name;
                Warn(Status + ": " + e);
            }
            finally { _loading = false; }
        }

        static RoomEntity ReadAnchor(ulong handle, Guid uuid)
        {
            if (PXR_MixedReality.GetSceneSemanticLabel(handle, out var label) != PxrResult.SUCCESS) return null;
            var located = PXR_MixedReality.LocateAnchor(handle, out var anchorPos, out var anchorRot);
            var e = new RoomEntity { id = uuid.ToString(), label = label.ToString().ToUpperInvariant() };
            var raw = new StringBuilder($"locate={located} anchorPos={anchorPos:F3} anchorRot={anchorRot.eulerAngles:F1}");

            switch (label)
            {
                case PxrSemanticLabel.Floor:
                case PxrSemanticLabel.Ceiling:
                {
                    // Polygon in the anchor's local XY plane [UNVERIFIED: axis convention].
                    var r = PXR_MixedReality.GetScenePolygonData(handle, out var verts);
                    raw.Append($" polygon={r} n={verts?.Length ?? 0}");
                    e.shape = "polygon";
                    e.rotation = anchorRot;
                    if (r == PxrResult.SUCCESS && verts != null && verts.Length > 0)
                    {
                        Vector2 min = verts[0], max = verts[0];
                        foreach (var v in verts) { min = Vector2.Min(min, v); max = Vector2.Max(max, v); }
                        Vector2 mid = (min + max) * 0.5f;
                        e.center = anchorPos + anchorRot * new Vector3(mid.x, mid.y, 0f);
                        e.size = new Vector3(max.x - min.x, max.y - min.y, 0f);
                        raw.Append($" min={min:F2} max={max:F2}");
                    }
                    else e.center = anchorPos;
                    break;
                }
                case PxrSemanticLabel.Wall:
                case PxrSemanticLabel.Door:
                case PxrSemanticLabel.Window:
                case PxrSemanticLabel.Opening:
                case PxrSemanticLabel.WallArt:
                case PxrSemanticLabel.VirtualWall:
                {
                    var r = PXR_MixedReality.GetSceneBox2DData(handle, out var offset, out var extent);
                    raw.Append($" box2D={r} offset={offset:F3} extent={extent:F3}");
                    e.shape = "plane";
                    e.rotation = anchorRot;
                    // PICO's own sample ignores the offset and scales a unit quad by the extent,
                    // so the extent is treated as the full size [UNVERIFIED].
                    e.center = anchorPos + anchorRot * new Vector3(offset.x, offset.y, 0f);
                    e.size = new Vector3(extent.x, extent.y, 0f);
                    break;
                }
                default:
                {
                    var r = PXR_MixedReality.GetSceneBox3DData(handle, out var position, out var rotation, out var extent);
                    raw.Append($" box3D={r} pos={position:F3} rot={rotation.eulerAngles:F1} extent={extent:F3}");
                    if (r != PxrResult.SUCCESS) { e.shape = "unknown"; e.center = anchorPos; break; }
                    // PICO's sample: child cube at local position `position`, scale `extent`, under the anchor pose.
                    e.shape = "box";
                    e.rotation = anchorRot;
                    e.center = anchorPos + anchorRot * position;
                    e.size = new Vector3(Mathf.Abs(extent.x), Mathf.Abs(extent.y), Mathf.Abs(extent.z));
                    break;
                }
            }
            e.raw = raw.ToString();
            return e;
        }

        // ------------------------------------------------------------------ spatial mesh (occluder)

        XRMeshSubsystem _meshSubsystem;
        static readonly List<XRMeshSubsystem> s_MeshSubsystems = new List<XRMeshSubsystem>();
        int _meshAttempts;

        void StartSpatialMesh()
        {
            SubsystemManager.GetSubsystems(s_MeshSubsystems);
            if (s_MeshSubsystems.Count == 0)
            {
                // The PICO mesh subsystem is created with the OpenXR session; try again shortly.
                if (++_meshAttempts <= 20) { Invoke(nameof(StartSpatialMesh), 0.5f); return; }
                Warn("no XRMeshSubsystem after 10 s: is the PICO Spatial Mesh OpenXR feature on?");
                return;
            }
            _meshSubsystem = s_MeshSubsystems[0];
            if (!_meshSubsystem.running) _meshSubsystem.Start();
            OpenXRExtensions.SpatialMeshDataUpdated += OnSpatialMeshDataUpdated;
            Log($"mesh subsystem started: {_meshSubsystem.running}");
        }

        void OnSpatialMeshDataUpdated(List<PxrSpatialMeshInfo> infos)
        {
            if (infos == null) return;
            int added = 0, updated = 0, removed = 0;
            foreach (var info in infos)
            {
                string id = info.uuid.ToString();
                switch (info.state)
                {
                    case MeshChangeState.Added:
                    case MeshChangeState.Updated:
                    {
                        if (info.vertices == null || info.indices == null) break;
                        if (!_meshes.TryGetValue(id, out var mesh) || mesh == null)
                        {
                            mesh = new Mesh { name = "RoomMesh " + id };
                            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                            _meshes[id] = mesh;
                        }
                        else _meshTriangles -= mesh.triangles.Length / 3;
                        mesh.Clear();
                        mesh.SetVertices(info.vertices);
                        var tris = new int[info.indices.Length];
                        for (int i = 0; i < tris.Length; i++) tris[i] = info.indices[i];
                        mesh.SetTriangles(tris, 0);
                        mesh.RecalculateBounds();
                        _meshTriangles += tris.Length / 3;
                        if (info.state == MeshChangeState.Added) added++; else updated++;
                        MeshBlockChanged?.Invoke(new RoomMeshBlock { id = id, mesh = mesh, position = info.position, rotation = info.rotation });
                        break;
                    }
                    case MeshChangeState.Removed:
                    {
                        if (_meshes.TryGetValue(id, out var mesh) && mesh != null) _meshTriangles -= mesh.triangles.Length / 3;
                        _meshes.Remove(id);
                        removed++;
                        MeshBlockChanged?.Invoke(new RoomMeshBlock { id = id, removed = true });
                        break;
                    }
                }
            }
            if (added + updated + removed > 0)
            {
                Log($"mesh update: +{added} ~{updated} -{removed}; now {_meshes.Count} blocks / {_meshTriangles} tris");
                if (Room != null) { Room.meshBlocks = _meshes.Count; Room.meshTriangles = _meshTriangles; }
            }
        }
#endif
    }
}

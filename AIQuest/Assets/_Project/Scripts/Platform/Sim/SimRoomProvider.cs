using System;
using System.Collections;
using System.IO;
using Ri.AIQuest.Room;
using UnityEngine;
using UnityEngine.Networking;

namespace Ri.AIQuest.Platform.Sim
{
    /// <summary>
    /// A room loaded from JSON in StreamingAssets/rooms/, always labelled SIMULATED. Used in the Editor,
    /// and on a device when the platform gives no room data. It also produces box meshes for every
    /// wall and piece of furniture so the occluder can be tested without a headset.
    /// </summary>
    public class SimRoomProvider : MonoBehaviour, IRoomProvider
    {
        const string Tag = "[RoomProvider:Sim]";

        [Tooltip("File name under StreamingAssets/rooms/")]
        public string RoomFile = "sim_livingroom.json";

        public string Name => "Simulated room (" + RoomFile + ")";
        public bool IsSimulated => true;
        public string Status { get; private set; } = "not started";
        public RoomModel Room { get; private set; }
        public event Action<RoomModel> RoomChanged;
        public event Action<RoomMeshBlock> MeshBlockChanged;

        bool _begun;

        /// <summary>EditorPrefs key for the test room picked under AIQuest > Simulated Room.</summary>
        public const string EditorRoomKey = "AIQuest.SimRoom";

        public void Begin()
        {
            if (_begun) return;
            _begun = true;
#if UNITY_EDITOR
            string picked = UnityEditor.EditorPrefs.GetString(EditorRoomKey, "");
            if (!string.IsNullOrEmpty(picked)) RoomFile = picked;
#endif
            Debug.Log($"{Tag} loading {RoomFile}");
            StartCoroutine(Load());
        }

        IEnumerator Load()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "rooms", RoomFile);
            string json = null;
            // On Android, StreamingAssets live inside the APK and must be read with a web request.
            if (path.Contains("://"))
            {
                using (var req = UnityWebRequest.Get(path))
                {
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success) json = req.downloadHandler.text;
                    else Debug.LogWarning($"{Tag} could not read {path}: {req.error}");
                }
            }
            else if (File.Exists(path)) json = File.ReadAllText(path);
            else Debug.LogWarning($"{Tag} missing {path}");

            if (string.IsNullOrEmpty(json))
            {
                Status = "no simulated room file";
                yield break;
            }

            var model = JsonUtility.FromJson<RoomModel>(json);
            model.simulated = true;
            model.source = Name;
            model.capturedAtUtc = DateTime.UtcNow.ToString("o");
            foreach (var e in model.entities)
            {
                if (e.rotation == new Quaternion(0f, 0f, 0f, 0f)) e.rotation = Quaternion.identity; // JSON without rotation
                e.raw = "simulated";
            }

            // One box mesh per wall and piece of furniture, for the occluder.
            var cube = BuildUnitCube();
            int blocks = 0;
            foreach (var e in model.entities)
            {
                if (e.shape == "polygon") continue;
                Vector3 size = e.size;
                if (e.shape == "plane") size.z = 0.05f;
                var mesh = Instantiate(cube);
                mesh.name = "SimMesh " + e.label;
                var verts = mesh.vertices;
                for (int i = 0; i < verts.Length; i++) verts[i] = Vector3.Scale(verts[i], size);
                mesh.vertices = verts;
                mesh.RecalculateBounds();
                model.meshBlocks = ++blocks;
                model.meshTriangles += mesh.triangles.Length / 3;
                MeshBlockChanged?.Invoke(new RoomMeshBlock { id = e.id, mesh = mesh, position = e.center, rotation = e.rotation });
            }

            Room = model;
            Status = "room loaded: " + model.Summary();
            Debug.Log($"{Tag} {Status}");
            foreach (var e in model.entities) Debug.Log($"{Tag}   {e}");
            RoomChanged?.Invoke(model);
        }

        static Mesh BuildUnitCube()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var mesh = Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            Destroy(go);
            return mesh;
        }
    }
}

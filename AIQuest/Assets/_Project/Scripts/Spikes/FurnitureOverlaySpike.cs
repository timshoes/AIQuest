using System.Collections;
using System.Linq;
using Ri.AIQuest.Room;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ri.AIQuest.Spikes
{
    /// <summary>
    /// Spike E, clip 2: the largest table gets a tinted "command console" overlay fitted to its box,
    /// which dissolves in, holds, dissolves out, and repeats. The real table stays visible through
    /// the translucent overlay. Lives under the room root (tracking space).
    /// </summary>
    public class FurnitureOverlaySpike : MonoBehaviour
    {
        const string Tag = "[Spike:Overlay]";

        public Material OverlayMaterial;        // shader Ri/Dissolve
        public Color ConsoleColor = new Color(0.1f, 0.85f, 0.9f, 0.55f);
        public Color ScreenColor = new Color(1f, 0.75f, 0.2f, 0.85f);
        public float DissolveSeconds = 1.6f;
        public float HoldSeconds = 4f;
        public float GapSeconds = 2f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

        IRoomProvider _provider;
        GameObject _root;
        MeshRenderer[] _renderers;
        MaterialPropertyBlock[] _blocks;
        Coroutine _loop;
        public string Status { get; private set; } = "waiting for room";

        public void Bind(IRoomProvider provider)
        {
            if (_provider != null) _provider.RoomChanged -= OnRoom;
            _provider = provider;
            _provider.RoomChanged += OnRoom;
            if (_provider.Room != null) OnRoom(_provider.Room);
        }

        void OnDestroy()
        {
            if (_provider != null) _provider.RoomChanged -= OnRoom;
        }

        void OnRoom(RoomModel room)
        {
            var table = room.Largest("TABLE") ?? room.Furniture.Where(f => f.label != "SOFA").OrderByDescending(f => f.Footprint).FirstOrDefault();
            if (table == null)
            {
                Status = "no table in the room data";
                Debug.LogWarning($"{Tag} {Status}");
                return;
            }
            Build(table);
            if (_loop != null) StopCoroutine(_loop);
            _loop = StartCoroutine(Loop());
        }

        void Build(RoomEntity table)
        {
            if (_root != null) Destroy(_root);
            _root = new GameObject("Overlay on " + table.label);
            _root.transform.SetParent(transform, false);
            _root.transform.localPosition = table.center;
            _root.transform.localRotation = table.rotation;

            // A shell slightly bigger than the table, plus a slanted "screen" on top.
            var shell = Part("Console Shell", Vector3.zero, table.size * 1.04f + new Vector3(0.02f, 0.02f, 0.02f), Quaternion.identity, ConsoleColor);
            float top = table.size.y * 0.5f;
            var screenSize = new Vector3(table.size.x * 0.6f, 0.02f, Mathf.Min(table.size.z * 0.5f, 0.35f));
            var screen = Part("Console Screen", new Vector3(0f, top + 0.12f, 0f), screenSize, Quaternion.Euler(-25f, 0f, 0f), ScreenColor);
            _renderers = new[] { shell, screen };
            _blocks = new[] { new MaterialPropertyBlock(), new MaterialPropertyBlock() };
            _blocks[0].SetColor(BaseColorId, ConsoleColor);
            _blocks[1].SetColor(BaseColorId, ScreenColor);
            SetDissolve(1f);
            Debug.Log($"{Tag} overlay fitted to {table}");
        }

        MeshRenderer Part(string name, Vector3 pos, Vector3 scale, Quaternion rot, Color c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_root.transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = OverlayMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return mr;
        }

        void SetDissolve(float d)
        {
            for (int i = 0; i < _renderers.Length; i++)
            {
                _blocks[i].SetFloat(DissolveId, d);
                _renderers[i].SetPropertyBlock(_blocks[i]);
            }
        }

        IEnumerator Loop()
        {
            while (true)
            {
                Status = "table as itself";
                yield return new WaitForSeconds(GapSeconds);
                Status = "transforming into a command console";
                Debug.Log($"{Tag} dissolve in");
                for (float t = 0f; t < DissolveSeconds; t += Time.deltaTime) { SetDissolve(1f - t / DissolveSeconds); yield return null; }
                SetDissolve(0f);
                Status = "command console";
                yield return new WaitForSeconds(HoldSeconds);
                Status = "folding back into a table";
                Debug.Log($"{Tag} dissolve out");
                for (float t = 0f; t < DissolveSeconds; t += Time.deltaTime) { SetDissolve(t / DissolveSeconds); yield return null; }
                SetDissolve(1f);
            }
        }
    }
}

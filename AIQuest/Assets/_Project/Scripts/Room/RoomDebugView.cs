using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Ri.AIQuest.Room
{
    /// <summary>
    /// Draws every room entity as a faint tinted box or panel with its label floating above it, so Tim
    /// can see in the emulator what the room data says and whether it lines up with the real room.
    /// Uses one shared material (shader Ri/Dissolve) tinted per label with a MaterialPropertyBlock.
    /// </summary>
    public class RoomDebugView : MonoBehaviour
    {
        public Material BoxMaterial;
        public bool Visible = true;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
        readonly List<GameObject> _items = new List<GameObject>();
        IRoomProvider _provider;
        Font _font;

        public void Bind(IRoomProvider provider)
        {
            if (_provider != null) _provider.RoomChanged -= Rebuild;
            _provider = provider;
            _provider.RoomChanged += Rebuild;
            if (_provider.Room != null) Rebuild(_provider.Room);
        }

        void OnDestroy()
        {
            if (_provider != null) _provider.RoomChanged -= Rebuild;
        }

        public void SetVisible(bool visible)
        {
            Visible = visible;
            foreach (var go in _items) if (go != null) go.SetActive(visible);
        }

        public static Color ColorFor(string label)
        {
            switch (label)
            {
                case "FLOOR": return new Color(0.3f, 0.6f, 1f, 0.12f);
                case "CEILING": return new Color(0.6f, 0.6f, 0.6f, 0.06f);
                case "WALL": return new Color(0.8f, 0.8f, 0.9f, 0.10f);
                case "DOOR": return new Color(1f, 0.6f, 0.1f, 0.35f);
                case "WINDOW": return new Color(0.4f, 0.9f, 1f, 0.30f);
                case "SOFA": return new Color(0.9f, 0.2f, 0.6f, 0.30f);
                case "TABLE": return new Color(0.2f, 1f, 0.5f, 0.30f);
                case "CHAIR": return new Color(1f, 1f, 0.3f, 0.30f);
                default: return new Color(0.7f, 0.5f, 1f, 0.25f);
            }
        }

        void Rebuild(RoomModel room)
        {
            foreach (var go in _items) if (go != null) Destroy(go);
            _items.Clear();
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            foreach (var e in room.entities)
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = "Debug " + e.label;
                Destroy(box.GetComponent<Collider>());
                box.transform.SetParent(transform, false);
                if (e.shape == "polygon")
                {
                    // Floors and ceilings: drawn flat, whatever the reported rotation (logged separately).
                    box.transform.localPosition = e.center;
                    box.transform.localRotation = Quaternion.identity;
                    box.transform.localScale = new Vector3(Mathf.Max(e.size.x, 0.1f), 0.01f, Mathf.Max(e.size.y, 0.1f));
                }
                else
                {
                    box.transform.localPosition = e.center;
                    box.transform.localRotation = e.rotation;
                    var s = e.size;
                    if (e.shape == "plane") s.z = 0.01f;
                    box.transform.localScale = new Vector3(Mathf.Max(s.x, 0.01f), Mathf.Max(s.y, 0.01f), Mathf.Max(s.z, 0.01f));
                }
                var mr = box.GetComponent<MeshRenderer>();
                mr.sharedMaterial = BoxMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor(BaseColorId, ColorFor(e.label));
                mpb.SetFloat(DissolveId, 0f);
                mr.SetPropertyBlock(mpb);
                box.SetActive(Visible);
                _items.Add(box);

                if (e.shape == "polygon" && e.label == "CEILING") continue;
                var label = MakeLabel($"{e.label}\n{e.size.x:F1} x {e.size.y:F1} x {e.size.z:F1} m",
                    e.center + Vector3.up * (e.shape == "box" ? e.size.y * 0.5f + 0.15f : 0.1f), ColorFor(e.label));
                label.SetActive(Visible);
                _items.Add(label);
            }
        }

        GameObject MakeLabel(string text, Vector3 localPos, Color tint)
        {
            var go = new GameObject("Label", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(400f, 120f);
            rt.localScale = Vector3.one * 0.0015f;
            var t = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
            t.transform.SetParent(go.transform, false);
            ((RectTransform)t.transform).sizeDelta = rt.sizeDelta;
            t.font = _font;
            t.fontSize = 36;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = new Color(Mathf.Lerp(tint.r, 1f, 0.5f), Mathf.Lerp(tint.g, 1f, 0.5f), Mathf.Lerp(tint.b, 1f, 0.5f), 1f);
            t.text = text;
            go.AddComponent<FaceCamera>();
            return go;
        }
    }
}

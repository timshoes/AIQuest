using Ri.AIQuest.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ri.AIQuest.World
{
    /// <summary>
    /// Makes the real room look like night in the headset: the passthrough picture goes dark, and the
    /// phone's light opens a soft pool in it where it lands on the real walls and furniture. Real things
    /// stay readable (<see cref="Darkness"/> is a dimming, never black). The Editor's simulated room is
    /// drawn, not passthrough, so there only the scene's own lights change. [UNVERIFIED on a headset]
    /// </summary>
    public class NightVeil : MonoBehaviour
    {
        const string Tag = "[Night]";

        public Material Material;                       // Ri/Night
        [Range(0f, 0.85f)] public float Darkness = 0.6f;  // the real floor and furniture must stay visible

        MeshRenderer _box;
        MaterialPropertyBlock _block;
        float _level, _target;
        static readonly int DarkId = Shader.PropertyToID("_Dark"), LitId = Shader.PropertyToID("_Lit"),
                            ReachId = Shader.PropertyToID("_Reach"), HitId = Shader.PropertyToID("_Hit");

        /// <summary>The light in the player's hand, or null when it is off.</summary>
        public Light Torch { get; set; }

        public void Show(bool on)
        {
            _target = on ? 1f : 0f;
            Debug.Log($"{Tag} {(on ? $"the real room dims to {1f - Darkness:P0}" : "the real room is back to normal")}");
        }

        void Build()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Night";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * 4f;
            _box = go.GetComponent<MeshRenderer>();
            _box.sharedMaterial = Material;
            _box.shadowCastingMode = ShadowCastingMode.Off;
            _box.receiveShadows = false;
            _block = new MaterialPropertyBlock();
        }

        void LateUpdate()
        {
            _level = Mathf.MoveTowards(_level, _target, Time.deltaTime / 1.5f);
            if (_level <= 0f) { if (_box != null) _box.enabled = false; return; }
            var cam = Camera.main;
            if (cam == null || Material == null) return;
            if (_box == null) Build();
            _box.enabled = true;
            _box.transform.position = cam.transform.position;
            float lit = 0f;
            if (Torch != null && Torch.enabled)
            {
                var ray = new Ray(Torch.transform.position, Torch.transform.forward);
                Vector3 hit = ray.origin + ray.direction * 2.5f;
                float far = 2.5f;
                if (RoomFx.Instance != null && RoomFx.Instance.Trace(ray, out var p, out _, out float d)) { hit = p; far = d; }
                lit = Mathf.Clamp01(1.25f - far / Torch.range);
                _block.SetVector(HitId, hit);
                _block.SetFloat(ReachId, Mathf.Max(0.15f, far * Mathf.Tan(Torch.spotAngle * 0.5f * Mathf.Deg2Rad)));
            }
            _block.SetFloat(DarkId, Darkness * _level);
            _block.SetFloat(LitId, lit);
            _box.SetPropertyBlock(_block);
        }
    }
}

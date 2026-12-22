using Ri.AIQuest.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ri.AIQuest.Combat
{
    /// <summary>
    /// Hand to hand: a fast hand (controller or tracked hand) moving into an infiltrator lands a
    /// punch. Each enemy can be hit at most every 0.4 s. In the Editor, F punches the nearest
    /// infiltrator within reach.
    /// </summary>
    public class MeleeHands : MonoBehaviour
    {
        const string Tag = "[Combat]";
        public float MinSpeed = 1.6f;
        public float Radius = 0.1f;
        public float EditorReach = 2.1f;
        public AudioClip PunchClip;

        readonly Collider[] _hits = new Collider[8];
        AudioSource _audio;
        InputAction _key;
        Infiltrator _last;
        float _lastAt;

        void Awake()
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.spatialBlend = 0f;
            if (PunchClip == null) PunchClip = Story.ProceduralSfx.Punch();
            _key = new InputAction(binding: "<Keyboard>/f", type: InputActionType.Button);
            _key.Enable();
        }

        void OnDestroy() => _key?.Dispose();

        void Update()
        {
            var grab = GrabInput.Instance;
            if (grab != null && XRRig.XRActive)
            {
                for (int i = 0; i < 2; i++)
                {
                    var h = (Hand)i;
                    Vector3 v = grab.Velocity(h);
                    if (v.magnitude < MinSpeed) continue;
                    int n = Physics.OverlapSphereNonAlloc(grab.Anchor(h).position, Radius, _hits, ~0, QueryTriggerInteraction.Collide);
                    for (int k = 0; k < n; k++)
                    {
                        var inf = _hits[k].GetComponentInParent<Infiltrator>();
                        if (inf == null) continue;
                        Land(inf, v, h);
                        break;
                    }
                }
            }
            if (_key.WasPressedThisFrame()) EditorPunch();
        }

        void EditorPunch()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Infiltrator best = null;
            float bestD = EditorReach;
            foreach (var inf in FindObjectsByType<Infiltrator>(FindObjectsSortMode.None))
            {
                if (inf.Dead) continue;
                float d = Vector3.Distance(cam.transform.position, inf.transform.position + Vector3.up * 1.2f);
                if (d < bestD) { bestD = d; best = inf; }
            }
            if (best != null) Land(best, cam.transform.forward * 3f, Hand.Right);
        }

        void Land(Infiltrator inf, Vector3 velocity, Hand hand)
        {
            if (inf == _last && Time.time - _lastAt < 0.4f) return;
            _last = inf;
            _lastAt = Time.time;
            if (PunchClip != null) _audio.PlayOneShot(PunchClip, 0.9f);
            Haptics.Pulse(hand, 0.9f, 0.08f);
            inf.Hit(1, $"punch ({hand}, {velocity.magnitude:F1} m/s)", velocity);
            Debug.Log($"{Tag} punch landed");
        }
    }
}

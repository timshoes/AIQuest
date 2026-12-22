using System.Linq;
using Ri.AIQuest.Core;
using Ri.AIQuest.Hands;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ri.AIQuest.Combat
{
    /// <summary>
    /// Hand to hand. Headset: a fast hand into an infiltrator is a punch, and where it lands counts;
    /// grip (or pinch) on him takes hold, moving the hand pulls him, a quick release throws him; a hand
    /// in front of the face blocks his punches. The gun hand can hit but not grab.
    /// Editor: F punches (at whatever the camera looks at), hold R to grab and let go to throw, hold Space to block.
    /// </summary>
    public class MeleeHands : MonoBehaviour
    {
        const string Tag = "[Combat]";
        public float MinSpeed = 1.6f;
        public float Radius = 0.1f;
        public float GrabRadius = 0.16f;
        public float EditorReach = 2.1f;
        public AudioClip PunchClip;

        static MeleeHands s_Instance;
        readonly Collider[] _hits = new Collider[24];
        readonly Infiltrator[] _held = new Infiltrator[2];
        AudioSource _audio;
        InputAction _punchKey, _grabKey, _blockKey;
        Gun _gun;
        Transform _editorHand;
        Infiltrator _last;
        float _lastAt;

        void Awake()
        {
            s_Instance = this;
            _gun = GetComponent<Gun>();
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.spatialBlend = 0f;
            if (PunchClip == null) PunchClip = Story.ProceduralSfx.Punch();
            _punchKey = Key("<Keyboard>/f");
            _grabKey = Key("<Keyboard>/r");
            _blockKey = Key("<Keyboard>/space");
        }

        static InputAction Key(string binding)
        {
            var a = new InputAction(binding: binding, type: InputActionType.Button);
            a.Enable();
            return a;
        }

        void OnDestroy()
        {
            _punchKey?.Dispose();
            _grabKey?.Dispose();
            _blockKey?.Dispose();
        }

        /// <summary>Is one of the player's hands in the way of a punch landing here (world space)?</summary>
        public static bool Guarding(Vector3 at)
        {
            if (s_Instance == null) return false;
            if (!XRRig.XRActive) return s_Instance._blockKey.IsPressed();
            var grab = GrabInput.Instance;
            if (grab == null) return false;
            for (int i = 0; i < 2; i++)
                if (Vector3.Distance(grab.Anchor((Hand)i).position, at) < 0.28f) { Haptics.Pulse((Hand)i, 0.9f, 0.1f); return true; }
            return false;
        }

        /// <summary>Does this hand have hold of an infiltrator?</summary>
        public static bool Holding(Hand h) => s_Instance != null && s_Instance._held[(int)h] != null;
        /// <summary>Editor: Space is down.</summary>
        public static bool DesktopBlocking => s_Instance != null && s_Instance._blockKey.IsPressed();

        void Update()
        {
            var grab = GrabInput.Instance;
            if (grab != null && XRRig.XRActive) for (int i = 0; i < 2; i++) HandUpdate(grab, (Hand)i);
            if (!XRRig.XRActive) EditorUpdate();
        }

        void HandUpdate(GrabInput grab, Hand h)
        {
            int i = (int)h;
            Transform hand = grab.Anchor(h);
            Vector3 v = grab.Velocity(h);
            if (_held[i] != null)
            {
                if (!_held[i].Held) _held[i] = null;                       // he got free, or fell
                else
                {
                    if (!grab.IsGrabbing(h)) { _held[i].Release(v); _held[i] = null; }
                    return;                                                // the hand that holds doesn't punch
                }
            }
            bool wantsGrab = grab.GrabStarted(h) && !(h == Hand.Right && _gun != null && _gun.Armed);
            if (v.magnitude < 0.9f && !wantsGrab) return;

            if (wantsGrab)
            {
                var zone = Touching(hand.position, GrabRadius, false);
                if (zone != null && zone.Owner.Grab(hand))
                {
                    _held[i] = zone.Owner;
                    Haptics.Pulse(h, 0.7f, 0.08f);
                    return;
                }
            }
            // He sees it coming a little before it lands.
            var near = Touching(hand.position + v.normalized * 0.35f, 0.3f, false);
            if (near != null && v.magnitude > 1.1f) near.Owner.SeePunch();
            if (v.magnitude < MinSpeed) return;
            var hit = Touching(hand.position, Radius, true);
            if (hit != null) Land(hit.Owner, hit.Region, hand.position, v, h);
        }

        /// <summary>The body part at a point. The head wins over the torso, and raised arms over both.</summary>
        HitZone Touching(Vector3 at, float radius, bool punch)
        {
            int n = Physics.OverlapSphereNonAlloc(at, radius, _hits, ~0, QueryTriggerInteraction.Collide);
            HitZone best = null;
            int bestRank = -1;
            for (int k = 0; k < n; k++)
            {
                var zone = _hits[k].GetComponent<HitZone>();
                if (zone == null || zone.Owner == null || zone.Owner.Dead) continue;
                int rank = zone.Region == "head" ? 2 : zone.Region == "torso" ? 1 : zone.Region.StartsWith("arm") ? (punch && zone.Owner.Blocking ? 3 : 0) : 0;
                if (rank > bestRank) { bestRank = rank; best = zone; }
            }
            return best;
        }

        // ------------------------------------------------------------------ Editor

        void EditorUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (_editorHand == null)
            {
                _editorHand = new GameObject("Editor Hand").transform;
                _editorHand.SetParent(cam.transform, false);
                _editorHand.localPosition = new Vector3(-0.1f, -0.25f, 0.75f);
            }
            if (_held[0] != null && !_held[0].Held) _held[0] = null;
            if (_grabKey.WasPressedThisFrame() && _held[0] == null)
            {
                var inf = Nearest(cam.transform);
                if (inf != null && inf.Grab(_editorHand)) _held[0] = inf;
            }
            if (_grabKey.WasReleasedThisFrame() && _held[0] != null)
            {
                _held[0].Release(cam.transform.forward * 2f);
                _held[0] = null;
            }
            if (_punchKey.WasPressedThisFrame())
            {
                var inf = Nearest(cam.transform);
                PlayerHands.ShowPunch(inf != null ? inf.transform.position + Vector3.up * 1.2f : cam.transform.position + cam.transform.forward);
                if (inf == null) return;
                inf.SeePunch();
                // Look at his head to punch his head.
                string region = "torso";
                Vector3 at = inf.transform.position + Vector3.up * 1.2f;
                foreach (var hit in Physics.RaycastAll(cam.transform.position, cam.transform.forward, EditorReach + 0.6f, ~0, QueryTriggerInteraction.Collide).OrderByDescending(x => x.distance))
                {
                    var zone = hit.collider.GetComponent<HitZone>();
                    if (zone != null && zone.Owner == inf) { region = zone.Region; at = hit.point; }
                }
                PlayerHands.ShowPunch(at);
                Land(inf, region, at, cam.transform.forward * 2.5f, Hand.Right);
            }
        }

        Infiltrator Nearest(Transform cam)
        {
            Infiltrator best = null;
            float bestD = EditorReach;
            foreach (var inf in FindObjectsByType<Infiltrator>(FindObjectsSortMode.None))
            {
                if (inf.Dead) continue;
                Vector3 d = inf.transform.position + Vector3.up * 1.2f - cam.position;
                if (d.magnitude < bestD && Vector3.Dot(d.normalized, cam.forward) > 0.3f) { bestD = d.magnitude; best = inf; }
            }
            return best;
        }

        void Land(Infiltrator inf, string region, Vector3 at, Vector3 velocity, Hand hand)
        {
            if (inf == _last && Time.time - _lastAt < 0.4f) return;
            _last = inf;
            _lastAt = Time.time;
            if (PunchClip != null) _audio.PlayOneShot(PunchClip, inf.Blocking ? 0.4f : 0.9f);
            Haptics.Pulse(hand, 0.9f, 0.08f);
            Debug.Log($"{Tag} punch ({hand}, {velocity.magnitude:F1} m/s) at the {region}");
            inf.Hit("punch", region, velocity, at, Mathf.Clamp(velocity.magnitude / 2.5f, 0.8f, 1.6f));
        }
    }
}

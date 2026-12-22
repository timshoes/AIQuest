using Ri.AIQuest.Core;
using Ri.AIQuest.Story;
using Ri.AIQuest.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ri.AIQuest.Combat
{
    /// <summary>
    /// The pistol in the player's right hand: the right controller becomes the gun once picked up.
    /// Right trigger fires (Editor: left mouse, aiming with the mouse). Hitscan along the barrel;
    /// where it hits decides what happens (<see cref="HitZone"/>); enemy tracers can be shot down. Muzzle flash, tracer line, sound,
    /// rumble. Does not fire while the pointer is on a button (so the phone stays usable).
    /// </summary>
    public class Gun : MonoBehaviour
    {
        const string Tag = "[Combat]";

        public float FireInterval = 0.22f;
        public float Range = 25f;
        public Material FlashMaterial;    // Ri/SoftParticle additive
        public Material TracerMaterial;
        public AudioClip ShotClip;

        public bool Armed { get; private set; }
        public int Shots { get; private set; }

        Transform _hand;
        GameObject _model;
        Transform _muzzle;
        LineRenderer _line;
        AudioSource _audio;
        InputAction _trigger;
        float _next, _lineOff;

        void Awake()
        {
            _trigger = new InputAction("Fire", InputActionType.Button);
            _trigger.AddBinding("<XRController>{RightHand}/triggerPressed");
            _trigger.AddBinding("<Mouse>/leftButton");
            _trigger.Enable();
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.spatialBlend = 0f;
            _audio.playOnAwake = false;
            if (ShotClip == null) ShotClip = ProceduralSfx.Gunshot();
        }

        void OnDestroy() => _trigger?.Dispose();

        /// <summary>Put the gun model in the hand. In the Editor the "hand" is the camera.</summary>
        public void Arm(GameObject gunModel, Transform hand, bool xr)
        {
            _hand = hand;
            _model = gunModel;
            gunModel.transform.SetParent(hand, false);
            gunModel.transform.localPosition = xr ? new Vector3(0f, -0.03f, 0.02f) : new Vector3(0.16f, -0.17f, 0.38f);
            gunModel.transform.localRotation = Quaternion.identity;
            foreach (var c in gunModel.GetComponentsInChildren<Collider>()) Destroy(c);
            var found = gunModel.GetComponentsInChildren<Transform>();
            foreach (var t in found) if (t.name == "Muzzle") _muzzle = t;
            if (_muzzle == null) _muzzle = gunModel.transform;

            _line = GetComponent<LineRenderer>();
            if (_line == null) _line = gameObject.AddComponent<LineRenderer>();   // only one allowed: arming twice reuses it
            _line.positionCount = 2;
            _line.widthMultiplier = 0.008f;
            _line.sharedMaterial = TracerMaterial;
            _line.useWorldSpace = true;
            _line.enabled = false;
            _line.startColor = new Color(1f, 0.85f, 0.5f, 0.9f);
            _line.endColor = new Color(1f, 0.85f, 0.5f, 0f);
            Armed = true;
            Debug.Log($"{Tag} armed ({(xr ? "right controller" : "Editor camera")})");
        }

        /// <summary>Take the holstered gun out again. False if there never was one (Editor skips): arm a new one.</summary>
        public bool Draw()
        {
            if (Armed) return true;
            if (_model == null) return false;
            _model.SetActive(true);
            Armed = true;
            Debug.Log($"{Tag} drawn");
            return true;
        }

        /// <summary>Put the gun away (Tokyo: it travels in the case). The controller is a hand again.</summary>
        public void Holster()
        {
            if (!Armed) return;
            Armed = false;
            if (_model != null) _model.SetActive(false);
            if (_line != null) _line.enabled = false;
            Debug.Log($"{Tag} holstered");
        }

        void Update()
        {
            if (_line != null && _line.enabled && Time.time > _lineOff) _line.enabled = false;
            if (!Armed || !_trigger.WasPressedThisFrame() || Time.time < _next) return;
            if (ChoicePointer.Hovering) return;   // pointing at a button: the pointer handles it
            _next = Time.time + FireInterval;
            Fire();
        }

        void Fire()
        {
            Shots++;
            bool xr = XRRig.XRActive;
            Ray ray;
            if (xr || Mouse.current == null || Camera.main == null) ray = new Ray(_muzzle.position, _muzzle.forward);
            else ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());

            Vector3 end = ray.origin + ray.direction * Range;
            foreach (var other in FindObjectsByType<Infiltrator>(FindObjectsSortMode.None)) other.Whizz(ray);
            if (Physics.Raycast(ray, out var hit, Range, ~0, QueryTriggerInteraction.Collide))
            {
                end = hit.point;
                var zone = hit.collider.GetComponent<HitZone>();
                var shot = hit.collider.GetComponent<Projectile>();
                if (zone != null)
                {
                    if (zone.Owner.Shielded(ray, hit.distance)) Debug.Log($"{Tag} shot stopped by the furniture he is behind");
                    else zone.Owner.Hit("gunshot", zone.Region, ray.direction, hit.point, 1f);
                }
                else if (shot != null) { shot.Intercept(); Debug.Log($"{Tag} tracer shot down"); }
                WallBreacher.Burst(hit.point, FlashMaterial, 5, 0.15f, 0.03f, 0.08f, new Color(1f, 0.8f, 0.4f, 1f), 1.5f, 0.01f);
            }
            if (ShotClip != null) _audio.PlayOneShot(ShotClip, 0.7f);
            WallBreacher.Burst(_muzzle.position, FlashMaterial, 3, 0.06f, 0.06f, 0.12f, new Color(1f, 0.75f, 0.35f, 1f), 0.2f, 0.005f);
            _line.SetPosition(0, _muzzle.position);
            _line.SetPosition(1, end);
            _line.enabled = true;
            _lineOff = Time.time + 0.04f;
            Haptics.Pulse(Hand.Right, 0.7f, 0.06f);
        }
    }
}

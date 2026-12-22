using Ri.AIQuest.Core;
using Ri.AIQuest.Hands;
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
    /// rumble, kick, a flash of light and a casing. What it hits in the real room keeps a mark (<see cref="RoomFx"/>). Does not fire while the pointer is on a button (so the phone stays usable).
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
        Light _flash;
        Vector3 _restPos;
        float _next, _lineOff, _kick;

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
            // The runtime's aim direction, with the grip in the middle of the closed hand.
            if (xr && GrabInput.Instance != null) hand = GrabInput.Instance.Mount(Hand.Right);
            _hand = hand;
            _model = gunModel;
            gunModel.transform.SetParent(hand, false);
            _restPos = xr ? new Vector3(0f, 0.012f, 0f) : new Vector3(0.16f, -0.17f, 0.38f);
            gunModel.transform.localPosition = _restPos;
            gunModel.transform.localRotation = Quaternion.identity;
            foreach (var c in gunModel.GetComponentsInChildren<Collider>()) Destroy(c);
            var found = gunModel.GetComponentsInChildren<Transform>();
            foreach (var t in found) if (t.name == "Muzzle") _muzzle = t;
            if (_muzzle == null) _muzzle = gunModel.transform;

            if (_flash == null)
            {
                _flash = new GameObject("Muzzle Light").AddComponent<Light>();
                _flash.type = LightType.Point;
                _flash.color = new Color(1f, 0.78f, 0.45f);
                _flash.range = 4f;
                _flash.shadows = LightShadows.None;
            }
            _flash.transform.SetParent(_muzzle, false);
            _flash.enabled = false;
            PlayerHands.HoldGun(Hand.Right, gunModel.transform);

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
            PlayerHands.HoldGun(Hand.Right, _model.transform);
            Armed = true;
            Debug.Log($"{Tag} drawn");
            return true;
        }

        /// <summary>Put the gun away (Tokyo: it travels in the case). The controller is a hand again.</summary>
        public void Holster()
        {
            if (!Armed) return;
            Armed = false;
            if (_model != null)
            {
                PlayerHands.LetGo(Hand.Right, _model.transform);
                _model.SetActive(false);
            }
            if (_flash != null) _flash.enabled = false;
            if (_line != null) _line.enabled = false;
            Debug.Log($"{Tag} holstered");
        }

        void Update()
        {
            if (_line != null && _line.enabled && Time.time > _lineOff) { _line.enabled = false; _flash.enabled = false; }
            if (Armed) Kick();
            if (!Armed || !_trigger.WasPressedThisFrame() || Time.time < _next) return;
            if (ChoicePointer.Hovering) return;   // pointing at a button: the pointer handles it
            _next = Time.time + FireInterval;
            Fire();
        }

        /// <summary>The gun jumps back and up with each shot and settles. In the Editor it also points at the mouse.</summary>
        void Kick()
        {
            _kick = Mathf.MoveTowards(_kick, 0f, Time.deltaTime * Mathf.Lerp(3f, 9f, _kick));
            Quaternion aim = Quaternion.identity;
            if (!XRRig.XRActive && Mouse.current != null && Camera.main != null)
            {
                var ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
                Vector3 to = _hand.InverseTransformPoint(ray.origin + ray.direction * 5f) - _restPos;
                if (to.z > 0.5f) aim = Quaternion.LookRotation(to);
            }
            _model.transform.localRotation = aim * Quaternion.Euler(-9f * _kick, 0f, 0f);
            _model.transform.localPosition = _restPos + aim * new Vector3(0f, 0.006f, -0.028f) * _kick;
        }

        Ray AimRay() => XRRig.XRActive || Mouse.current == null || Camera.main == null
            ? new Ray(_muzzle.position, _muzzle.forward)
            : Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());

        /// <summary>Is the drawn gun aimed within <paramref name="within"/> metres of a point? Not while pointing at a button.</summary>
        public bool PointsAt(Vector3 world, float within)
        {
            if (!Armed || _muzzle == null || ChoicePointer.Hovering) return false;
            var ray = AimRay();
            Vector3 to = world - ray.origin;
            float along = Vector3.Dot(to, ray.direction);
            return along > 0f && (to - ray.direction * along).magnitude < within;
        }

        void Fire()
        {
            Shots++;
            Ray ray = AimRay();

            Vector3 end = ray.origin + ray.direction * Range;
            // The shot comes from where the barrel pointed, before the kick.
            var fx = RoomFx.Instance;
            Vector3 surface = Vector3.zero, normal = Vector3.up;
            float wall = float.MaxValue;
            bool real = fx != null && fx.Trace(ray, out surface, out normal, out wall) && wall < Range;
            foreach (var other in FindObjectsByType<Infiltrator>(FindObjectsSortMode.None)) other.Whizz(ray);
            if (Physics.Raycast(ray, out var hit, Range, ~0, QueryTriggerInteraction.Collide))
            {
                real = false;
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
            if (real)
            {
                end = surface;
                fx.Impact(surface, normal);
            }
            if (fx != null) fx.Eject(_model.transform.TransformPoint(new Vector3(0.015f, 0.045f, 0.03f)), _model.transform.rotation * new Vector3(Random.Range(0.9f, 1.4f), Random.Range(1.2f, 1.8f), Random.Range(-0.4f, 0.1f)));
            _kick = 1f;
            _flash.intensity = 2.5f;
            _flash.enabled = true;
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

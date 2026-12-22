using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ri.AIQuest.Core;
using Ri.AIQuest.Room;
using UnityEngine;

namespace Ri.AIQuest.Combat
{
    /// <summary>
    /// One infiltrator. Comes in through an opening, then:
    /// - a "gunner" runs bent over from cover to cover, hides, leans or stands out, raises the gun, fires
    ///   slow visible tracers and ducks back. Bullets close by keep him down. Reach him and he fights by hand;
    /// - a "melee" fighter walks up with his fists raised, circles, and throws jabs, crosses and hooks. He
    ///   blocks, and hits back.
    /// Where a hit lands matters: head, torso, each arm and each leg react differently. He can be grabbed,
    /// pulled about and thrown, and works himself free. A fallen body stays until the scene changes.
    ///
    /// Safety rules (brief): never runs at the player, stands about StopDistance away (one short step in to
    /// punch), every attack is shown first. Positions are local to the room root. Movement itself is in
    /// <see cref="BodyMotion"/>, falling in <see cref="BodyFall"/>.
    /// </summary>
    public partial class Infiltrator : MonoBehaviour
    {
        const string Tag = "[Combat]";

        public string Role = "gunner";
        [Header("Damage (out of Health)")]
        public float Health = 100f;
        public float TorsoShot = 34f, ArmShot = 20f, LegShot = 25f;   // a headshot always ends it
        public float HeadPunch = 30f, BodyPunch = 18f, ArmPunch = 5f, ThrowDamage = 12f;
        [Header("Movement")]
        public float RunSpeed = 1.8f;
        public float WalkSpeed = 1.0f;
        public float StopDistance = 1.5f;
        public float PunchStep = 0.3f;        // how far inside StopDistance a punch may carry him
        [Header("Attacks")]
        public float WindUp = 0.9f;           // the warning before a shot
        public float PunchWindUp = 0.65f;
        public float PunchReach = 1.4f;        // he punches from about 1.2 m, so his fist stops short of the player
        [Header("Held")]
        public float HoldSeconds = 2.2f;      // before he breaks free
        [Header("The one who doesn't fire (see InfiltrationDirector.TenthWave)")]
        public bool HoldsFire;
        public float LeaveSeconds = 12f;
        public Material TapeMaterial;         // a strip of tape round his left upper arm
        public Func<Infiltrator, Vector3, KeyValuePair<Vector3, Vector3>> WayOut;   // player's feet -> inside and outside of an opening
        [Header("One who only looks in (see InfiltrationDirector.LookIn)")]
        public float WatchSeconds;
        public Vector3 EnterTo;               // where he comes in to if he notices the player
        public Light Torch;                   // on his gun
        public Func<bool> Noise;              // did the player just make a sound?
        public bool Alerted { get; private set; }
        public Material ProjectileMaterial;
        public AudioClip HitClip, FireClip, SwingClip, WarnClip, StepClip;

        public bool Dead { get; private set; }
        public bool Held => _hand != null;
        public HidingSpot CoverSpot { get; private set; }
        public Vector3 Feet => _motion.Root;
        public event Action<Infiltrator> Died;
        /// <summary>He has gone (or his time is up): he no longer counts as standing. Raised once.</summary>
        public event Action<Infiltrator> Left;
        /// <summary>Middle of the chest, in world space, and whether the fallen body has come to rest.</summary>
        public Vector3 ChestPosition => _space.TransformPoint(Dead && _fall != null ? _fall.Pose.P[J.Chest] : _motion.Pose.P[J.Chest]);
        public bool AtRest => Dead && _fall != null && _fall.Settled;
        public event Action<string> WasHit;       // "headshot", "gunshot" or "punch"

        Transform _space;          // room root
        FightField _field;
        Vector3 _inside;
        bool _entered;
        BodyRig _rig;
        BodyMotion _motion;
        BodyFall _fall;
        HitZones _zones;
        Transform _gun, _muzzle, _visor, _warning;
        AudioSource _audio;
        MaterialPropertyBlock _block;
        Vector3 _wish, _thrown, _gunFall;
        readonly Vector3[] _was = new Vector3[J.Count], _speed = new Vector3[J.Count];
        bool _stepIn, _gunDown;
        float _warn, _blockUntil, _nextBlock, _lowUntil, _clutchUntil;
        Transform _hand;           // the player's, while holding him
        Vector3 _handFrom;
        float _freeAt;
        readonly Transform[] _shadows = new Transform[3];
        static readonly int ColourId = Shader.PropertyToID("_BaseColor");
        static readonly Color VisorRest = new Color(0.8f, 0.1f, 0.05f), VisorHot = new Color(1f, 0.9f, 0.6f);

        public void Init(Transform space, Vector3 outside, Vector3 inside, HidingSpot cover, string role, BodyRig rig, GameObject gun, FightField field)
        {
            _space = space;
            _inside = inside;
            CoverSpot = cover;
            Role = role;
            _rig = rig;
            _field = field;
            foreach (var a in GetComponentsInChildren<Animator>()) a.enabled = false;   // the code moves the bones
            _motion = new BodyMotion(rig.Size)
            {
                Root = outside,
                Yaw = Heading(inside - outside, 0f),
                HasGun = role == "gunner" && gun != null,
                AimAt = inside + Vector3.up * 1.5f,
            };
            if (gun != null)
            {
                _gun = gun.transform;
                _gun.gameObject.SetActive(_motion.HasGun);
                _muzzle = gun.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Muzzle") ?? _gun;
            }
            _visor = GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Visor");
            _block = new MaterialPropertyBlock();
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.spatialBlend = 1f;
            _audio.minDistance = 1f;
            _audio.maxDistance = 14f;
            _audio.rolloffMode = AudioRolloffMode.Linear;
            _audio.dopplerLevel = 0f;

            // The warning light: at the muzzle before a shot, at the fist before a punch.
            var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            glow.name = "Warning";
            Destroy(glow.GetComponent<Collider>());
            glow.transform.SetParent(transform, false);
            var r = glow.GetComponent<MeshRenderer>();
            r.sharedMaterial = ProjectileMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _warning = glow.transform;
            glow.SetActive(false);

            if (TapeMaterial != null)
            {
                var tape = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tape.name = "Red Tape";
                Destroy(tape.GetComponent<Collider>());
                tape.transform.SetParent(transform, false);
                tape.transform.localScale = new Vector3(0.176f, 0.024f, 0.176f);   // just wider than the model's sleeve, 5 cm tall
                tape.GetComponent<MeshRenderer>().sharedMaterial = TapeMaterial;
                _tape = tape.transform;
            }

            _zones = new HitZones(this);
            for (int i = 0; i < 3 && RoomFx.Instance != null; i++) _shadows[i] = RoomFx.Instance.NewShadow();
            Move(1f / 72f);
            StartCoroutine(Fight());
        }

        // ------------------------------------------------------------------ where things are

        Vector3 PlayerHead => _space.InverseTransformPoint(PlayerHealth.Instance != null ? PlayerHealth.Instance.HeadPosition : Vector3.zero);
        /// <summary>The player's place on the floor.</summary>
        Vector3 PlayerFeet { get { var p = PlayerHead; p.y = _inside.y; return p; } }
        float Distance => RoomGeometry.Flat(PlayerFeet - _motion.Root).magnitude;
        Vector3 ToPlayer => RoomGeometry.DirOr(PlayerFeet - _motion.Root, Quaternion.Euler(0f, _motion.Yaw, 0f) * Vector3.forward);
        static float Heading(Vector3 d, float or) => RoomGeometry.Flat(d).sqrMagnitude > 1e-4f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : or;
        float Pace => _motion.HurtLegL || _motion.HurtLegR ? 0.5f : 1f;

        // ------------------------------------------------------------------ every frame: body, gun, light

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || _motion == null) return;
            if (Dead) { Fall(dt); return; }
            Move(dt);
        }

        void Move(float dt)
        {
            // Speed: the wish, eased, plus any shove, less whatever would take him into someone.
            _thrown = Vector3.MoveTowards(_thrown, Vector3.zero, 4.5f * dt);
            Vector3 want = _wish * Pace;
            foreach (var other in _field.Standing)
            {
                if (other == this || other == null) continue;
                Vector3 away = RoomGeometry.Flat(_motion.Root - other.Feet);
                if (away.magnitude < 0.6f) want += RoomGeometry.DirOr(away, Vector3.right) * (0.6f - away.magnitude) * 2.5f;
            }
            Vector3 v = Vector3.MoveTowards(_motion.Velocity - _thrownLast, want, 6f * dt) + _thrown;
            Vector3 to = ToPlayer;
            float near = Held ? 0.55f : _stepIn ? StopDistance - PunchStep : StopDistance;
            float closing = Vector3.Dot(v, to);
            if (closing > 0f && Distance - closing * dt < near) v -= to * closing;
            if (!Held && Distance < 0.5f) v = -to * 0.9f;                 // the player walked into him: give way
            _thrownLast = _thrown;
            // In the room nobody is pushed into furniture. On the way in he climbs over what stands under the window.
            float here = _field.Fall.Height(_motion.Root), next = _field.Fall.Height(_motion.Root + v * dt);
            if (_entered && !_leaving && next > here + 0.05f) { v = Vector3.zero; _thrown = Vector3.zero; _thrownLast = Vector3.zero; next = here; }
            _motion.Velocity = v;
            _motion.Root += v * dt;
            _motion.Root.y = Mathf.MoveTowards(_motion.Root.y, _inside.y + next, 2.4f * dt);

            _motion.Block = Time.time < _blockUntil ? 1f : 0f;
            _motion.Clutch = Time.time < _clutchUntil || _handUp ? 1f : 0f;
            if (_handUp && Time.time >= _clutchUntil)   // the open left hand, held out where it can be seen
                _motion.ClutchAt = _motion.Pose.P[J.Chest] + Quaternion.Euler(0f, _motion.Yaw, 0f) * new Vector3(-0.3f, 0.02f, 0.4f);
            if (_motion.Clutch > 0f) _motion.ClutchWith = -1;
            VisitPose();
            float over = 0f;
            foreach (var p in _field.Fallen) if (RoomGeometry.Flat(p - _motion.Root).sqrMagnitude < 0.5f * 0.5f) over = 1f;
            _motion.StepOver = Mathf.MoveTowards(_motion.StepOver, over, 5f * dt);
            _motion.Step(dt);
            if (_motion.Landed > 0f && StepClip != null) _audio.PlayOneShot(StepClip, _motion.Landed * (_motion.Crouch > 0.6f ? 0.25f : 0.6f));
            for (int i = 0; i < J.Count; i++)
            {
                _speed[i] = (_motion.Pose.P[i] - _was[i]) / dt;
                _was[i] = _motion.Pose.P[i];
            }
            transform.localPosition = _motion.Root;
            transform.localRotation = Quaternion.Euler(0f, _motion.Yaw, 0f);
            _rig.Apply(_motion.Pose, _space);
            Wrap(_motion.Pose);
            _zones.Follow(_motion.Pose, _space);

            if (_motion.HasGun && _gun != null)
            {
                var hand = _motion.GunInLeft ? _rig.HandL : _rig.HandR;
                Vector3 dir = _space.TransformDirection(_motion.GunDir);
                _gun.rotation = Quaternion.LookRotation(dir, Vector3.up);
                _gun.position = hand.position + dir * 0.07f;
                if (Torch != null) Torch.transform.SetPositionAndRotation(_muzzle.position, _gun.rotation);
            }
            bool warn = _warn > 0f;
            if (_warning.gameObject.activeSelf != warn) _warning.gameObject.SetActive(warn);
            if (warn)
            {
                _warning.position = _motion.StrikeHand >= 0 || _muzzle == null
                    ? _space.TransformPoint(_motion.Pose.P[_motion.StrikeHand == 0 ? J.HaL : J.HaR]) : _muzzle.position;
                _warning.localScale = Vector3.one * Mathf.Lerp(0.02f, 0.07f, _warn);
            }
            // Close to the feet the floor is darkest; the hips throw a wide, faint shadow.
            Shade(0, _motion.Pose.P[J.FtL], 0.42f, 0.24f);
            Shade(1, _motion.Pose.P[J.FtR], 0.42f, 0.24f);
            Shade(2, _motion.Pose.P[J.Hips], 1.05f, 1.3f);
            if (_visor != null) Tint(_visor, Color.Lerp(VisorRest, VisorHot, _warn));
        }
        Vector3 _thrownLast;

        void Fall(float dt)
        {
            if (!_fall.Settled)
            {
                _fall.Step(dt);
                _rig.Apply(_fall.Pose, _space);
                Wrap(_fall.Pose);
                var p = _fall.Pose.P;
                Shade(0, p[J.Chest], 0.85f, 0.6f);
                Shade(1, (p[J.KnL] + p[J.KnR]) * 0.5f, 0.8f, 0.6f);
                Shade(2, p[J.Hips], 1.0f, 0.6f);
                if (_fall.Settled) { _field.Fallen.Add(p[J.Chest]); _field.Fallen.Add(p[J.Hips]); }
            }
            if (!_gunDown) DropGun(dt);
            if (_fall.Settled && _gunDown) enabled = false;   // lies there, costing nothing
        }

        /// <summary>A soft shadow under a point of the body: smaller the higher the point is, gone above <paramref name="reach"/>.</summary>
        void Shade(int i, Vector3 above, float size, float reach)
        {
            var t = _shadows[i];
            if (t == null) return;
            float ground = _inside.y + _field.Fall.Height(above);
            float k = 1f - Mathf.Clamp01((above.y - ground) / reach) * 0.75f;
            bool show = _entered && above.y - ground < reach * 1.2f;
            if (t.gameObject.activeSelf != show) t.gameObject.SetActive(show);
            if (!show) return;
            t.localPosition = new Vector3(above.x, ground + 0.013f + i * 0.001f, above.z);
            t.localScale = new Vector3(size * k, size * k, 1f);
        }

        void OnDestroy()
        {
            foreach (var t in _shadows) if (t != null) Destroy(t.gameObject);
        }

        Transform _tape;

        /// <summary>Keeps the tape round the middle of the left upper arm.</summary>
        void Wrap(BodyPose pose)
        {
            if (_tape == null) return;
            Vector3 a = _space.TransformPoint(pose.P[J.ShL]), b = _space.TransformPoint(pose.P[J.ElL]);
            _tape.SetPositionAndRotation(Vector3.Lerp(a, b, 0.55f), Quaternion.FromToRotation(Vector3.up, b - a));
        }

        void DropGun(float dt)
        {
            if (_gun == null || !_gun.gameObject.activeSelf) { _gunDown = true; return; }
            _gunFall += Vector3.down * (9.81f * dt);
            Vector3 p = _space.InverseTransformPoint(_gun.position) + _gunFall * dt;
            float floor = _inside.y + 0.02f;
            Vector3 flat = RoomGeometry.DirOr(_space.InverseTransformDirection(_gun.forward), Vector3.forward);
            Quaternion onSide = _space.rotation * Quaternion.LookRotation(flat, Vector3.up) * Quaternion.Euler(0f, 0f, 90f);
            _gun.rotation = Quaternion.Slerp(_gun.rotation, onSide, 8f * dt);
            if (p.y <= floor) { p.y = floor; _gunDown = true; _gun.rotation = onSide; }
            _gun.position = _space.TransformPoint(p);
        }

        void Tint(Transform t, Color c)
        {
            var r = t.GetComponent<Renderer>();
            if (r == null) return;
            r.GetPropertyBlock(_block);
            _block.SetColor(ColourId, c);
            r.SetPropertyBlock(_block);
        }

        // ------------------------------------------------------------------ the fight

        IEnumerator Fight()
        {
            if (Visit != null) { yield return Talk(); yield break; }
            if (!_entered)
            {
                // Through the opening, low and quick.
                _motion.Crouch = 0.25f;
                yield return Walk(new List<Vector3> { _inside }, WatchSeconds > 0f && !Alerted ? WalkSpeed : RunSpeed, false);
                if (WatchSeconds > 0f)
                {
                    if (!Alerted) yield return Watch();
                    if (!Alerted) yield break;                 // gone again
                    _motion.Aim = 0f;
                    if (Torch != null) Torch.enabled = false;
                    _inside = EnterTo;
                    yield return Walk(new List<Vector3> { _inside }, RunSpeed, false);
                }
                _entered = true;
            }
            if (HoldsFire) { yield return StandDown(); yield break; }
            while (!Dead)
            {
                if (Role == "melee" || !_motion.HasGun || Distance < 1.7f) yield return Brawl();
                else yield return Shoot();
                yield return null;
            }
        }

        // ---------------------------------------------- the one who doesn't fire

        bool _lowered, _handUp, _leaving, _counted;
        float _inAt = -1f;

        /// <summary>
        /// Gun up, no warning light, no shot. He lowers it, shows an open left hand and backs out of an
        /// opening. Hurt or grabbed, he starts again from the lowered gun: he never fights back.
        /// </summary>
        IEnumerator StandDown()
        {
            _motion.Guard = _motion.Lean = _motion.Kneel = 0f;
            _motion.Crouch = 0.04f;
            if (_inAt < 0f) _inAt = Time.time;
            if (!_lowered)
            {
                _motion.Aim = 1f;
                Debug.Log($"{Tag} {name} has the player in his sights and doesn't fire");
                yield return Wait(2f, false);
                _lowered = true;
                Debug.Log($"{Tag} {name} lowers his gun");
            }
            _motion.Aim = 0f;
            yield return Wait(0.5f, false);
            _handUp = true;
            yield return Wait(1.3f, false);

            KeyValuePair<Vector3, Vector3> way;
            while (true)
            {
                way = WayOut(this, PlayerFeet);
                if (RoomGeometry.Flat(way.Key - _motion.Root).magnitude < 0.4f || Outside(way)) break;
                yield return Go(way.Key, WalkSpeed * 0.85f, true);
                if (RoomGeometry.Flat(way.Key - _motion.Root).magnitude < 0.4f) break;
                // The player is in the way. He waits; if they stay there he comes as close as the others would, no closer.
                yield return Wait(0.5f, false);
                float waited = Time.time - _inAt - LeaveSeconds;
                if (waited > 0f) StopDistance = Mathf.Min(StopDistance, 1.5f);
                if (waited > 3f) Count();
            }
            _leaving = true;
            Vector3 beside = way.Value + RoomGeometry.Along((way.Key - way.Value).normalized) * 1.6f;
            yield return Walk(new List<Vector3> { way.Value }, WalkSpeed, true);
            _handUp = false;
            yield return Walk(new List<Vector3> { beside }, WalkSpeed, false);   // out of sight along the wall
            Debug.Log($"{Tag} {name} left, {Time.time - _inAt:F0} s after coming in");
            Count();
            Destroy(gameObject);
        }

        bool Outside(KeyValuePair<Vector3, Vector3> way) => Vector3.Dot(_motion.Root - way.Key, way.Value - way.Key) > 0f && RoomGeometry.Flat(_motion.Root - way.Key).magnitude < 2f;

        void Count()
        {
            if (_counted) return;
            _counted = true;
            Left?.Invoke(this);
        }

        // ---------------------------------------------- the one who only looks in

        /// <summary>
        /// He stands at the opening and lets his light wander over the room. He notices a noise, or someone who
        /// stays in the light for half a second. Otherwise he goes back the way he came.
        /// </summary>
        IEnumerator Watch()
        {
            Vector3 cameFrom = _motion.Root - RoomGeometry.DirOr(EnterTo - _motion.Root, Vector3.forward) * 5f;
            float ahead = Heading(EnterTo - _motion.Root, _motion.Yaw), seen = 0f;
            _motion.Crouch = 0f;
            _motion.Aim = 1f;
            for (float t = 0f; t < WatchSeconds && !Alerted; t += Time.deltaTime)
            {
                float turn = 34f * Mathf.Sin(t / WatchSeconds * Mathf.PI * 2f * 1.25f);
                _motion.Yaw = Mathf.MoveTowardsAngle(_motion.Yaw, ahead + turn * 0.6f, 90f * Time.deltaTime);
                _motion.AimAt = _motion.Root + Quaternion.Euler(0f, ahead + turn, 0f) * new Vector3(0f, 0.75f + 0.35f * Mathf.Sin(t * 1.7f), 3.2f);
                if (Torch != null)
                {
                    Vector3 to = _space.TransformPoint(PlayerHead + Vector3.down * 0.25f) - Torch.transform.position;
                    seen = Vector3.Angle(Torch.transform.forward, to) < Torch.spotAngle * 0.5f ? seen + Time.deltaTime : 0f;
                }
                if (seen > 0.5f || (Noise != null && Noise())) Notice(seen > 0.5f ? "sees the player in his light" : "heard something");
                yield return null;
            }
            if (Alerted) yield break;
            Debug.Log($"{Tag} {name} saw nothing and goes");
            _motion.Aim = 0f;
            yield return Walk(new List<Vector3> { cameFrom }, WalkSpeed, false);
            Count();
            Destroy(gameObject);
        }

        void Notice(string how)
        {
            Alerted = true;
            Debug.Log($"{Tag} {name} {how}");
        }

        // ---------------------------------------------- gunner

        int _peeks;

        /// <summary>One round: get to cover, wait, come out, fire, back in.</summary>
        IEnumerator Shoot()
        {
            _motion.Guard = 0f;
            // The player moves, so what hid him a moment ago may not. Every few rounds he changes place anyway.
            if (_field.Cover != null) CoverSpot = _field.Cover(this, _peeks >= 3);
            if (_peeks >= 3) _peeks = 0;
            var cover = CoverSpot;
            if (cover == null) { yield return ShootInTheOpen(); yield break; }

            if (RoomGeometry.Flat(cover.Hide - _motion.Root).magnitude > 0.2f)
            {
                _motion.Crouch = 0.35f;
                yield return Go(cover.Hide, RunSpeed);
            }
            float down = Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(0.85f, 1.45f, cover.CrouchHeight));
            _motion.Crouch = down;
            yield return Wait(UnityEngine.Random.Range(1.2f, 2.4f), true);
            while (Time.time < _lowUntil && Distance >= 1.7f) { Face(); yield return null; }   // bullets overhead: stay down
            if (Distance < 1.7f) yield break;

            // Over the top of low cover, or round the side. If there's no room beside it, always over the top.
            bool side = _field.Path.Free(cover.StepOut);
            bool over = cover.Cover.size.y < 1.3f && (!side || UnityEngine.Random.value < 0.45f);
            if (!over && side)
            {
                _motion.Crouch = 0.3f;
                yield return Go(cover.StepOut, WalkSpeed * 1.4f, true);
                Vector3 toCover = Quaternion.Inverse(Quaternion.Euler(0f, Heading(ToPlayer, 0f), 0f)) * (cover.Hide - _motion.Root);
                _motion.Lean = toCover.x > 0f ? -0.7f : 0.7f;      // leaning out, away from the cover
            }
            _motion.Crouch = over ? 0.1f : 0.2f;
            yield return FireShots(UnityEngine.Random.value < 0.35f ? 2 : 1);
            _motion.Lean = 0f;
            _peeks++;
            _motion.Crouch = down;
            if (!over) yield return Go(cover.Hide, WalkSpeed * 1.5f, true);
        }

        IEnumerator ShootInTheOpen()
        {
            // Nothing to hide behind: keep a distance, sidestep, drop low to shoot.
            Vector3 from = RoomGeometry.DirOr(_motion.Root - PlayerFeet, Vector3.forward);
            float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            Vector3 spot = PlayerFeet + Quaternion.Euler(0f, side * UnityEngine.Random.Range(8f, 20f), 0f) * from * Mathf.Clamp(Distance, 2.3f, 3.2f);
            _motion.Crouch = 0.25f;
            if (_field.HandToHand && _field.Path.Free(spot)) yield return Go(spot, WalkSpeed, true);   // small room: stays in the opening
            _motion.Crouch = 0.55f;
            yield return Wait(UnityEngine.Random.Range(0.8f, 1.8f), true);
            if (Distance < 1.7f) yield break;
            yield return FireShots(1);
        }

        IEnumerator FireShots(int count)
        {
            while (!_field.TakeTurn(1.3f)) { Face(); if (Distance < 1.7f) yield break; yield return null; }
            _motion.Aim = 1f;
            for (int n = 0; n < count; n++)
            {
                yield return Warn(n == 0 ? WindUp : WindUp * 0.6f);
                Fire();
                yield return Wait(0.35f, true);
            }
            _motion.Aim = 0f;
        }

        /// <summary>The warning before every attack: the gun is up and a light grows at the muzzle (or the fist).</summary>
        IEnumerator Warn(float seconds)
        {
            if (WarnClip != null) _audio.PlayOneShot(WarnClip, 0.5f);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                Face();
                _warn = Mathf.Max(0.01f, t / seconds);
                yield return null;
            }
            _warn = 0f;
        }

        void Fire()
        {
            if (Dead || PlayerHealth.Instance == null || _muzzle == null) return;
            var shot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shot.name = "Tracer";
            Destroy(shot.GetComponent<Collider>());
            shot.transform.position = _muzzle.position;
            shot.transform.localScale = new Vector3(0.05f, 0.05f, 0.16f);
            var r = shot.GetComponent<MeshRenderer>();
            r.sharedMaterial = ProjectileMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var col = shot.AddComponent<SphereCollider>();   // so the player can shoot it down
            col.isTrigger = true;
            col.radius = 1.2f;
            var p = shot.AddComponent<Projectile>();
            // At the head with a little scatter, so it can be dodged. Worse with the wrong hand.
            float scatter = _motion.HurtArmL || _motion.HurtArmR ? 0.3f : 0.12f;
            Vector3 aim = PlayerHealth.Instance.HeadPosition + UnityEngine.Random.insideUnitSphere * scatter;
            p.Launch(aim - shot.transform.position);
            _motion.Recoil();
            if (FireClip != null) _audio.PlayOneShot(FireClip, 0.45f);
            Debug.Log($"{Tag} {name} fired a tracer");
        }

        // ---------------------------------------------- hand to hand

        /// <summary>One round with the fists: close in, circle, one to three punches, step back.</summary>
        IEnumerator Brawl()
        {
            _motion.Aim = _motion.Lean = 0f;
            _motion.Crouch = 0.08f;
            if (Role == "melee" && Distance > StopDistance + 0.2f)
            {
                _motion.Guard = Distance < 2.6f ? 1f : 0.3f;
                Vector3 stand = PlayerFeet - ToPlayer * StopDistance;
                yield return Go(stand, WalkSpeed, true, () => Distance < StopDistance + 0.1f);
            }
            _motion.Guard = 1f;
            // Circle a little, fists up.
            float around = UnityEngine.Random.value < 0.5f ? -1f : 1f, until = Time.time + UnityEngine.Random.Range(0.5f, 1.4f);
            while (Time.time < until && Distance < StopDistance + 0.6f)
            {
                Face();
                Vector3 side = Vector3.Cross(Vector3.up, ToPlayer) * around;
                bool room = _field.Path.Free(_motion.Root + side * 0.35f);
                _wish = room ? side * 0.45f : Vector3.zero;
                yield return null;
            }
            _wish = Vector3.zero;
            if (Distance > StopDistance + 0.6f)
            {
                if (Role != "melee") _motion.Guard = 0f;   // a gunner goes back to his gun
                yield break;
            }
            while (!_field.TakeTurn(1.5f)) { Face(); yield return null; }

            int hand = UnityEngine.Random.value < 0.5f ? 0 : 1;
            int punches = UnityEngine.Random.value < 0.35f ? 2 : UnityEngine.Random.value < 0.15f ? 3 : 1;
            for (int n = 0; n < punches && Distance < StopDistance + 0.4f; n++)
            {
                yield return Punch(hand, UnityEngine.Random.value < 0.35f, n == 0 ? PunchWindUp : PunchWindUp * 0.65f);
                hand = 1 - hand;
            }
            // Back out, guard up.
            _wish = -ToPlayer * 0.7f;
            yield return Wait(0.45f, false);
            _wish = Vector3.zero;
            yield return Wait(UnityEngine.Random.Range(0.5f, 1.3f), true);
        }

        IEnumerator Punch(int hand, bool hook, float windUp)
        {
            if (hand == 0 ? _motion.HurtArmL : _motion.HurtArmR) hand = 1 - hand;
            if (hand == 0 ? _motion.HurtArmL : _motion.HurtArmR) { yield return Wait(0.5f, true); yield break; }   // both arms hurt
            _motion.StrikeHand = hand;
            _motion.Hook = hook;
            _motion.Extend = 0f;
            for (float t = 0f; t < windUp; t += Time.deltaTime)
            {
                Face();
                _motion.WindUp = t / windUp;
                _warn = Mathf.Max(0.01f, t / windUp);
                _motion.StrikeAt = PlayerHead + Vector3.down * 0.05f;
                if (!Held && t > windUp * 0.45f) { _stepIn = true; _wish = ToPlayer * 1.1f; }   // one step in with it
                yield return null;
            }
            // From here he can't follow: lean away or step back and it misses.
            _warn = 0f;
            _motion.WindUp = 1f;
            Vector3 at = PlayerHead + Vector3.down * 0.05f;
            _motion.StrikeAt = at;
            if (SwingClip != null) _audio.PlayOneShot(SwingClip, 0.6f);
            float take = hook ? 0.2f : 0.14f;
            for (float t = 0f; t < take; t += Time.deltaTime) { _motion.Extend = t / take; yield return null; }
            _motion.Extend = 1f;
            _wish = Vector3.zero;
            if (Distance < PunchReach && (PlayerHead + Vector3.down * 0.05f - at).magnitude < 0.28f && PlayerHealth.Instance != null)
            {
                if (MeleeHands.Guarding(_space.TransformPoint(at)))
                {
                    Debug.Log($"{Tag} {name}'s punch blocked by the player");
                    if (HitClip != null) _audio.PlayOneShot(HitClip, 0.5f);
                    _motion.Jolt(hand == 0 ? "arm_l" : "arm_r", -ToPlayer, 0.4f);
                }
                else PlayerHealth.Instance.Damage(1, hook ? "hook" : "punch");
            }
            else Debug.Log($"{Tag} {name}'s punch missed");
            for (float t = 0f; t < 0.28f; t += Time.deltaTime) { _motion.Extend = 1f - t / 0.28f; yield return null; }
            EndPunch();
        }

        void EndPunch()
        {
            _motion.StrikeHand = -1;
            _motion.WindUp = _motion.Extend = 0f;
            _stepIn = false;
        }

        /// <summary>The player's fist is on its way: he may get his arms up. Never while he is striking, hurt or held.</summary>
        public void SeePunch()
        {
            if (Dead || Held || _reacting || _motion.StrikeHand >= 0 || Time.time < _nextBlock) return;
            _nextBlock = Time.time + UnityEngine.Random.Range(1.1f, 2f);
            if (UnityEngine.Random.value < (_motion.Guard > 0.5f ? 0.5f : 0.2f)) _blockUntil = Time.time + 0.55f;
        }

        public bool Blocking => Time.time < _blockUntil && !Held && !Dead;

        // ---------------------------------------------- moving

        void Face()
        {
            _motion.AimAt = PlayerHead;
            _motion.Yaw = Mathf.MoveTowardsAngle(_motion.Yaw, Heading(ToPlayer, _motion.Yaw), 260f * Time.deltaTime);
        }

        IEnumerator Wait(float seconds, bool stopWhenClose)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                Face();
                if (stopWhenClose && Distance < 1.2f && Role != "melee") yield break;
                yield return null;
            }
        }

        IEnumerator Go(Vector3 to, float speed, bool facing = false, Func<bool> done = null)
        {
            to.y = _inside.y;
            yield return Walk(_field.Path.Find(_motion.Root, to, PlayerFeet, StopDistance), speed, facing, done);
        }

        /// <summary>Along the points, turning the way he goes, or facing the player and stepping sideways.</summary>
        IEnumerator Walk(List<Vector3> path, float speed, bool facing, Func<bool> done = null)
        {
            float giveUp = Time.time + 9f;
            foreach (var point in path)
            {
                bool last = point == path[path.Count - 1];
                while (Time.time < giveUp && (done == null || !done()))
                {
                    Vector3 d = RoomGeometry.Flat(point - _motion.Root);
                    if (d.magnitude < (last ? 0.07f : 0.2f)) break;
                    float slow = last ? Mathf.Clamp(d.magnitude / 0.35f, 0.3f, 1f) : 1f;
                    _wish = d.normalized * (speed * slow);
                    if (facing) Face();
                    else
                    {
                        _motion.AimAt = PlayerHead;      // eyes stay on the player
                        _motion.Yaw = Mathf.MoveTowardsAngle(_motion.Yaw, Heading(d, _motion.Yaw), 420f * Time.deltaTime);
                    }
                    // Held off by StopDistance and going nowhere: this is as close as he gets.
                    if (Distance < StopDistance + 0.05f && Vector3.Dot(d.normalized, ToPlayer) > 0.5f) { _wish = Vector3.zero; yield break; }
                    yield return null;
                }
            }
            _wish = Vector3.zero;
        }

        // ------------------------------------------------------------------ being hit

        bool _reacting;

        /// <summary>True if the furniture he is ducked behind is between the player and him.</summary>
        public bool Shielded(Ray worldRay, float hitDistance)
        {
            var cover = CoverSpot;
            if (cover == null || _motion.Crouch < 0.5f || RoomGeometry.Flat(cover.Hide - _motion.Root).magnitude > 0.35f) return false;
            var box = cover.Cover;
            Quaternion undo = Quaternion.Inverse(box.rotation);
            var local = new Ray(undo * (_space.InverseTransformPoint(worldRay.origin) - box.center), undo * _space.InverseTransformDirection(worldRay.direction));
            return new Bounds(Vector3.zero, box.size).IntersectRay(local, out float d) && d < hitDistance;
        }

        /// <summary>A shot passed close by: he keeps his head down for a moment.</summary>
        public void Whizz(Ray worldRay)
        {
            if (Dead) return;
            Vector3 head = _space.TransformPoint(_motion.Pose.P[J.Head]) - worldRay.origin;
            float along = Vector3.Dot(head, worldRay.direction);
            if (along > 0f && (head - worldRay.direction * along).magnitude < 0.6f) _lowUntil = Time.time + UnityEngine.Random.Range(0.7f, 1.6f);
        }

        /// <summary>
        /// Hit by the player. <paramref name="kind"/> is "gunshot", "punch" or "throw"; <paramref name="power"/>
        /// 1 is a normal one. Direction and point are in world space.
        /// </summary>
        public void Hit(string kind, string region, Vector3 worldDir, Vector3 worldPoint, float power)
        {
            if (Dead) return;
            bool shot = kind == "gunshot", head = region == "head", arm = region.StartsWith("arm"), leg = region.StartsWith("leg");
            Vector3 dir = RoomGeometry.DirOr(_space.InverseTransformDirection(worldDir), -ToPlayer);
            if (kind == "punch" && Blocking && !leg)
            {
                _motion.Jolt("arm_l", dir, 0.35f);
                if (HitClip != null) _audio.PlayOneShot(HitClip, 0.4f);
                Debug.Log($"{Tag} {name} blocked a punch");
                return;
            }
            float damage = shot ? (head ? Health : arm ? ArmShot : leg ? LegShot : TorsoShot)
                         : kind == "throw" ? ThrowDamage
                         : (head ? HeadPunch : arm ? ArmPunch : BodyPunch) * power * (Held ? 1.4f : 1f);
            Health -= damage;
            if (WatchSeconds > 0f && !Alerted) Notice("was hit");
            Startled();
            if (kind != "throw") WasHit?.Invoke(shot ? (head ? "headshot" : "gunshot") : "punch");
            if (HitClip != null) _audio.PlayOneShot(HitClip, 1f);
            Debug.Log($"{Tag} {name} hit: {kind} to the {region}, {damage:F0} damage, health {Mathf.Max(0f, Health):F0}");
            if (Health <= 0.5f) { Die(kind, region, dir, power); return; }

            _motion.Jolt(region, dir, shot ? 1f : 0.65f * power);
            if (shot && region == "arm_l") _motion.HurtArmL = true;
            if (shot && region == "arm_r") _motion.HurtArmR = true;
            if (shot && region == "leg_l") _motion.HurtLegL = true;
            if (shot && region == "leg_r") _motion.HurtLegR = true;
            // The gun goes to the good hand.
            if (_motion.HurtArmL != _motion.HurtArmR) _motion.GunInLeft = _motion.HurtArmR;
            if (Held) { _freeAt += 0.35f; return; }   // still in the player's grip: just takes it
            StopAllCoroutines();
            StartCoroutine(React(kind, region, dir, worldPoint));
        }

        IEnumerator React(string kind, string region, Vector3 dir, Vector3 worldPoint)
        {
            _reacting = true;
            EndPunch();
            _warn = 0f;
            _wish = Vector3.zero;
            _motion.Aim = _motion.Lean = _motion.Kneel = _motion.Shove = 0f;
            _motion.Crouch = Mathf.Min(_motion.Crouch, 0.3f);
            bool shot = kind == "gunshot";
            if (region.StartsWith("leg"))
            {
                // Down on that knee, a hand on the wound, then up again with a limp.
                _motion.Kneel = 1f;
                Clutch(worldPoint, 1.1f);
                yield return Wait(shot ? 1.2f : 0.5f, false);
                _motion.Kneel = 0f;
                yield return Wait(0.35f, false);
            }
            else if (region.StartsWith("arm"))
            {
                _thrown = dir * 0.5f;
                yield return Wait(shot ? 0.8f : 0.25f, false);
            }
            else if (region == "head")
            {
                _thrown = dir * 1.2f;
                _motion.Guard = 0f;
                yield return Wait(0.75f, false);
            }
            else
            {
                // Knocked back a step or two, bent over it.
                _thrown = dir * (kind == "throw" ? 2.6f : shot ? 1.5f : 0.9f);
                _motion.Crouch = 0.25f;
                Clutch(worldPoint, 0.7f);
                yield return Wait(shot || kind == "throw" ? 0.8f : 0.4f, false);
                if (kind == "throw" && !_field.Path.Free(_motion.Root + dir * 0.2f))
                {
                    _motion.Jolt("torso", -dir, 0.8f);     // into the furniture
                    _motion.Crouch = 0.7f;
                    yield return Wait(0.7f, false);
                }
            }
            _reacting = false;
            yield return Fight();
        }

        void Clutch(Vector3 worldPoint, float seconds)
        {
            _motion.ClutchAt = _space.InverseTransformPoint(worldPoint);
            _clutchUntil = Time.time + seconds;
        }

        // ------------------------------------------------------------------ grabbed

        /// <summary>The player takes hold of him. <paramref name="hand"/> is followed until let go or he gets free.</summary>
        public bool Grab(Transform hand)
        {
            if (Dead || Held || hand == null) return false;
            if (Visit != null && Visit.Door != null) return false;   // behind a door: he can't be pulled through the wall
            StopAllCoroutines();
            Startled();
            EndPunch();
            _hand = hand;
            _handFrom = _space.InverseTransformPoint(hand.position) - _motion.Pose.P[J.Chest];
            _freeAt = Time.time + HoldSeconds * UnityEngine.Random.Range(0.8f, 1.3f);
            Debug.Log($"{Tag} {name} grabbed");
            StartCoroutine(InGrip());
            return true;
        }

        IEnumerator InGrip()
        {
            _reacting = false;
            _warn = 0f;
            _motion.Aim = _motion.Lean = _motion.Guard = _motion.Kneel = 0f;
            _motion.Crouch = 0.1f;
            _motion.Held = true;
            _blockUntil = 0f;
            float hitBackAt = Time.time + UnityEngine.Random.Range(0.7f, 1.1f);
            bool hitBack = !HoldsFire && UnityEngine.Random.value < 0.7f;
            Coroutine punch = null;
            while (_hand != null && Time.time < _freeAt)
            {
                Vector3 held = _space.InverseTransformPoint(_hand.position);
                Vector3 pull = held - _handFrom - _motion.Pose.P[J.Chest];
                pull.y *= 0.5f;
                if (pull.magnitude > 0.9f) break;             // pulled out of the player's grip
                _motion.HeldAt = held;
                _motion.Pull = pull;
                _motion.Struggle = Mathf.Clamp01(1.4f - (_freeAt - Time.time) / HoldSeconds);
                Vector3 flat = RoomGeometry.Flat(pull);
                _wish = flat.magnitude > 0.1f ? flat.normalized * Mathf.Min(1.4f, flat.magnitude * 5f) : Vector3.zero;   // stumbles after the hand
                Face();
                if (hitBack && punch == null && Time.time > hitBackAt) punch = StartCoroutine(Punch(UnityEngine.Random.value < 0.5f ? 0 : 1, true, PunchWindUp));
                yield return null;
            }
            if (punch != null) StopCoroutine(punch);
            bool broke = _hand != null;
            LetGo();
            if (broke && HoldsFire)
            {
                _thrown = -ToPlayer * 1.2f;      // pulls loose and steps back, nothing more
                yield return Wait(0.35f, false);
            }
            else if (broke)
            {
                // Free: shoves off and steps back, fists up.
                Debug.Log($"{Tag} {name} broke free");
                Haptics.Pulse(Hand.Left, 0.8f, 0.12f);
                _motion.Shove = 1f;
                _thrown = -ToPlayer * 1.6f;
                yield return Wait(0.35f, false);
                _motion.Shove = 0f;
            }
            _motion.Guard = 1f;
            yield return Wait(0.5f, false);
            yield return Fight();
        }

        void LetGo()
        {
            _hand = null;
            _motion.Held = false;
            _motion.Pull = Vector3.zero;
            _motion.Struggle = 0f;
            _wish = Vector3.zero;
            EndPunch();
            _warn = 0f;
        }

        /// <summary>The player opens the hand. A fast hand throws him.</summary>
        public void Release(Vector3 worldVelocity)
        {
            if (!Held) return;
            Vector3 v = RoomGeometry.Flat(_space.InverseTransformDirection(worldVelocity));
            StopAllCoroutines();
            LetGo();
            if (v.magnitude > 1.1f)
            {
                Debug.Log($"{Tag} {name} thrown ({v.magnitude:F1} m/s)");
                Hit("throw", "torso", _space.TransformDirection(v), _space.TransformPoint(_motion.Pose.P[J.Chest]), 1f);
            }
            else StartCoroutine(Fight());
        }

        // ------------------------------------------------------------------ falling

        void Die(string kind, string region, Vector3 dir, float power)
        {
            Dead = true;
            StopAllCoroutines();
            _hand = null;
            _warning.gameObject.SetActive(false);
            if (Torch != null) Torch.enabled = false;
            if (_visor != null) Tint(_visor, new Color(0.05f, 0.02f, 0.02f));
            _zones.Off();
            // A headshot drops him where he stands; a body shot takes his knees first; a punch topples him.
            float brace = kind != "gunshot" ? 0.45f : region == "head" ? 0.05f : region.StartsWith("leg") ? 0.25f : 0.38f;
            float force = kind == "gunshot" ? 1f : Mathf.Clamp(power, 0.8f, 1.2f);
            BodyFall.Kick(_speed, region, dir, force);
            _gunFall = _speed[_motion.GunInLeft ? J.HaL : J.HaR];
            _fall = new BodyFall(_motion.Pose, _speed, _rig.Size, _field.Fall, brace);
            Debug.Log($"{Tag} {name} down ({kind}, {region}); the body stays");
            Died?.Invoke(this);
        }
    }
}

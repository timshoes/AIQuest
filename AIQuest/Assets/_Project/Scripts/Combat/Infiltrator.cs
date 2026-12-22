using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ri.AIQuest.Room;
using UnityEngine;

namespace Ri.AIQuest.Combat
{
    /// <summary>
    /// One infiltrator. Enters through an opening (blast hole, window, door, or from behind furniture),
    /// then either takes cover and pops out to fire slow visible tracers ("gunner"), or closes to
    /// about 1.5 m and winds up before each swing ("melee"). Safety rules from the brief: never charges
    /// into the player, never comes closer than StopDistance, every attack is telegraphed.
    /// Positions are local to the room root (tracking space). The body fades out when defeated.
    /// </summary>
    public class Infiltrator : MonoBehaviour
    {
        const string Tag = "[Combat]";

        public string Role = "gunner";
        public int Health = 3;
        public float RunSpeed = 1.7f;
        public float WalkSpeed = 1.0f;
        public float StopDistance = 1.5f;
        public float WindUp = 0.9f;
        public float MeleeReach = 1.9f;
        public Material FadeMaterial;      // Ri/Dissolve, for the fade-out
        public Material ProjectileMaterial;
        public AudioClip HitClip, FireClip, SwingClip;

        public bool Dead { get; private set; }
        public event Action<Infiltrator> Died;
        public event Action<string> WasHit;       // "gunshot", "headshot" or "punch"

        Transform _space;          // room root
        Vector3 _outside, _inside;
        HidingSpot _cover;
        Transform _model, _armL, _armR, _visor, _muzzle;
        Renderer[] _renderers;
        MaterialPropertyBlock _block;
        AudioSource _audio;
        Coroutine _brain;
        float _staggerUntil;
        static readonly int ColourId = Shader.PropertyToID("_BaseColor");
        static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

        public void Init(Transform space, Vector3 outside, Vector3 inside, HidingSpot cover, string role)
        {
            _space = space;
            _outside = outside;
            _inside = inside;
            _cover = cover;
            Role = role;
            _model = transform.Find("Model");
            _armL = FindDeep("ArmL");
            _armR = FindDeep("ArmR");
            _visor = FindDeep("Visor");
            _muzzle = FindDeep("Weapon") ?? transform;
            _renderers = GetComponentsInChildren<Renderer>();
            _block = new MaterialPropertyBlock();
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.spatialBlend = 1f;
            _audio.minDistance = 1f;
            _audio.maxDistance = 14f;
            _audio.rolloffMode = AudioRolloffMode.Linear;
            _audio.dopplerLevel = 0f;

            // Hit volumes: body and head (headshots count triple).
            var body = gameObject.AddComponent<CapsuleCollider>();
            body.center = new Vector3(0f, 0.85f, 0f);
            body.height = 1.7f;
            body.radius = 0.25f;
            var head = new GameObject("Head Hit").AddComponent<SphereCollider>();
            head.transform.SetParent(transform, false);
            head.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            head.radius = 0.15f;

            transform.localPosition = outside;
            transform.localRotation = Quaternion.LookRotation(RoomGeometry.DirOr(inside - outside, Vector3.forward));
            _brain = StartCoroutine(Run());
        }

        Transform FindDeep(string name) => GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == name);

        Vector3 Player => _space.InverseTransformPoint(PlayerHealth.Instance != null ? PlayerHealth.Instance.HeadPosition : Vector3.zero);
        Vector3 PlayerFeet { get { var p = Player; p.y = transform.localPosition.y; return p; } }

        IEnumerator Run()
        {
            yield return MoveTo(_inside, RunSpeed);
            if (Role == "melee") yield return Melee();
            else yield return Gunner();
        }

        IEnumerator Gunner()
        {
            Vector3 hide = _cover != null ? _cover.Hide : SafeSpot(2.6f);
            Vector3 peek = _cover != null ? _cover.StepOut : hide;
            yield return MoveTo(hide, RunSpeed);
            while (!Dead)
            {
                yield return Crouch(_cover != null, UnityEngine.Random.Range(1.2f, 2.6f));
                if (peek != hide) yield return MoveTo(peek, WalkSpeed * 1.4f);
                yield return FaceAndWait(0.25f);
                yield return Telegraph(WindUp);
                Fire();
                yield return new WaitForSeconds(0.5f);
                if (peek != hide) yield return MoveTo(hide, WalkSpeed * 1.4f);
            }
        }

        IEnumerator Melee()
        {
            while (!Dead)
            {
                Vector3 toMe = RoomGeometry.DirOr(transform.localPosition - PlayerFeet, Vector3.forward);
                Vector3 stand = PlayerFeet + toMe * StopDistance;
                if (RoomGeometry.Flat(transform.localPosition - PlayerFeet).magnitude > StopDistance + 0.15f)
                    yield return MoveTo(stand, WalkSpeed, keepDistance: true);
                yield return FaceAndWait(0.2f);
                yield return Telegraph(WindUp + 0.2f);
                // Swing: hits only if the player is still in reach when it lands.
                if (SwingClip != null) _audio.PlayOneShot(SwingClip, 0.8f);
                yield return Swing();
                float dist = RoomGeometry.Flat(Player - transform.localPosition).magnitude;
                if (!Dead && dist < MeleeReach && PlayerHealth.Instance != null)
                    PlayerHealth.Instance.Damage(1, "melee");
                // Step back, then come again.
                Vector3 back = transform.localPosition + RoomGeometry.DirOr(transform.localPosition - PlayerFeet, Vector3.forward) * 0.5f;
                yield return MoveTo(back, WalkSpeed);
                yield return new WaitForSeconds(UnityEngine.Random.Range(1.0f, 2.0f));
            }
        }

        Vector3 SafeSpot(float distance)
        {
            Vector3 from = RoomGeometry.DirOr(_inside - PlayerFeet, Vector3.forward);
            Vector3 p = PlayerFeet + from * distance;
            p.y = _inside.y;
            return p;
        }

        IEnumerator MoveTo(Vector3 target, float speed, bool keepDistance = false)
        {
            target.y = _inside.y;
            while (!Dead)
            {
                if (Time.time < _staggerUntil) { yield return null; continue; }
                Vector3 p = transform.localPosition;
                Vector3 d = RoomGeometry.Flat(target - p);
                if (d.magnitude < 0.05f) break;
                // Never into the player: stop at StopDistance whatever the target says.
                if (RoomGeometry.Flat(PlayerFeet - p).magnitude < StopDistance && Vector3.Dot(d, PlayerFeet - p) > 0f) break;
                if (keepDistance && RoomGeometry.Flat(PlayerFeet - p).magnitude < StopDistance + 0.05f) break;
                Vector3 step = d.normalized * Mathf.Min(d.magnitude, speed * Time.deltaTime);
                transform.localPosition = p + step;
                transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.LookRotation(d.normalized), 10f * Time.deltaTime);
                if (_model != null) _model.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(Time.time * speed * 6f)) * 0.03f, 0f);
                yield return null;
            }
            if (_model != null) _model.localPosition = Vector3.zero;
        }

        IEnumerator FaceAndWait(float seconds)
        {
            Quaternion from = transform.localRotation;
            Quaternion to = Quaternion.LookRotation(RoomGeometry.DirOr(PlayerFeet - transform.localPosition, transform.localRotation * Vector3.forward));
            for (float t = 0f; t < seconds && !Dead; t += Time.deltaTime)
            {
                transform.localRotation = Quaternion.Slerp(from, to, t / seconds);
                yield return null;
            }
        }

        IEnumerator Crouch(bool behindCover, float seconds)
        {
            if (_model == null || !behindCover) { yield return new WaitForSeconds(seconds); yield break; }
            _model.localScale = new Vector3(1f, 0.55f, 1f);
            yield return new WaitForSeconds(seconds);
            _model.localScale = Vector3.one;
        }

        /// <summary>The warning before every attack: visor flares, weapon arm comes up.</summary>
        IEnumerator Telegraph(float seconds)
        {
            Quaternion armRest = _armR != null ? _armR.localRotation : Quaternion.identity;
            for (float t = 0f; t < seconds && !Dead; t += Time.deltaTime)
            {
                float u = t / seconds;
                Tint(_visor, Color.Lerp(new Color(0.8f, 0.1f, 0.05f), new Color(1f, 0.9f, 0.6f), Mathf.PingPong(u * 4f, 1f)));
                if (_armR != null) _armR.localRotation = armRest * Quaternion.Euler(-80f * u, 0f, 0f);
                yield return null;
            }
            Tint(_visor, new Color(0.8f, 0.1f, 0.05f));
            if (_armR != null) _armR.localRotation = armRest;
        }

        IEnumerator Swing()
        {
            if (_armL == null) { yield return new WaitForSeconds(0.25f); yield break; }
            Quaternion rest = _armL.localRotation;
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                _armL.localRotation = rest * Quaternion.Euler(-100f * Mathf.Sin(t / 0.25f * Mathf.PI), 0f, 0f);
                transform.localPosition += transform.localRotation * Vector3.forward * (0.6f * Time.deltaTime);   // a small lunge, still outside StopDistance - 0.15 m
                yield return null;
            }
            _armL.localRotation = rest;
        }

        void Fire()
        {
            if (Dead || PlayerHealth.Instance == null) return;
            var shot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shot.name = "Tracer";
            Destroy(shot.GetComponent<Collider>());
            shot.transform.position = _muzzle.position + Vector3.up * 0.05f;
            shot.transform.localScale = new Vector3(0.05f, 0.05f, 0.16f);
            var r = shot.GetComponent<MeshRenderer>();
            r.sharedMaterial = ProjectileMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var col = shot.AddComponent<SphereCollider>();   // so the player can shoot it down
            col.isTrigger = true;
            col.radius = 1.2f;
            var p = shot.AddComponent<Projectile>();
            // Aim at the head with a little scatter so it is dodgeable rather than perfect.
            Vector3 aim = PlayerHealth.Instance.HeadPosition + UnityEngine.Random.insideUnitSphere * 0.12f;
            p.Launch(aim - shot.transform.position);
            if (FireClip != null) _audio.PlayOneShot(FireClip, 0.45f);
            Debug.Log($"{Tag} {name} fired a tracer");
        }

        /// <summary>Hit by the player. <paramref name="damage"/> 3 for a headshot.</summary>
        public void Hit(int damage, string how, Vector3 pushDir)
        {
            if (Dead) return;
            Health -= damage;
            WasHit?.Invoke(how);
            _staggerUntil = Time.time + 0.35f;
            if (HitClip != null) _audio.PlayOneShot(HitClip, 1f);
            StartCoroutine(HitFlash());
            transform.position += RoomGeometry.Flat(pushDir).normalized * 0.12f;
            Debug.Log($"{Tag} {name} hit by {how} ({damage}), health {Mathf.Max(0, Health)}");
            if (Health <= 0) StartCoroutine(Die());
        }

        IEnumerator HitFlash()
        {
            foreach (var r in _renderers) if (r != null && r.transform != _visor) Tint(r.transform, new Color(1f, 0.85f, 0.8f));
            yield return new WaitForSeconds(0.08f);
            foreach (var r in _renderers) if (r != null && r.transform != _visor) { r.SetPropertyBlock(null); }
        }

        IEnumerator Die()
        {
            Dead = true;
            if (_brain != null) StopCoroutine(_brain);
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            Debug.Log($"{Tag} {name} down");
            Died?.Invoke(this);
            // Fall back, then fade out (Ri/Dissolve).
            Quaternion from = transform.localRotation;
            Quaternion to = from * Quaternion.Euler(-80f, 0f, 0f);
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                transform.localRotation = Quaternion.Slerp(from, to, t / 0.5f);
                yield return null;
            }
            yield return new WaitForSeconds(1.2f);
            if (FadeMaterial != null)
                foreach (var r in _renderers) if (r != null) { r.sharedMaterial = FadeMaterial; r.SetPropertyBlock(null); }
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                foreach (var r in _renderers)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(_block);
                    _block.SetFloat(DissolveId, t / 1.5f);
                    r.SetPropertyBlock(_block);
                }
                yield return null;
            }
            Destroy(gameObject);
        }

        void Tint(Transform t, Color c)
        {
            if (t == null) return;
            var r = t.GetComponent<Renderer>();
            if (r == null) return;
            r.GetPropertyBlock(_block);
            _block.SetColor(ColourId, c);
            r.SetPropertyBlock(_block);
        }
    }
}

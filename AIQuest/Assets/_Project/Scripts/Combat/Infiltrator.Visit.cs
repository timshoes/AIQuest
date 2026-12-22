using System;
using System.Collections;
using System.Collections.Generic;
using Ri.AIQuest.Room;
using UnityEngine;

namespace Ri.AIQuest.Combat
{
    // The one who didn't fire, met again: he comes to talk. He never fights. A gun pointed at him sends him
    // back into the dark, and the second time for good. What he says is up to the story.
    public partial class Infiltrator
    {
        /// <summary>Where he stands, waits and goes. All points are room-local, on the floor.</summary>
        public class VisitPlan
        {
            public bool Hall;                    // through a view opening; else from behind furniture
            public Vector3 Dark, Stand;          // where he waits unseen, and where he shows himself
            public Vector3 Doorway, Inside, Exit; // hall only: in the opening, just inside the room, and out of sight
            public bool StayOut;                 // small room: he talks from the opening
            public float TalkDistance = 2.5f, CalmSeconds = 3f;
            public Func<Infiltrator, bool> PointedAt;   // is the player's gun on him?
            public Func<Vector3, float> Light;   // how lit he is at a point, 0..1
            public DoorPlan Door;                // set: he stays behind this door
        }

        /// <summary>No hall and no furniture: he talks from behind a door that opens a hand's width. He never steps in.</summary>
        public class DoorPlan
        {
            public Vector3 Dark;                 // room-local, on the floor behind the wall, out of sight
            public Func<Vector3> Peek;           // where he stands so the player sees his arm and part of the mask
            public Func<bool> IsOpen, IsShut;    // the story moves the door; he waits for it
        }

        public VisitPlan Visit;
        /// <summary>He wants his door open. The story swings the leaf.</summary>
        public bool Ajar { get; private set; }
        /// <summary>He stands before the player, ready to talk. False again as soon as he backs off.</summary>
        public bool Here { get; private set; }
        public bool Going { get; private set; }
        public bool CoversTape;                  // right hand over the red tape
        public Func<Vector3> LooksAt;            // room-local; null = the player
        bool _sentOff;
        int _backs;
        float _calmSince, _aimSince, _nodAt = -9f;
        List<(Renderer r, Color c)> _skin;
        MaterialPropertyBlock _dim;

        public void SendOff() => _sentOff = true;
        public void Nod() => _nodAt = Time.time;

        void Startled()
        {
            if (Visit == null) return;
            _sentOff = true;
            Here = false;
            CoversTape = false;
        }

        /// <summary>The gun has been on him for a moment. Safe to call more than once a frame.</summary>
        bool Threatened()
        {
            if (Visit.PointedAt != null && Visit.PointedAt(this)) _calmSince = Time.time; else _aimSince = Time.time;
            return Time.time - _aimSince > 0.4f;
        }

        void Breathe() => _calmSince = _aimSince = Time.time;

        IEnumerator Talk()
        {
            StopDistance = Visit.TalkDistance;
            _motion.Aim = _motion.Guard = _motion.Lean = _motion.Kneel = 0f;
            _motion.Crouch = 0.03f;
            if (Visit.Door != null) { yield return TalkAtTheDoor(); yield break; }
            if (!Visit.Hall) _entered = true;
            if (!_sentOff)
            {
                yield return Walk(new List<Vector3> { Visit.Stand }, WalkSpeed, true);
                Debug.Log($"{Tag} {name} stands there and waits");
                Breathe();
            }
            while (!_sentOff)
            {
                if (Threatened())
                {
                    Here = false;
                    _backs++;
                    Debug.Log($"{Tag} {name} has a gun pointed at him ({_backs}): {(_backs < 2 ? "steps back into the dark" : "goes")}");
                    if (_backs >= 2) break;
                    yield return BackOff();
                    Breathe();
                }
                else if (!Here && Time.time - _calmSince > Visit.CalmSeconds)
                {
                    yield return Approach();
                    if (!Threatened()) { Here = true; Debug.Log($"{Tag} {name} is here to talk, {Distance:F1} m away"); }
                }
                Look();
                yield return null;
            }
            yield return GoAway();
        }

        /// <summary>The door opens a little when no gun has been on it for a while, and shuts when one is. The second time he goes.</summary>
        IEnumerator TalkAtTheDoor()
        {
            while (!_sentOff)
            {
                // Shut: he can't be seen, so a gun on the door only keeps it shut and doesn't count against him.
                Breathe();
                while (!_sentOff && Time.time - _calmSince < Visit.CalmSeconds) { Threatened(); Face(); yield return null; }
                if (_sentOff) break;
                yield return Walk(new List<Vector3> { Visit.Door.Peek() }, WalkSpeed, true);
                Ajar = true;
                while (!_sentOff && !Visit.Door.IsOpen() && !Threatened()) { Look(); yield return null; }
                if (!_sentOff && !Threatened()) { Here = true; Debug.Log($"{Tag} {name} is here to talk, behind the door, {Distance:F1} m away"); }
                while (!_sentOff && !Threatened()) { Look(); yield return null; }
                Here = false;
                if (_sentOff) break;
                _backs++;
                Ajar = false;
                Debug.Log($"{Tag} {name} has a gun pointed at him ({_backs}): the door shuts{(_backs < 2 ? "" : " for good")}");
                if (_backs >= 2) break;
                yield return Walk(new List<Vector3> { Visit.Door.Dark }, WalkSpeed, true);
            }
            yield return GoAway();
        }

        void Look()
        {
            Face();
            if (LooksAt != null) _motion.AimAt = LooksAt();
            float nod = (Time.time - _nodAt) / 0.7f;
            if (nod < 1f) _motion.AimAt += Vector3.down * (0.9f * Mathf.Sin(nod * Mathf.PI));
        }

        IEnumerator Approach()
        {
            if (Visit.Hall && !_entered)
            {
                yield return Walk(new List<Vector3> { Visit.Stand }, WalkSpeed, true, Threatened);
                yield return Walk(new List<Vector3> { Visit.Doorway }, WalkSpeed, true, Threatened);
                if (Threatened() || Visit.StayOut || Distance < StopDistance + 0.3f) yield break;
                yield return Walk(new List<Vector3> { Visit.Inside }, WalkSpeed, true, Threatened);
                _entered = RoomGeometry.Flat(Visit.Inside - _motion.Root).magnitude < 0.3f;
                if (!_entered) yield break;
            }
            if (Threatened() || Distance < StopDistance + 0.3f) yield break;
            Vector3 near = _field.Path.NearestFree(PlayerFeet - ToPlayer * StopDistance);
            yield return Go(near, WalkSpeed, true, () => Threatened() || Distance < StopDistance + 0.1f);
        }

        /// <summary>From wherever he stands to the opening. False while the player is in the way.</summary>
        IEnumerator ToTheOpening(bool facing)
        {
            if (!_entered) yield break;
            for (float t = 0f; RoomGeometry.Flat(Visit.Inside - _motion.Root).magnitude > 0.4f; t += 0.5f)
            {
                // Someone in the way: he waits, and after a while comes past as close as the others would, no closer.
                if (t > 3f) StopDistance = Mathf.Min(StopDistance, 1.5f);
                yield return Go(Visit.Inside, WalkSpeed, facing);
                yield return Wait(0.5f, false);
            }
            _entered = false;
        }

        IEnumerator BackOff()
        {
            if (!Visit.Hall)
            {
                yield return Go(Visit.Dark, WalkSpeed, true);
                _motion.Crouch = 1f;
                yield return Wait(1.5f, false);
                _motion.Crouch = 0.03f;
                yield break;
            }
            yield return ToTheOpening(true);
            StopDistance = Visit.TalkDistance;
            yield return Walk(new List<Vector3> { Visit.Stand }, WalkSpeed, true);
            yield return Walk(new List<Vector3> { Visit.Dark }, WalkSpeed, true);
        }

        IEnumerator GoAway()
        {
            Here = false;
            Going = true;
            CoversTape = false;
            LooksAt = null;
            if (Visit.Door != null)
            {
                Ajar = false;
                for (float t = 0f; t < 3f && !Visit.Door.IsShut(); t += Time.deltaTime) yield return null;
                yield return Walk(new List<Vector3> { Visit.Door.Dark }, WalkSpeed, false);
            }
            else if (Visit.Hall)
            {
                yield return ToTheOpening(false);
                _leaving = true;
                yield return Walk(new List<Vector3> { Visit.Doorway }, WalkSpeed, false);
                yield return Walk(new List<Vector3> { Visit.Stand }, WalkSpeed, false);
                yield return Walk(new List<Vector3> { Visit.Exit }, WalkSpeed, false);
            }
            else
            {
                yield return Go(Visit.Dark, WalkSpeed, false);
                _motion.Crouch = 1f;          // behind the furniture he came from
                yield return Wait(2f, false);
            }
            Debug.Log($"{Tag} {name} is gone");
            Destroy(gameObject);
        }

        /// <summary>His right hand on the tape, and the light he stands in. Called every frame he is on his feet.</summary>
        void VisitPose()
        {
            if (Visit == null) return;
            if (CoversTape && Time.time >= _clutchUntil)
            {
                _motion.Clutch = 1f;
                _motion.ClutchWith = 1;
                _motion.ClutchAt = Vector3.Lerp(_motion.Pose.P[J.ShL], _motion.Pose.P[J.ElL], 0.55f) + Quaternion.Euler(0f, _motion.Yaw, 0f) * new Vector3(0.02f, 0f, 0.09f);
            }
            if (Visit.Light == null) return;
            if (_skin == null)
            {
                _skin = new List<(Renderer, Color)>();
                _dim = new MaterialPropertyBlock();
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                    if (r.transform != _warning && r.transform != _visor && (_gun == null || !r.transform.IsChildOf(_gun)) && r.sharedMaterial != null && r.sharedMaterial.HasProperty(ColourId))
                        _skin.Add((r, r.sharedMaterial.GetColor(ColourId)));
            }
            float light = Mathf.Clamp01(Visit.Light(_motion.Root));
            foreach (var (r, c) in _skin)
            {
                _dim.SetColor(ColourId, new Color(c.r * light, c.g * light, c.b * light, c.a));
                r.SetPropertyBlock(_dim);
            }
        }
    }
}

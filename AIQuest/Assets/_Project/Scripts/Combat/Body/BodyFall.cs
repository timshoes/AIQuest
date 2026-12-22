using System;
using System.Collections.Generic;
using System.Linq;
using Ri.AIQuest.Room;
using UnityEngine;

namespace Ri.AIQuest.Combat
{
    /// <summary>
    /// What a falling body can land on: the floor, furniture boxes, and walls except where they are open.
    /// </summary>
    public class FallSpace
    {
        public float FloorY;
        readonly List<(Vector3 centre, Quaternion inverse, Quaternion rotation, Vector3 half)> _boxes = new List<(Vector3, Quaternion, Quaternion, Vector3)>();
        readonly List<(Vector3 centre, Vector3 inward, Vector3 along, float half)> _walls = new List<(Vector3, Vector3, Vector3, float)>();
        readonly Func<Vector3, bool> _open;

        /// <param name="open">True where a wall has a hole, a window or a door that is open.</param>
        public FallSpace(RoomModel room, Func<Vector3, bool> open)
        {
            FloorY = room.FloorY;
            _open = open;
            foreach (var f in room.Furniture)
            {
                float top = f.TopY;
                // The box of a sofa or chair is as high as its back, but a body comes to rest on the seat.
                if (f.label == "SOFA" || f.label == "CHAIR") top = Mathf.Min(top, FloorY + 0.45f);
                float height = Mathf.Max(0.05f, top - FloorY);
                var flat = Quaternion.LookRotation(RoomGeometry.DirOr(f.Forward, Vector3.forward), Vector3.up);
                _boxes.Add((new Vector3(f.center.x, FloorY + height * 0.5f, f.center.z), Quaternion.Inverse(flat), flat, new Vector3(f.size.x * 0.5f, height * 0.5f, f.size.z * 0.5f)));
            }
            Vector3 middle = RoomPlan.FloorCentre(room);
            foreach (var w in room.WithLabel("WALL"))
            {
                Vector3 n = RoomGeometry.InwardNormal(room, w, middle);
                _walls.Add((w.center, n, RoomGeometry.Along(n), RoomGeometry.HalfWidth(w)));
            }
        }

        /// <summary>How high above the floor someone stands here: 0, or on the furniture he has to climb over.</summary>
        public float Height(Vector3 p)
        {
            float h = 0f;
            foreach (var b in _boxes)
            {
                Vector3 l = b.inverse * (p - b.centre);
                if (Mathf.Abs(l.x) < b.half.x && Mathf.Abs(l.z) < b.half.z) h = Mathf.Max(h, b.half.y * 2f);
            }
            return h > 1.1f ? 0f : h;   // nobody climbs a wardrobe
        }

        /// <summary>Which side of each wall the body is on, so a wall never throws it to the other side.</summary>
        public bool[] Sides(Vector3 p) => _walls.Select(w => Vector3.Dot(p - w.centre, w.inward) >= 0f).ToArray();

        /// <summary>Moves a ball out of anything solid. True if it touched something.</summary>
        public bool Push(ref Vector3 p, float r, bool[] sides)
        {
            bool touched = false;
            foreach (var b in _boxes)
            {
                Vector3 l = b.inverse * (p - b.centre);
                Vector3 inside = new Vector3(b.half.x + r - Mathf.Abs(l.x), b.half.y + r - l.y, b.half.z + r - Mathf.Abs(l.z));
                if (inside.x <= 0f || inside.y <= 0f || inside.z <= 0f || l.y < -b.half.y - r) continue;
                if (inside.y <= inside.x && inside.y <= inside.z) l.y += inside.y;
                else if (inside.x <= inside.z) l.x += l.x >= 0f ? inside.x : -inside.x;
                else l.z += l.z >= 0f ? inside.z : -inside.z;
                p = b.centre + b.rotation * l;
                touched = true;
            }
            for (int i = 0; i < _walls.Count; i++)
            {
                var w = _walls[i];
                Vector3 d = p - w.centre;
                if (Mathf.Abs(Vector3.Dot(d, w.along)) > w.half) continue;
                float depth = Vector3.Dot(d, w.inward) * (sides[i] ? 1f : -1f);
                if (depth >= r || depth < -0.6f) continue;
                if (_open != null && _open(p)) continue;
                p += w.inward * ((r - depth) * (sides[i] ? 1f : -1f));
                touched = true;
            }
            if (p.y < FloorY + r) { p.y = FloorY + r; touched = true; }
            return touched;
        }
    }

    /// <summary>
    /// A body falling: the joints become weights joined by fixed lengths, pushed by the last hit, and
    /// land on whatever is there. How long the muscles hold (<c>brace</c>) decides the look: none for a
    /// headshot (drops where it stands), a moment for a body shot (knees go, then the rest), longer for
    /// a knockout punch (topples). Stops working once the body lies still, and stays there.
    /// Small enough to test outside Unity; does not use Unity's physics.
    /// </summary>
    public class BodyFall
    {
        const float Tick = 1f / 90f;
        const int Passes = 14;

        public readonly BodyPose Pose = new BodyPose();
        public bool Settled { get; private set; }
        public float Seconds { get; private set; }

        struct Rod { public int A, B; public float Length; }
        struct Gap { public int A, B; public float Min, Max; }

        static readonly float[] Radius =
        {
            0.11f, 0.11f, 0.11f, 0.08f, 0.05f, 0.045f, 0.08f, 0.05f, 0.045f, 0.09f, 0.06f, 0.05f, 0.09f, 0.06f, 0.05f,
        };
        static readonly float[] Weight =
        {
            6f, 5f, 2.2f, 2.5f, 1.2f, 0.8f, 2.5f, 1.2f, 0.8f, 3f, 2f, 1.2f, 3f, 2f, 1.2f,
        };

        readonly Vector3[] _p, _last, _from = new Vector3[J.Count];
        readonly List<Rod> _rods = new List<Rod>();
        readonly List<Rod> _muscles = new List<Rod>();
        readonly List<Gap> _gaps = new List<Gap>();
        readonly FallSpace _space;
        readonly bool[] _sides;
        readonly float _brace;
        readonly Quaternion _headRel, _footRelL, _footRelR;
        float _left, _still;

        public BodyFall(BodyPose from, Vector3[] velocity, BodySize size, FallSpace space, float brace)
        {
            Pose.CopyFrom(from);
            _p = Pose.P;
            _space = space;
            _brace = brace;
            _sides = space.Sides(_p[J.Hips]);
            _last = new Vector3[J.Count];
            for (int i = 0; i < J.Count; i++) _last[i] = _p[i] - velocity[i] * Tick;

            int[] trunk = { J.Hips, J.Chest, J.ShL, J.ShR, J.HipL, J.HipR };
            for (int a = 0; a < trunk.Length; a++)
                for (int b = a + 1; b < trunk.Length; b++) Join(_rods, trunk[a], trunk[b]);
            _rods.Add(new Rod { A = J.Chest, B = J.Head, Length = size.Neck });
            for (int l = 0; l < 4; l++)
            {
                bool arm = l < 2;
                float upper = arm ? size.UpperArm : size.UpperLeg, lower = arm ? size.LowerArm : size.LowerLeg;
                int a = BodyPose.Limbs[l, 0], b = BodyPose.Limbs[l, 1], c = BodyPose.Limbs[l, 2];
                _rods.Add(new Rod { A = a, B = b, Length = upper });
                _rods.Add(new Rod { A = b, B = c, Length = lower });
                _gaps.Add(new Gap { A = a, B = c, Min = (upper + lower) * (arm ? 0.3f : 0.4f), Max = 99f });
                if (!arm) Join(_muscles, a, c);                                                    // legs that still hold
                if (!arm) Join(_muscles, l == 2 ? J.ShL : J.ShR, b);                                // hips that still hold
            }
            // The head can loll but not fold into the chest or spin off.
            _gaps.Add(new Gap { A = J.Head, B = J.Hips, Min = (size.Spine + size.Neck) * 0.92f, Max = 99f });
            _gaps.Add(new Gap { A = J.Head, B = J.ShL, Min = size.Neck * 0.85f, Max = 99f });
            _gaps.Add(new Gap { A = J.Head, B = J.ShR, Min = size.Neck * 0.85f, Max = 99f });
            // Knees and feet lie beside each other, and thighs can't fold through the belly.
            _gaps.Add(new Gap { A = J.KnL, B = J.KnR, Min = 0.14f, Max = 0.75f });
            _gaps.Add(new Gap { A = J.FtL, B = J.FtR, Min = 0.12f, Max = 1.1f });
            _gaps.Add(new Gap { A = J.KnL, B = J.Chest, Min = 0.42f, Max = 99f });
            _gaps.Add(new Gap { A = J.KnR, B = J.Chest, Min = 0.42f, Max = 99f });

            _headRel = Quaternion.Inverse(Pose.Torso) * Pose.Skull;
            _footRelL = Quaternion.Inverse(Shin(BodyPose.LegL)) * Pose.FootL;
            _footRelR = Quaternion.Inverse(Shin(BodyPose.LegR)) * Pose.FootR;
        }

        /// <summary>Adds the last hit to the joints' speeds. Strength 1 is a pistol round (more than a real one, so it reads).</summary>
        public static void Kick(Vector3[] speed, string region, Vector3 dir, float strength)
        {
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.zero;
            void Add(int joint, Vector3 v) => speed[joint] += v * strength;
            switch (region)
            {
                case "head":
                    Add(J.Head, dir * 3.4f + Vector3.up * 0.4f); Add(J.Chest, dir * 0.9f); Add(J.ShL, dir * 0.7f); Add(J.ShR, dir * 0.7f);
                    break;
                case "arm_l": case "arm_r":
                    int sh = region == "arm_l" ? J.ShL : J.ShR;
                    Add(sh, dir * 3f); Add(sh + 1, dir * 3f); Add(J.Chest, dir * 0.8f);
                    break;
                case "leg_l": case "leg_r":
                    int knee = region == "leg_l" ? J.KnL : J.KnR;
                    Add(knee, dir * 3.2f); Add(knee + 1, dir * 2.4f); Add(J.Chest, -dir * 0.7f); Add(J.Head, -dir * 0.7f);
                    break;
                default:
                    Add(J.Chest, dir * 2f); Add(J.ShL, dir * 1.8f); Add(J.ShR, dir * 1.8f); Add(J.Head, dir * 1f); Add(J.Hips, dir * 0.9f);
                    break;
            }
        }

        void Join(List<Rod> list, int a, int b) => list.Add(new Rod { A = a, B = b, Length = (_p[a] - _p[b]).magnitude });

        Quaternion Shin(int limb) => BodyPose.Frame(_p[BodyPose.Limbs[limb, 1]] - _p[BodyPose.Limbs[limb, 2]], Pose.Hinge[limb]);

        public void Step(float dt)
        {
            if (Settled) return;
            _left += Mathf.Min(dt, 0.1f);
            while (_left >= Tick && !Settled) { _left -= Tick; Advance(); }
            Directions();
        }

        void Advance()
        {
            Seconds += Tick;
            float hold = _brace > 0f ? Mathf.Clamp01(1f - Seconds / _brace) : 0f;
            for (int i = 0; i < J.Count; i++)
            {
                Vector3 v = (_p[i] - _last[i]) * 0.995f;
                if (v.magnitude > 9f * Tick) v = v.normalized * (9f * Tick);
                _last[i] = _from[i] = _p[i];
                _p[i] += v + Vector3.down * (9.81f * Tick * Tick);
            }
            for (int pass = 0; pass < Passes; pass++)
            {
                foreach (var r in _rods) Pull(r.A, r.B, r.Length, 1f);
                if (hold > 0f) foreach (var m in _muscles) Pull(m.A, m.B, m.Length, hold * 0.5f);
                foreach (var g in _gaps)
                {
                    float d = (_p[g.B] - _p[g.A]).magnitude;
                    if (d < g.Min) Pull(g.A, g.B, g.Min, 0.6f);
                    else if (d > g.Max) Pull(g.A, g.B, g.Max, 0.6f);
                }
                Bend();
                for (int i = 0; i < J.Count; i++)
                {
                    Vector3 was = _p[i];
                    if (!_space.Push(ref _p[i], Radius[i], _sides)) continue;
                    // Touching something: most of the slide is lost, and nothing bounces.
                    Vector3 v = _p[i] - _last[i];
                    Vector3 n = (_p[i] - was).normalized;
                    Vector3 slide = v - n * Vector3.Dot(v, n);
                    _last[i] = _p[i] - slide * 0.93f;
                }
            }
            // A limb caught between the body and something solid slides out; it never snaps.
            for (int i = 0; i < J.Count; i++)
            {
                Vector3 moved = _p[i] - _from[i];
                if (moved.magnitude > 8f * Tick) _p[i] = _from[i] + moved.normalized * (8f * Tick);
            }
            float fastest = 0f;
            for (int i = 0; i < J.Count; i++) fastest = Mathf.Max(fastest, (_p[i] - _last[i]).magnitude / Tick);
            _still = fastest < 0.2f ? _still + Tick : 0f;
            if (_still > 0.35f && Seconds > 0.8f || Seconds > 4f) Settled = true;
        }

        void Pull(int a, int b, float length, float strength)
        {
            Vector3 d = _p[b] - _p[a];
            float m = d.magnitude;
            if (m < 1e-5f) return;
            float share = Weight[b] / (Weight[a] + Weight[b]);
            Vector3 fix = d * ((m - length) / m * strength);
            _p[a] += fix * share;
            _p[b] -= fix * (1f - share);
        }

        /// <summary>Knees bend forward and elbows back, never the other way.</summary>
        void Bend()
        {
            Vector3 up = _p[J.Chest] - _p[J.Hips];
            Vector3 pelvis = Vector3.Cross(_p[J.HipR] - _p[J.HipL], up).normalized;
            Vector3 chest = Vector3.Cross(_p[J.ShR] - _p[J.ShL], up).normalized;
            for (int l = 0; l < 4; l++)
            {
                int a = BodyPose.Limbs[l, 0], b = BodyPose.Limbs[l, 1], c = BodyPose.Limbs[l, 2];
                Vector3 axis = (_p[c] - _p[a]).normalized;
                Vector3 want = l < 2 ? -chest : pelvis;
                want -= axis * Vector3.Dot(want, axis);
                if (want.sqrMagnitude < 0.05f) continue;   // the limb points that way itself: either bend is fine
                want.Normalize();
                float off = Vector3.Dot(_p[b] - (_p[a] + _p[c]) * 0.5f, want);
                if (off >= 0f) continue;
                Vector3 fix = want * (-off * 0.25f);
                _p[b] += fix * 0.5f;
                _p[a] -= fix * 0.25f;
                _p[c] -= fix * 0.25f;
            }
        }

        void Directions()
        {
            Vector3 up = _p[J.Chest] - _p[J.Hips];
            Pose.Pelvis = BodyPose.Frame(up, _p[J.HipR] - _p[J.HipL]);
            Pose.Torso = BodyPose.Frame(up, _p[J.ShR] - _p[J.ShL]);
            // The skull keeps its turn on the neck and tips with it.
            Quaternion skull = Pose.Torso * _headRel;
            Pose.Skull = Quaternion.FromToRotation(skull * Vector3.up, (_p[J.Head] - _p[J.Chest]).normalized) * skull;
            for (int l = 0; l < 4; l++)
            {
                Vector3 upper = (_p[BodyPose.Limbs[l, 1]] - _p[BodyPose.Limbs[l, 0]]).normalized;
                Vector3 lower = (_p[BodyPose.Limbs[l, 2]] - _p[BodyPose.Limbs[l, 1]]).normalized;
                Vector3 hinge = Vector3.Cross(upper, lower);
                Vector3 old = Pose.Hinge[l] - upper * Vector3.Dot(Pose.Hinge[l], upper);
                float bent = Mathf.Clamp01((hinge.magnitude - 0.1f) / 0.2f);   // nearly straight: keep the old hinge
                if (Vector3.Dot(hinge, old) < 0f && bent < 1f) bent = 0f;
                Vector3 mix = Vector3.Lerp(old.normalized, hinge.normalized, bent);
                if (mix.sqrMagnitude > 1e-4f) Pose.Hinge[l] = mix.normalized;
            }
            Pose.FootL = Shin(BodyPose.LegL) * _footRelL;
            Pose.FootR = Shin(BodyPose.LegR) * _footRelR;
        }
    }
}

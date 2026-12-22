using Ri.AIQuest.Room;
using UnityEngine;

namespace Ri.AIQuest.Combat
{
    /// <summary>
    /// How a living fighter moves, worked out in code instead of played from clips: feet plant and step
    /// (no sliding), hips follow the feet, the torso leans and twists, hands aim, guard, punch or hang,
    /// and hits push the body about on springs. The brain (<see cref="Infiltrator"/>) sets the wishes
    /// below; <see cref="Step"/> turns them into a <see cref="BodyPose"/>.
    /// No scene objects in here, so it can be run and drawn outside Unity.
    /// </summary>
    public class BodyMotion
    {
        // Where the body is: the point on the floor under it, facing, and speed over the floor.
        public Vector3 Root;
        public float Yaw;
        public Vector3 Velocity;

        // Wishes, 0..1 unless noted. Eased inside, so the brain can switch them at once.
        public float Crouch;            // 1 = as low as it goes, behind furniture
        public float Lean;              // -1 left .. 1 right, from the waist
        public float Aim;               // gun up, on AimAt
        public Vector3 AimAt;           // also where the eyes go
        public float Guard;             // fists up
        public float Block;             // forearms together in front of the face
        public float Shove;             // both hands pushed out
        public float Kneel;             // down on the hurt leg's knee
        public float Clutch;            // free hand on ClutchAt
        public Vector3 ClutchAt;
        public int ClutchWith = -1;     // 0 left, 1 right, -1 whichever is free
        public bool HasGun = true, GunInLeft;
        public bool HurtArmL, HurtArmR, HurtLegL, HurtLegR;

        // A punch: wound up, then out to the target. Not eased: the brain drives the timing.
        public int StrikeHand = -1;     // 0 left, 1 right, -1 none
        public float WindUp, Extend;
        public bool Hook;               // comes round the side
        public Vector3 StrikeAt;

        // Held by the player: the chest goes with the hand.
        public bool Held;
        public Vector3 HeldAt, Pull;
        public float Struggle;

        public readonly BodySize Size;
        public readonly BodyPose Pose = new BodyPose();
        /// <summary>Where the gun points (unit, room space).</summary>
        public Vector3 GunDir = Vector3.forward;

        /// <summary>How hard a foot came down in this step: 0 when none did. For the sound of it.</summary>
        public float Landed;
        /// <summary>1 = lifting the feet over someone on the floor.</summary>
        public float StepOver;

        struct Foot { public Vector3 Pos, From; public float T, Yaw, FromYaw; public bool Swing; }
        readonly Foot[] _feet = new Foot[2];
        readonly Vector3[] _hand = new Vector3[2];     // in the torso's frame, eased
        // Springs: value and speed. Torso and head in degrees (x forward, y turn, z left), hips in metres.
        Vector3 _torso, _torsoV, _head, _headV, _push, _pushV;
        float _crouch, _lean, _aim, _guard, _block, _shove, _kneel, _clutch, _time, _recoil, _turn, _reach;
        Vector3 _moving;                               // speed over the floor, eased, for where the feet go
        readonly Vector3[] _elbow = new Vector3[2];    // which way each elbow points, in the torso's frame, eased
        bool _started;

        public BodyMotion(BodySize size) { Size = size; }

        /// <summary>A hit or a jolt. <paramref name="dir"/> is the way it pushes; strength 1 is a pistol round.</summary>
        public void Jolt(string region, Vector3 dir, float strength)
        {
            Vector3 l = Quaternion.Inverse(Quaternion.Euler(0f, Yaw, 0f)) * dir;
            switch (region)
            {
                case "head":
                    _headV += new Vector3(l.z * 800f, l.x * 450f, -l.x * 600f) * strength;
                    _torsoV += new Vector3(l.z * 260f, l.x * 120f, -l.x * 200f) * strength;
                    break;
                case "arm_l":
                case "arm_r":
                    float side = region == "arm_l" ? 1f : -1f;
                    _torsoV += new Vector3(l.z * 160f, side * l.z * 620f, -l.x * 200f) * strength;   // that shoulder is knocked round
                    break;
                case "leg_l":
                case "leg_r":
                    _torsoV += new Vector3(420f, 0f, region == "leg_l" ? 240f : -240f) * strength;  // folds over the leg
                    _pushV += new Vector3(0f, -0.9f, 0f) * strength;
                    break;
                default:
                    _torsoV += new Vector3(l.z * 480f, l.x * 160f, -l.x * 420f) * strength;
                    _pushV += Flat(dir).normalized * (2.2f * strength);
                    _headV += new Vector3(-l.z * 420f, 0f, l.x * 250f) * strength;                 // the head lags behind
                    break;
            }
        }

        public void Recoil() => _recoil = 1f;

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static float Ease(float now, float want, float perSecond, float dt) => Mathf.MoveTowards(now, want, perSecond * dt);
        static float Smooth(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }

        static void Spring(ref Vector3 x, ref Vector3 v, float stiffness, float damping, float dt)
        {
            v += (-x * stiffness - v * damping) * dt;
            x += v * dt;
        }

        public void Step(float dt)
        {
            dt = Mathf.Min(dt, 0.05f);   // a long frame must not blow up the springs
            _time += dt;
            Landed = 0f;
            for (int i = 0; i < 3; i++)
            {
                Spring(ref _torso, ref _torsoV, 130f, 15f, dt / 3f);
                Spring(ref _head, ref _headV, 190f, 17f, dt / 3f);
                Spring(ref _push, ref _pushV, 110f, 15f, dt / 3f);
            }
            _torso = Limit(_torso, 38f);
            _head = Limit(_head, 48f);
            _push = Limit(_push, 0.2f);
            _crouch = Ease(_crouch, Crouch, 2.8f, dt);
            _lean = Ease(_lean, Lean, 3.5f, dt);
            _aim = Ease(_aim, HasGun ? Aim : 0f, 3.2f, dt);
            _guard = Ease(_guard, Guard, 4f, dt);
            _block = Ease(_block, Block, 9f, dt);
            _shove = Ease(_shove, Shove, 9f, dt);
            _kneel = Ease(_kneel, Kneel, 4.5f, dt);
            _clutch = Ease(_clutch, Clutch, 6f, dt);
            _recoil = Ease(_recoil, 0f, 6f, dt);

            _moving = _started ? Vector3.Lerp(_moving, Flat(Velocity), 1f - Mathf.Exp(-16f * dt)) : Flat(Velocity);
            Feet(dt);
            Trunk(dt);
            Arms(dt);
            _started = true;
        }

        static Vector3 Limit(Vector3 v, float max) => v.magnitude > max ? v.normalized * max : v;

        // ------------------------------------------------------------------ feet

        float Low => Mathf.Max(Smooth(_crouch), Smooth(_kneel) * 0.75f);

        /// <summary>Where a foot belongs when standing still. The foot opposite the strong hand leads.</summary>
        Vector3 Home(int i, float moving)
        {
            float side = i == 0 ? -1f : 1f;
            float ready = Mathf.Max(Mathf.Max(_aim, _guard), Low);
            bool rightLeads = _kneel > 0.05f ? HurtLegL && !HurtLegR : GunInLeft;
            float lead = (i == 1) == rightLeads ? 1f : -1f;
            float wide = Size.HipHalf + Mathf.Lerp(0.03f, 0.07f, ready * (1f - moving));
            float stagger = lead * Mathf.Lerp(0.03f, Mathf.Lerp(0.14f, 0.24f, Low), ready) * (1f - moving * 0.8f);
            return Root + Quaternion.Euler(0f, Yaw, 0f) * new Vector3(side * wide, 0f, stagger);
        }

        void Feet(float dt)
        {
            Vector3 v = _moving;
            float speed = v.magnitude, moving = Mathf.Clamp01(speed / 0.4f);
            float swing = Mathf.Lerp(0.42f, 0.27f, speed / 2f);
            if (!_started)
                for (int i = 0; i < 2; i++) { _feet[i].Pos = Home(i, moving); _feet[i].Yaw = Yaw; }

            // Which planted foot has been left behind the most?
            int next = -1;
            float worst = 0f;
            for (int i = 0; i < 2; i++)
            {
                if (_feet[i].Swing) continue;
                var other = _feet[1 - i];
                if (other.Swing && !(speed > 1.2f && other.T > 0.85f)) continue;
                Vector3 off = _feet[i].Pos - Home(i, moving);
                float behind = speed > 0.05f ? -Vector3.Dot(off, v / speed) : 0f;
                float across = speed > 0.05f ? (off + v / speed * behind).magnitude : off.magnitude;
                float need = Mathf.Max(speed > 0.05f ? behind / Mathf.Max(0.05f, speed * swing * 0.5f) : 0f, across / 0.12f);
                need = Mathf.Max(need, Mathf.Abs(Mathf.DeltaAngle(_feet[i].Yaw, Yaw)) / 28f);
                if (need > 1f && need > worst) { worst = need; next = i; }
            }
            if (next >= 0)
            {
                _feet[next].Swing = true;
                _feet[next].T = 0f;
                _feet[next].From = _feet[next].Pos;
                _feet[next].FromYaw = _feet[next].Yaw;
            }
            for (int i = 0; i < 2; i++)
            {
                if (!_feet[i].Swing) continue;
                bool sore = i == 0 ? HurtLegL : HurtLegR;
                _feet[i].T += dt / (sore ? swing * 1.25f : swing);
                float t = Mathf.Min(1f, _feet[i].T);
                Vector3 to = Home(i, moving) + v * (swing * (1f - t) + swing * 0.5f);
                _feet[i].Pos = Vector3.Lerp(_feet[i].From, to, Smooth(t));
                _feet[i].Pos.y += (1f - 0.6f * Low) * Mathf.Sin(t * Mathf.PI) * (sore ? 0.02f : 0.05f + 0.045f * speed) + Mathf.Sin(t * Mathf.PI) * 0.17f * StepOver;
                _feet[i].Yaw = Mathf.LerpAngle(_feet[i].FromYaw, Yaw, Smooth(t));
                if (t >= 1f) { Landed = Mathf.Clamp01(0.35f + speed * 0.35f); _feet[i].Swing = false; _feet[i].Pos.y = Root.y; }
            }
        }

        // ------------------------------------------------------------------ hips, spine, head, legs

        void Trunk(float dt)
        {
            var yaw = Quaternion.Euler(0f, Yaw, 0f);
            Vector3 local = Quaternion.Inverse(yaw) * _moving;
            float speed = local.magnitude;
            float down = Smooth(_crouch), knee = Smooth(_kneel);
            var P = Pose.P;

            // Hips: over the feet, bobbing with the steps, dipping on a hurt leg.
            float stand = Size.Leg * 0.965f + Size.Ankle;
            float ready = Mathf.Max(_aim, _guard);
            float height = Mathf.Lerp(stand - 0.05f * ready - 0.02f * speed, Size.Leg * 0.44f, down);
            height = Mathf.Min(height, Mathf.Lerp(stand, Size.LowerLeg + 0.12f, knee));
            float bob = 0f, sway = 0f;
            for (int i = 0; i < 2; i++)
                if (_feet[i].Swing)
                {
                    float s = Mathf.Sin(Mathf.Min(1f, _feet[i].T) * Mathf.PI);
                    bob += s * 0.018f * Mathf.Min(1.5f, speed);
                    sway += s * (i == 0 ? 0.022f : -0.022f);                       // onto the standing leg
                    bool onSoreLeg = i == 0 ? HurtLegR : HurtLegL;
                    if (onSoreLeg) { bob -= s * 0.07f; sway *= 2f; }
                }
            Vector3 mid = (Flat(_feet[0].Pos) + Flat(_feet[1].Pos)) * 0.5f;
            Vector3 hips = Vector3.Lerp(Flat(Root), mid, 0.35f) + Vector3.up * (Root.y + height + bob + Mathf.Sin(_time * 1.7f) * 0.004f);
            hips += yaw * new Vector3(sway + _lean * 0.1f, 0f, -0.1f * down) + _push;
            if (Held) hips += Limit(Flat(Pull), 0.25f) * 0.35f;

            // Never further from a foot than the leg reaches.
            for (int i = 0; i < 2; i++)
            {
                Vector3 joint = hips + yaw * new Vector3((i == 0 ? -1f : 1f) * Size.HipHalf, 0f, 0f);
                Vector3 ankle = _feet[i].Pos + Vector3.up * Size.Ankle;
                float reach = Size.Leg * 0.99f, flat = Mathf.Min(reach * 0.98f, Flat(joint - ankle).magnitude);
                hips.y = Mathf.Min(hips.y, ankle.y + Mathf.Sqrt(reach * reach - flat * flat));
            }
            P[J.Hips] = hips;

            // Torso: leans into movement and cover, turns with punches, thrown about by hits.
            float strikeTurn = 0f, strikeLean = 0f;
            if (StrikeHand >= 0)
            {
                float s = StrikeHand == 1 ? 1f : -1f;
                strikeTurn = s * (28f * WindUp * (1f - Extend) - (Hook ? 48f : 36f) * Extend);
                strikeLean = 10f * Extend - 5f * WindUp * (1f - Extend);
            }
            float blade = (GunInLeft ? -1f : 1f) * (18f * _guard + 6f * _aim) * (StrikeHand >= 0 ? 1f - Extend : 1f);   // strong side back
            float follow = _started ? 1f - Mathf.Exp(-26f * dt) : 1f;
            _turn += (blade + strikeTurn - _turn) * follow;
            _reach += (strikeLean - _reach) * follow;
            float pitch = local.z * 5f + 4f * ready + 58f * down + 16f * knee + _reach + 9f * _shove + 6f * _block;
            float roll = -local.x * 4f - _lean * 20f;
            float wriggle = Held ? Struggle * Mathf.Sin(_time * 17f) : 0f;
            Vector3 swing = Vector3.zero;
            if (Held)
            {
                Vector3 pull = Quaternion.Inverse(yaw) * Limit(Pull, 0.4f);
                swing = new Vector3(pull.z * 55f, 0f, -pull.x * 55f);
            }
            pitch = Mathf.Clamp(pitch + _torso.x + swing.x, -40f, 78f);
            roll = Mathf.Clamp(roll + _torso.z + swing.z + wriggle * 5f, -40f, 40f);
            float turn = Mathf.Clamp(_turn + _torso.y + wriggle * 14f, -70f, 70f);
            float breath = Mathf.Sin(_time * 1.7f) * 0.8f;
            Pose.Pelvis = yaw * Quaternion.Euler(pitch * 0.35f, turn * 0.35f, roll * 0.35f);
            Pose.Torso = yaw * Quaternion.Euler(pitch + breath, turn, roll);
            // The back bends: the lower half follows the pelvis more, the upper half the torso.
            P[J.Chest] = hips + (Pose.Pelvis * Vector3.up * 0.4f + Pose.Torso * Vector3.up * 0.6f).normalized * Size.Spine;

            // Head: eyes on the target, as far as a neck turns.
            Vector3 guess = P[J.Chest] + Pose.Torso * Vector3.up * Size.Neck;
            Vector3 look = AimAt - guess;
            Vector3 flatLook = Flat(look).sqrMagnitude > 1e-4f ? look : yaw * Vector3.forward;
            float lookYaw = Mathf.Atan2(flatLook.x, flatLook.z) * Mathf.Rad2Deg;
            float lookPitch = -Mathf.Atan2(flatLook.y, Flat(flatLook).magnitude) * Mathf.Rad2Deg;
            lookYaw = Yaw + Mathf.Clamp(Mathf.DeltaAngle(Yaw, lookYaw), -75f, 75f);
            lookPitch = Mathf.Clamp(lookPitch + 8f * _guard, -35f, 40f);
            Pose.Skull = Quaternion.Euler(lookPitch + _head.x, lookYaw + _head.y, _head.z + roll * 0.3f);
            P[J.Head] = P[J.Chest] + (Pose.Torso * Vector3.up + Pose.Skull * Vector3.up).normalized * Size.Neck;

            // Legs.
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Vector3 joint = hips + Pose.Pelvis * new Vector3(side * Size.HipHalf, 0f, 0f);
                float back = Mathf.Clamp01(0.5f - Vector3.Dot(_feet[i].Pos - _feet[1 - i].Pos, yaw * Vector3.forward) / 0.2f);   // 1 = this foot is behind
                float heel = 0.1f * Low * back;                                               // kneeling: up on the toes behind
                float t = _feet[i].Swing ? Mathf.Min(1f, _feet[i].T) : 1f;
                float toes = _feet[i].Swing ? Mathf.Sin(t * Mathf.PI * 2f) * (10f + 14f * speed) : 0f;   // push off, then heel first
                Vector3 ankle = _feet[i].Pos + Vector3.up * (Size.Ankle + heel);
                var foot = Quaternion.Euler(Mathf.Clamp(toes + heel * 420f, -30f, 55f), _feet[i].Yaw + side * 7f, 0f);
                Vector3 pole = yaw * new Vector3(side * (0.12f + 0.35f * Low * Mathf.Lerp(1f, 0.2f, back)), Mathf.Lerp(0.25f, -0.35f, back) * Low, 1f);
                int h = i == 0 ? J.HipL : J.HipR, limb = i == 0 ? BodyPose.LegL : BodyPose.LegR;
                Bend(limb, joint, ankle, Size.UpperLeg, Size.LowerLeg, pole, yaw, dt, out var k, out var end);
                float under = Root.y + 0.06f - k.y;
                if (under > 0f)                                                                // a knee rests on the floor, never in it
                {
                    Bend(limb, joint, ankle, Size.UpperLeg, Size.LowerLeg, pole + Vector3.up * (under * 8f), yaw, dt, out k, out end);
                }
                _hinge[limb] = Quaternion.Inverse(yaw) * Pose.Hinge[limb];
                P[h] = joint; P[h + 1] = k; P[h + 2] = end;
                if (i == 0) Pose.FootL = foot; else Pose.FootR = foot;
            }
        }

        readonly Vector3[] _hinge = new Vector3[4];    // last frame's, in the body's frame

        /// <summary>Bends a limb, but turns its elbow or knee round no faster than a joint can (a folded limb would flip over otherwise).</summary>
        void Bend(int limb, Vector3 a, Vector3 target, float upper, float lower, Vector3 pole, Quaternion yaw, float dt, out Vector3 mid, out Vector3 end)
        {
            BodyPose.Solve(a, target, upper, lower, pole, out mid, out end, out Pose.Hinge[limb]);
            if (!_started) return;
            Vector3 was = yaw * _hinge[limb], now = Pose.Hinge[limb];
            float angle = Quaternion.Angle(Quaternion.identity, Quaternion.FromToRotation(was, now)), most = 700f * dt;
            if (angle <= most) return;
            Vector3 part = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(was, now), most / angle) * was;
            BodyPose.Solve(a, target, upper, lower, Vector3.Cross((target - a).normalized, part), out mid, out end, out Pose.Hinge[limb]);
        }

        // ------------------------------------------------------------------ arms and gun

        void Arms(float dt)
        {
            var P = Pose.P;
            var toTorso = Quaternion.Inverse(Pose.Torso);
            Vector3 chest = P[J.Chest];
            var yaw = Quaternion.Euler(0f, Yaw, 0f);
            Vector3 aimDir = (AimAt - chest).sqrMagnitude > 1e-4f ? (AimAt - chest).normalized : yaw * Vector3.forward;
            int gunHand = GunInLeft ? 0 : 1;

            Vector3 ready = (yaw * new Vector3(GunInLeft ? 0.25f : -0.25f, -0.75f, 1f)).normalized;    // muzzle down and across
            GunDir = Vector3.Lerp(ready, aimDir + Vector3.up * (_recoil * 0.22f), Smooth(_aim)).normalized;
            Vector3 gunGrip = Vector3.zero;

            for (int n = 0; n < 2; n++)
            {
                int i = n == 0 ? gunHand : 1 - gunHand;      // the gun hand first: the other one supports it
                float s = i == 0 ? -1f : 1f;
                bool sore = i == 0 ? HurtArmL : HurtArmR;
                Vector3 shoulder = chest + Pose.Torso * new Vector3(s * Size.ShoulderHalf, -Size.ShoulderDrop, 0f);
                P[i == 0 ? J.ShL : J.ShR] = shoulder;

                // Everything as points in the torso's frame, from the base of the neck.
                Vector3 opposite = Quaternion.Inverse(yaw) * (_feet[1 - i].Pos - Root);
                Vector3 want = new Vector3(s * (Size.ShoulderHalf + 0.07f), -Size.ShoulderDrop - Size.Arm * 0.93f, 0.05f + opposite.z * 0.55f);   // hanging, swinging with the far foot
                if (HasGun && i == gunHand)
                {
                    want = new Vector3(s * 0.08f, -0.34f, 0.27f);
                    Vector3 up = toTorso * (aimDir * (Size.Arm * 0.92f - 0.07f * _recoil) + Vector3.up * (-0.05f + 0.05f * _recoil));
                    want = Vector3.Lerp(want, up, Smooth(_aim));
                    gunGrip = want;
                }
                else if (HasGun && !sore) want = gunGrip + toTorso * (yaw * new Vector3(s * 0.05f, -0.035f, -0.01f));
                want = Vector3.Lerp(want, new Vector3(s * 0.12f, i == gunHand ? 0.03f : 0.06f, i == gunHand ? 0.25f : 0.36f), Smooth(_guard));
                want = Vector3.Lerp(want, new Vector3(s * 0.075f, 0.1f, 0.25f), Smooth(_block));
                want = Vector3.Lerp(want, new Vector3(s * 0.14f, -0.1f, 0.5f), Smooth(_shove));
                if (_clutch > 0f && (ClutchWith >= 0 ? i == ClutchWith : i != gunHand || !HasGun)) want = Vector3.Lerp(want, toTorso * (ClutchAt - chest), Smooth(_clutch));
                if (Held && !sore && i != StrikeHand)
                {
                    want = toTorso * (HeldAt - chest) + new Vector3(s * 0.05f, -0.02f, 0f);   // pulling at the hand that holds him
                    want.z = Mathf.Max(want.z, 0.22f);
                }
                float quick = 14f;
                if (sore)
                {
                    // Hangs straight down whatever the torso does.
                    want = toTorso * (shoulder - chest + Vector3.down * (Size.Arm * 0.96f) + yaw * new Vector3(s * 0.04f, 0f, 0.05f));
                    quick = 9f;
                }
                if (i == StrikeHand)
                {
                    Vector3 cocked = Hook ? new Vector3(s * 0.42f, -0.06f, 0.16f) : new Vector3(s * 0.24f, -0.12f, 0.17f);
                    Vector3 hit = toTorso * (StrikeAt - chest);
                    want = Vector3.Lerp(want, cocked, Smooth(WindUp));
                    Vector3 path = Vector3.Lerp(want, hit, Smooth(Extend));
                    if (Hook) path += new Vector3(s * 0.22f * Mathf.Sin(Extend * Mathf.PI), 0f, 0f);
                    want = path;
                    quick = Extend > 0f ? 60f : 16f;
                }
                _hand[i] = _started ? Vector3.Lerp(_hand[i], want, 1f - Mathf.Exp(-quick * dt)) : want;

                Vector3 target = chest + Pose.Torso * _hand[i];
                target.y = Mathf.Max(target.y, Root.y + 0.05f);
                float outward = i == StrikeHand && Hook ? 1.4f : 0.55f;
                Vector3 poke = new Vector3(s * outward, i == StrikeHand && Hook ? 0.1f : -1f, -0.35f);
                _elbow[i] = _started ? Vector3.Lerp(_elbow[i], poke, 1f - Mathf.Exp(-12f * dt)) : poke;
                Vector3 pole = Pose.Torso * _elbow[i];
                int sh = i == 0 ? J.ShL : J.ShR, limb = i == 0 ? BodyPose.ArmL : BodyPose.ArmR;
                Bend(limb, shoulder, target, Size.UpperArm, Size.LowerArm, pole, yaw, dt, out P[sh + 1], out P[sh + 2]);
                // Fists up or held: the gun goes where the forearm points instead of being aimed.
                if (i == gunHand) GunDir = Vector3.Lerp(GunDir, (P[sh + 2] - P[sh + 1]).normalized, Mathf.Max(Smooth(_guard), Held || StrikeHand >= 0 ? 1f : 0f) * (1f - Smooth(_aim))).normalized;
                _hinge[limb] = Quaternion.Inverse(yaw) * Pose.Hinge[limb];
            }
        }
    }
}

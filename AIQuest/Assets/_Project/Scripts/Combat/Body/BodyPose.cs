using UnityEngine;

namespace Ri.AIQuest.Combat
{
    /// <summary>The joints a fighter's body is described by. Left and right are the character's own.</summary>
    public static class J
    {
        public const int Hips = 0, Chest = 1, Head = 2;            // hip centre, base of the neck, middle of the skull
        public const int ShL = 3, ElL = 4, HaL = 5, ShR = 6, ElR = 7, HaR = 8;
        public const int HipL = 9, KnL = 10, FtL = 11, HipR = 12, KnR = 13, FtR = 14;
        public const int Count = 15;
    }

    /// <summary>Bone lengths in metres. Measured from the rig, so any humanoid model works.</summary>
    public class BodySize
    {
        public float HipHalf = 0.1f, Spine = 0.5f, Neck = 0.21f;
        public float ShoulderHalf = 0.19f, ShoulderDrop = 0.05f;
        public float UpperArm = 0.29f, LowerArm = 0.27f;
        public float UpperLeg = 0.44f, LowerLeg = 0.43f, Ankle = 0.08f;
        public float Leg => UpperLeg + LowerLeg;
        public float Arm => UpperArm + LowerArm;
    }

    /// <summary>
    /// One moment of a body: joint positions and the few directions positions can't give. In the room
    /// root's space. Written by <see cref="BodyMotion"/> (alive) or <see cref="BodyFall"/> (falling),
    /// read by <see cref="BodyRig"/> and the hit areas.
    /// </summary>
    public class BodyPose
    {
        public const int ArmL = 0, ArmR = 1, LegL = 2, LegR = 3;

        public readonly Vector3[] P = new Vector3[J.Count];
        public Quaternion Pelvis = Quaternion.identity, Torso = Quaternion.identity, Skull = Quaternion.identity;
        public Quaternion FootL = Quaternion.identity, FootR = Quaternion.identity;
        /// <summary>Each limb's hinge axis: cross(upper bone, lower bone) when bent.</summary>
        public readonly Vector3[] Hinge = { Vector3.up, Vector3.down, Vector3.right, Vector3.right };

        public static readonly int[,] Limbs =
        {
            { J.ShL, J.ElL, J.HaL }, { J.ShR, J.ElR, J.HaR }, { J.HipL, J.KnL, J.FtL }, { J.HipR, J.KnR, J.FtR },
        };

        /// <summary>
        /// Bends a two-bone limb from <paramref name="a"/> toward <paramref name="target"/>, the middle joint
        /// poking out toward <paramref name="pole"/>. Out of reach: stretches almost straight toward it.
        /// </summary>
        public static void Solve(Vector3 a, Vector3 target, float upper, float lower, Vector3 pole, out Vector3 mid, out Vector3 end, out Vector3 hinge)
        {
            Vector3 to = target - a;
            float d = to.magnitude;
            Vector3 axis = d > 1e-4f ? to / d : Vector3.down;
            d = Mathf.Clamp(d, Mathf.Abs(upper - lower) + 0.02f, (upper + lower) * 0.995f);
            Vector3 side = pole - axis * Vector3.Dot(pole, axis);
            if (side.sqrMagnitude < 1e-6f)
            {
                side = Vector3.forward - axis * axis.z;
                if (side.sqrMagnitude < 1e-3f) side = Vector3.up - axis * axis.y;
            }
            side.Normalize();
            float along = (upper * upper - lower * lower + d * d) / (2f * d);
            float height = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            mid = a + axis * along + side * height;
            end = a + axis * d;
            hinge = Vector3.Cross(side, axis).normalized;
        }

        /// <summary>A rotation whose up and right follow the two directions (right is corrected to be square to up).</summary>
        public static Quaternion Frame(Vector3 up, Vector3 right)
        {
            Vector3 forward = Vector3.Cross(right, up);
            return forward.sqrMagnitude > 1e-8f && up.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(forward.normalized, up.normalized) : Quaternion.identity;
        }

        public void CopyFrom(BodyPose o)
        {
            o.P.CopyTo(P, 0);
            o.Hinge.CopyTo(Hinge, 0);
            Pelvis = o.Pelvis; Torso = o.Torso; Skull = o.Skull; FootL = o.FootL; FootR = o.FootR;
        }
    }
}

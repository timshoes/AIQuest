using UnityEngine;

namespace Ri.AIQuest.Hands
{
    /// <summary>
    /// The bones of a hand, in metres, for a right hand lying flat: +Z to the fingertips, +Y out of the
    /// back of the hand, thumb on the -X side (the same way round as OpenXR hand joints). A left hand is
    /// the mirror image. Bone 0 is the wrist, then three per finger: thumb, index, middle, ring, little.
    /// </summary>
    public static class HandLayout
    {
        public const int Bones = 16, Fingers = 5;
        /// <summary>Middle of a closed grip, seen from the wrist: where a handle runs through the fist.</summary>
        public static readonly Vector3 Grip = new Vector3(0f, -0.03f, 0.07f);

        static readonly Vector3[] Roots =
        {
            new Vector3(-0.018f, -0.010f, 0.024f), new Vector3(-0.028f, 0.003f, 0.092f), new Vector3(-0.006f, 0.006f, 0.096f),
            new Vector3(0.0145f, 0.003f, 0.090f), new Vector3(0.033f, -0.004f, 0.080f),
        };
        static readonly float[,] Lengths = { { 0.042f, 0.033f, 0.027f }, { 0.043f, 0.026f, 0.022f }, { 0.047f, 0.030f, 0.023f }, { 0.043f, 0.028f, 0.023f }, { 0.034f, 0.021f, 0.020f } };
        static readonly float[] Fan = { 0f, -7f, -1f, 6f, 14f };

        public static int Bone(int finger, int joint) => 1 + finger * 3 + joint;

        /// <summary>Each bone against its parent (the wrist, or the bone before it), hand flat.</summary>
        public static void Rest(int finger, int joint, bool left, out Vector3 pos, out Quaternion rot)
        {
            pos = joint == 0 ? Roots[finger] : Vector3.forward * Lengths[finger, joint - 1];
            if (joint > 0) rot = Quaternion.identity;
            else if (finger == 0) rot = Quaternion.LookRotation(new Vector3(-0.62f, -0.12f, 0.78f), new Vector3(-0.62f, 0.62f, -0.4f));   // the thumb's nail faces out and up
            else rot = Quaternion.Euler(0f, Fan[finger], 0f);
            if (left) { pos.x = -pos.x; rot = new Quaternion(rot.x, -rot.y, -rot.z, rot.w); }
        }

        public static float Length(int finger, int joint) => Lengths[finger, joint];

        /// <summary>Radius of a finger at the start of a bone (joint 3 = the tip). A gloved hand, so a little thick.</summary>
        public static float Radius(int finger, int joint)
        {
            float r = finger == 0 ? 0.0135f : finger == 4 ? 0.0092f : finger == 2 ? 0.0112f : 0.0108f;
            return r * (joint == 0 ? 1f : joint == 1 ? 0.94f : joint == 2 ? 0.86f : 0.76f);
        }
    }

    /// <summary>How far each finger joint is bent, in degrees: thumb, index, middle, ring, little.</summary>
    public static class HandShapes
    {
        public static readonly float[] Relaxed = { 6, 10, 10, 14, 18, 10, 20, 24, 14, 24, 28, 16, 26, 30, 18 };
        public static readonly float[] Flat = { 0, 0, 0, 2, 4, 2, 2, 4, 2, 2, 4, 2, 4, 5, 3 };
        public static readonly float[] Fist = { 24, 40, 42, 80, 98, 58, 82, 100, 60, 82, 98, 58, 80, 94, 56 };
        public static readonly float[] Point = { 24, 40, 42, 4, 6, 4, 82, 100, 60, 82, 98, 58, 80, 94, 56 };
        public static readonly float[] Pistol = { 6, 14, 10, 22, 42, 24, 64, 80, 40, 66, 80, 40, 68, 78, 40 };
        public static readonly float[] PistolFire = { 6, 14, 10, 28, 62, 34, 64, 80, 40, 66, 80, 40, 68, 78, 40 };
        public static readonly float[] Grab = { 14, 24, 26, 46, 62, 34, 50, 66, 36, 52, 66, 36, 52, 62, 34 };
        public static readonly float[] HoldFlat = { -14, 30, 24, 3, 9, 10, 4, 10, 12, 5, 12, 14, 7, 16, 16 };
    }

    /// <summary>Where the wrist goes so that the hand really holds a thing, against that thing's own axes.</summary>
    public static class HandHolds
    {
        /// <summary>A handle through the fist: X forward, thumb up, as when a gun or a controller is held.</summary>
        public static Pose Handle(bool left, Vector3 middle, float pitch)
        {
            var rot = Quaternion.Euler(pitch, 0f, 0f) * Quaternion.LookRotation(Vector3.forward, left ? Vector3.left : Vector3.right);
            return new Pose(middle - rot * HandLayout.Grip, rot);
        }

        /// <summary>The pistol: barrel along +Z, pivot at the grip.</summary>
        public static Pose Pistol(bool left) => Handle(left, new Vector3(0f, -0.012f, -0.004f), 4f);

        /// <summary>A flat thing seen from its +Y side, top toward +Z: fingers behind it, thumb along its edge.</summary>
        public static Pose Flat(bool left, float halfWidth, float back)
        {
            float s = left ? -1f : 1f;
            var rot = Quaternion.LookRotation(new Vector3(-0.62f * s, -0.04f, 0.78f), Vector3.down);
            // The palm (about 2 cm in front of the bones) touches the back, near the lower corner.
            return new Pose(new Vector3(s * (halfWidth - 0.012f), back - 0.0225f, -0.04f) - rot * new Vector3(0f, 0f, 0.07f), rot);
        }
    }
}

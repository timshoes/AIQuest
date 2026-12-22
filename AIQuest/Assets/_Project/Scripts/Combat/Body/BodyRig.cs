using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Ri.AIQuest.Combat
{
    /// <summary>
    /// Connects a <see cref="BodyPose"/> to the bones of a humanoid model. Finds the bones by name
    /// (Mixamo, Tripo, Blender and Unity styles), measures the model in the pose it arrives in (T or A),
    /// and turns each bone from there, so any skeleton with any bone axes works. Needs no Animator,
    /// clips or Avatar. The model must face +Z with straight elbows and knees.
    /// </summary>
    public class BodyRig
    {
        class Limb
        {
            public Transform Upper, Lower;
            public Quaternion UpperBind, LowerBind;     // bone rotation in the root's space, as it arrived
            public Quaternion UpperFrame, LowerFrame;   // the direction each one pointed then, undone
            public float UpperLength, LowerLength;
        }

        public readonly BodySize Size = new BodySize();
        public Transform HandL { get; private set; }
        public Transform HandR { get; private set; }
        public Transform Head { get; private set; }

        readonly Limb[] _limbs = new Limb[4];
        readonly List<Transform> _spine = new List<Transform>();
        readonly List<Quaternion> _spineBind = new List<Quaternion>();
        Transform _hips, _neck, _footL, _footR;
        Quaternion _hipsBind, _neckBind, _headBind, _footLBind, _footRBind;
        Vector3 _hipsOffset;

        BodyRig() { }

        /// <summary>Null if a needed bone is missing; <paramref name="problem"/> says which, and lists what is there.</summary>
        public static BodyRig Build(Transform root, out string problem)
        {
            var names = new Dictionary<string, Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>())
            {
                string n = Plain(t.name);
                if (n.Length > 0 && !names.ContainsKey(n)) names[n] = t;
            }
            var missing = new List<string>();
            Transform Find(string what, params string[] options)
            {
                foreach (var o in options) if (names.TryGetValue(o, out var t)) return t;
                missing.Add(what);
                return null;
            }
            Transform Side(string what, bool left, params string[] options)
            {
                string word = left ? "left" : "right", letter = left ? "l" : "r";
                return Find((left ? "Left " : "Right ") + what, options.SelectMany(o => new[] { word + o, o + word, letter + o, o + letter }).ToArray());
            }

            var rig = new BodyRig();
            rig._neck = Find("Neck", "neck", "neck1", "neck01", "necktwist01", "neck0", "neck00", "necktwist1");
            rig.Head = Find("Head", "head");
            var foot = new Transform[2];
            var hand = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                rig._limbs[i] = new Limb
                {
                    Upper = Side("UpperArm", left, "upperarm", "armupper", "uparm", "arm"),
                    Lower = Side("LowerArm", left, "lowerarm", "forearm", "armlower", "elbow"),
                };
                hand[i] = Side("Hand", left, "hand", "wrist");
                rig._limbs[i + 2] = new Limb
                {
                    Upper = Side("UpperLeg", left, "upperleg", "upleg", "thigh", "legupper"),
                    Lower = Side("LowerLeg", left, "lowerleg", "calf", "shin", "leglower", "leg", "knee"),
                };
                foot[i] = Side("Foot", left, "foot", "ankle");
            }
            if (missing.Count > 0)
            {
                problem = $"missing {string.Join(", ", missing)}; bones found: {string.Join(", ", root.GetComponentsInChildren<Transform>().Select(t => t.name).Take(80))}";
                return null;
            }
            rig.HandL = hand[0]; rig.HandR = hand[1];
            rig._footL = foot[0]; rig._footR = foot[1];

            // The hips are whatever carries both legs and the neck, whatever it is called.
            Transform hips = rig._neck.parent;
            while (hips != null && !(Under(rig._limbs[2].Upper, hips) && Under(rig._limbs[3].Upper, hips))) hips = hips.parent;
            if (hips == null || hips == root) { problem = "the legs and the neck don't share a hip bone"; return null; }
            rig._hips = hips;
            for (var t = rig._neck.parent; t != hips; t = t.parent) rig._spine.Insert(0, t);

            // Measure, in the root's space.
            Vector3 At(Transform t) => root.InverseTransformPoint(t.position);
            Quaternion undo = Quaternion.Inverse(root.rotation);
            Quaternion Turn(Transform t) => undo * t.rotation;
            var s = rig.Size;
            Vector3 legL = At(rig._limbs[2].Upper), legR = At(rig._limbs[3].Upper), neck = At(rig._neck), head = At(rig.Head);
            Vector3 middle = (legL + legR) * 0.5f, armL = At(rig._limbs[0].Upper), armR = At(rig._limbs[1].Upper);
            if (legL.x > legR.x) { problem = "left and right are swapped, or the model faces away from +Z"; return null; }
            s.HipHalf = (legR - legL).magnitude * 0.5f;
            s.Spine = neck.y - middle.y;
            s.Neck = (head - neck).magnitude + 0.1f;              // the head bone sits at the base of the skull
            s.ShoulderHalf = (armR.x - armL.x) * 0.5f;
            s.ShoulderDrop = neck.y - (armL.y + armR.y) * 0.5f;
            s.Ankle = Mathf.Clamp((At(foot[0]).y + At(foot[1]).y) * 0.5f, 0.03f, 0.2f);
            for (int i = 0; i < 4; i++)
            {
                var l = rig._limbs[i];
                Vector3 a = At(l.Upper), b = At(l.Lower), c = At(i < 2 ? hand[i] : foot[i - 2]);
                Vector3 folds = i < 2 ? Vector3.forward : Vector3.back;   // elbows bring the hand forward, knees take the foot back
                l.UpperLength = (b - a).magnitude;
                l.LowerLength = (c - b).magnitude;
                l.UpperBind = Turn(l.Upper);
                l.LowerBind = Turn(l.Lower);
                l.UpperFrame = Quaternion.Inverse(Along(b - a, Vector3.Cross(b - a, folds)));
                l.LowerFrame = Quaternion.Inverse(Along(c - b, Vector3.Cross(c - b, folds)));
            }
            s.UpperArm = (rig._limbs[0].UpperLength + rig._limbs[1].UpperLength) * 0.5f;
            s.LowerArm = (rig._limbs[0].LowerLength + rig._limbs[1].LowerLength) * 0.5f;
            s.UpperLeg = (rig._limbs[2].UpperLength + rig._limbs[3].UpperLength) * 0.5f;
            s.LowerLeg = (rig._limbs[2].LowerLength + rig._limbs[3].LowerLength) * 0.5f;
            float tall = neck.y + s.Neck;
            if (tall < 1.2f || tall > 2.3f) { problem = $"the model is {tall:F2} m to the middle of the head: set the Scale in the prop slot"; return null; }
            rig._hipsOffset = At(hips) - middle;
            rig._hipsBind = Turn(hips);
            rig._neckBind = Turn(rig._neck);
            rig._headBind = Turn(rig.Head);
            rig._footLBind = Straight(root, foot[0]) * Turn(foot[0]);
            rig._footRBind = Straight(root, foot[1]) * Turn(foot[1]);
            for (int i = 0; i < 2; i++) CloseHand(root, hand[i], At(hand[i]) - At(rig._limbs[i].Lower));
            foreach (var t in rig._spine) rig._spineBind.Add(Turn(t));
            problem = null;
            return rig;
        }

        /// <summary>Models often stand with their toes turned out: the turn that points this foot straight ahead.</summary>
        static Quaternion Straight(Transform root, Transform foot)
        {
            foreach (Transform t in foot)
            {
                if (!Plain(t.name).Contains("toe") && !Plain(t.name).Contains("ball")) continue;
                Vector3 d = root.InverseTransformPoint(t.position) - root.InverseTransformPoint(foot.position);
                if (d.z > 0.02f) return Quaternion.Euler(0f, -Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0f);
            }
            return Quaternion.identity;
        }

        /// <summary>
        /// Models arrive with open hands, palms down. Closes them into loose fists, which also hold the gun.
        /// The fingers stay so: they follow the hand.
        /// </summary>
        static void CloseHand(Transform root, Transform hand, Vector3 arm)
        {
            Vector3 palm = Vector3.down - arm.normalized * Vector3.Dot(Vector3.down, arm.normalized);
            if (palm.sqrMagnitude < 0.1f) return;   // arms hanging straight down: can't tell where the palm is
            foreach (Transform finger in hand)
            {
                bool thumb = Plain(finger.name).Contains("thumb"), index = Plain(finger.name).Contains("index");
                Transform t = finger;
                for (int joint = 0; joint < 3 && t != null && t.childCount > 0; joint++, t = t.GetChild(0))
                {
                    Vector3 d = root.InverseTransformPoint(t.GetChild(0).position) - root.InverseTransformPoint(t.position);
                    Vector3 axis = thumb ? Vector3.Cross(d, palm.normalized + arm.normalized * 0.6f) : Vector3.Cross(arm, palm);
                    if (axis.sqrMagnitude < 1e-8f) break;
                    float bend = thumb ? (joint == 0 ? 25f : 30f) : (joint == 0 ? 62f : joint == 1 ? 82f : 45f) * (index ? 0.8f : 1f);
                    t.rotation = root.rotation * Quaternion.AngleAxis(bend, axis.normalized) * Quaternion.Inverse(root.rotation) * t.rotation;
                }
            }
        }

        static string Plain(string name)
        {
            int colon = name.LastIndexOf(':');
            if (colon >= 0) name = name.Substring(colon + 1);
            var b = new StringBuilder();
            foreach (char c in name.ToLowerInvariant()) if (char.IsLetterOrDigit(c)) b.Append(c);
            string s = b.ToString();
            return s.StartsWith("mixamorig") ? s.Substring(9) : s;
        }

        static bool Under(Transform t, Transform ancestor)
        {
            for (; t != null; t = t.parent) if (t == ancestor) return true;
            return false;
        }

        static Quaternion Along(Vector3 dir, Vector3 hinge) => Quaternion.LookRotation(dir.normalized, hinge.normalized);

        /// <summary>Puts the bones in the pose. <paramref name="space"/> is the room root the pose is in.</summary>
        public void Apply(BodyPose pose, Transform space)
        {
            Quaternion room = space.rotation;
            Vector3 World(int joint) => space.TransformPoint(pose.P[joint]);

            _hips.rotation = room * pose.Pelvis * _hipsBind;
            _hips.position = World(J.Hips) + room * (pose.Pelvis * _hipsOffset);
            for (int i = 0; i < _spine.Count; i++)
                _spine[i].rotation = room * Quaternion.Slerp(pose.Pelvis, pose.Torso, (i + 1f) / _spine.Count) * _spineBind[i];
            // A real spine has more bends than the pose: bring the neck to its place and let the legs take it up.
            _hips.position += World(J.Chest) - _neck.position;
            _neck.rotation = room * Quaternion.Slerp(pose.Torso, pose.Skull, 0.5f) * _neckBind;
            Head.rotation = room * pose.Skull * _headBind;

            for (int i = 0; i < 4; i++)
            {
                var l = _limbs[i];
                Vector3 a = l.Upper.position, end = World(BodyPose.Limbs[i, 2]);
                Vector3 hinge = room * pose.Hinge[i];
                Vector3 pole = Vector3.Cross(end - a, hinge);
                BodyPose.Solve(a, end, l.UpperLength, l.LowerLength, pole, out var mid, out var tip, out var square);
                l.Upper.rotation = Along(mid - a, square) * l.UpperFrame * l.UpperBind;
                l.Lower.rotation = Along(tip - mid, square) * l.LowerFrame * l.LowerBind;
            }
            _footL.rotation = room * pose.FootL * _footLBind;
            _footR.rotation = room * pose.FootR * _footRBind;
        }
    }
}

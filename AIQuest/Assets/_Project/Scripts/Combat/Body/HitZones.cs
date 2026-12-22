using UnityEngine;

namespace Ri.AIQuest.Combat
{
    /// <summary>Marks a collider as part of a fighter: "head", "torso", "arm_l", "arm_r", "leg_l" or "leg_r".</summary>
    public class HitZone : MonoBehaviour
    {
        public Infiltrator Owner;
        public string Region;
    }

    /// <summary>
    /// The areas bullets and fists can hit, placed on the body every frame from its pose (not from the
    /// model), so they are the same for the stand-in and any real character.
    /// </summary>
    public class HitZones
    {
        static readonly (string region, int from, int to, float radius)[] Parts =
        {
            ("head", J.Head, J.Head, 0.13f), ("torso", J.Hips, J.Chest, 0.17f),
            ("arm_l", J.ShL, J.ElL, 0.065f), ("arm_l", J.ElL, J.HaL, 0.06f), ("arm_r", J.ShR, J.ElR, 0.065f), ("arm_r", J.ElR, J.HaR, 0.06f),
            ("leg_l", J.HipL, J.KnL, 0.09f), ("leg_l", J.KnL, J.FtL, 0.07f), ("leg_r", J.HipR, J.KnR, 0.09f), ("leg_r", J.KnR, J.FtR, 0.07f),
        };

        readonly CapsuleCollider[] _colliders = new CapsuleCollider[Parts.Length];

        public HitZones(Infiltrator owner)
        {
            var body = owner.gameObject.AddComponent<Rigidbody>();   // moved by code; tells physics these colliders move
            body.isKinematic = true;
            body.useGravity = false;
            for (int i = 0; i < Parts.Length; i++)
            {
                var go = new GameObject($"Hit {Parts[i].region}");
                go.transform.SetParent(owner.transform, false);
                var c = go.AddComponent<CapsuleCollider>();
                c.isTrigger = true;
                c.radius = Parts[i].radius;
                var zone = go.AddComponent<HitZone>();
                zone.Owner = owner;
                zone.Region = Parts[i].region;
                _colliders[i] = c;
            }
        }

        public void Follow(BodyPose pose, Transform space)
        {
            for (int i = 0; i < Parts.Length; i++)
            {
                Vector3 a = space.TransformPoint(pose.P[Parts[i].from]), b = space.TransformPoint(pose.P[Parts[i].to]);
                Vector3 d = b - a;
                var t = _colliders[i].transform;
                t.position = (a + b) * 0.5f;
                if (d.sqrMagnitude > 1e-6f) t.rotation = Quaternion.FromToRotation(Vector3.up, d);
                _colliders[i].height = d.magnitude + Parts[i].radius * 2f;
            }
        }

        public void Off() { foreach (var c in _colliders) if (c != null) c.enabled = false; }
    }
}

using UnityEngine;

namespace Ri.AIQuest.Combat
{
    /// <summary>
    /// An enemy shot: slow and visible on purpose (safety rule), so the player can see it coming and
    /// step aside. Flies straight at where the player's head was when it was fired. The player can
    /// also shoot it down.
    /// </summary>
    public class Projectile : MonoBehaviour
    {
        public float Speed = 3f;
        public float Life = 6f;
        public int Damage = 1;
        Vector3 _dir;
        float _age;

        public void Launch(Vector3 worldDir) { _dir = worldDir.normalized; }

        void Update()
        {
            _age += Time.deltaTime;
            float step = Speed * Time.deltaTime;
            var fx = RoomFx.Instance;
            // A miss ends in the real wall behind the player.
            if (_age > 0.15f && fx != null && fx.Trace(new Ray(transform.position, _dir), out Vector3 at, out Vector3 normal, out float d) && d < step)
            {
                fx.Impact(at, normal, 0.8f);
                Destroy(gameObject);
                return;
            }
            transform.position += _dir * step;
            if (_dir.sqrMagnitude > 0f) transform.rotation = Quaternion.LookRotation(_dir);
            var player = PlayerHealth.Instance;
            if (player != null && Vector3.Distance(transform.position, player.HeadPosition) < player.HitRadius)
            {
                player.Damage(Damage, "tracer");
                Destroy(gameObject);
                return;
            }
            if (_age > Life) Destroy(gameObject);
        }

        /// <summary>Shot down by the player.</summary>
        public void Intercept() { Destroy(gameObject); }
    }
}

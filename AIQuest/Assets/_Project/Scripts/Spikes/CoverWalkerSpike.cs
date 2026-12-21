using System.Collections;
using System.Linq;
using Ri.AIQuest.Room;
using UnityEngine;

namespace Ri.AIQuest.Spikes
{
    /// <summary>
    /// Spike E, clip 1: a capsule stand-in for a character hides crouched behind the best cover in the
    /// room (tall furniture, sofa preferred, on the far side from the player and inside the walls),
    /// stands and steps out to the side, waits, then ducks back. If occlusion
    /// works, the capsule disappears behind the real sofa. Lives under the room root, so all positions
    /// are in tracking space.
    /// </summary>
    public class CoverWalkerSpike : MonoBehaviour
    {
        const string Tag = "[Spike:CoverWalker]";

        public Transform Body;            // the capsule; scaled by the script
        public float StandHeight = 1.7f;
        public float Radius = 0.22f;
        public float WalkSpeed = 0.8f;
        public float HideSeconds = 2.5f;
        public float OutSeconds = 3f;

        IRoomProvider _provider;
        Coroutine _loop;
        public string Status { get; private set; } = "waiting for room";

        public void Bind(IRoomProvider provider)
        {
            if (_provider != null) _provider.RoomChanged -= OnRoom;
            _provider = provider;
            _provider.RoomChanged += OnRoom;
            if (_provider.Room != null) OnRoom(_provider.Room);
            if (Body != null) Body.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (_provider != null) _provider.RoomChanged -= OnRoom;
        }

        void OnRoom(RoomModel room)
        {
            if (!room.Furniture.Any())
            {
                Status = "no furniture in the room data: nothing to hide behind";
                Debug.LogWarning($"{Tag} {Status}");
                return;
            }
            if (_loop != null) StopCoroutine(_loop);
            _loop = StartCoroutine(Loop(room));
        }

        Vector3 PlayerLocal()
        {
            var cam = Camera.main;
            return cam != null ? transform.parent.InverseTransformPoint(cam.transform.position) : Vector3.zero;
        }

        IEnumerator Loop(RoomModel room)
        {
            HidingSpot last = null;
            while (true)
            {
                // Re-plan each cycle in case the player moved.
                var spots = HidingSpots.Find(room, PlayerLocal(), Radius);
                var spot = spots.FirstOrDefault();
                if (spot == null)
                {
                    Status = "no hiding spot found from where you stand: move around";
                    Debug.LogWarning($"{Tag} {Status}");
                    if (Body != null) Body.gameObject.SetActive(false);
                    yield return new WaitForSeconds(2f);
                    continue;
                }
                Body.gameObject.SetActive(true);
                float floor = Mathf.Min(spot.Hide.y, spot.Cover.BottomY);
                Vector3 hide = spot.Hide, outPos = spot.StepOut;
                hide.y = outPos.y = floor;
                if (last == null || last.Cover != spot.Cover)
                    Debug.Log($"{Tag} {spots.Count} hiding spots; using {spot}");
                last = spot;

                Status = $"hiding behind {spot.Cover.label}";
                SetPose(hide, spot.CrouchHeight);
                yield return new WaitForSeconds(HideSeconds);

                Status = "standing and stepping out";
                yield return Animate(hide, hide, spot.CrouchHeight, StandHeight, 0.4f);
                float dist = Vector3.Distance(hide, outPos);
                yield return Animate(hide, outPos, StandHeight, StandHeight, dist / WalkSpeed);
                Debug.Log($"{Tag} stepped out from behind {spot.Cover.label}");
                Status = "in view";
                yield return new WaitForSeconds(OutSeconds);

                Status = "ducking back into cover";
                yield return Animate(outPos, hide, StandHeight, StandHeight, dist / WalkSpeed);
                yield return Animate(hide, hide, StandHeight, spot.CrouchHeight, 0.4f);
            }
        }

        IEnumerator Animate(Vector3 from, Vector3 to, float h0, float h1, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                SetPose(Vector3.Lerp(from, to, k), Mathf.Lerp(h0, h1, k));
                yield return null;
            }
            SetPose(to, h1);
        }

        void SetPose(Vector3 feet, float height)
        {
            // Unity's capsule is 2 m tall and 1 m wide at scale 1, pivot in the middle.
            Body.localPosition = feet + Vector3.up * (height * 0.5f);
            Body.localScale = new Vector3(Radius * 2f, height * 0.5f, Radius * 2f);
            Vector3 look = PlayerLocal() - feet; look.y = 0f;
            if (look.sqrMagnitude > 1e-4f) Body.localRotation = Quaternion.LookRotation(look);
        }
    }
}

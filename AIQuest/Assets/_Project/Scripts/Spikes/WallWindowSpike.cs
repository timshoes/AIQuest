using System.Collections;
using System.Linq;
using Ri.AIQuest.Room;
using Ri.AIQuest.World;
using UnityEngine;

namespace Ri.AIQuest.Spikes
{
    /// <summary>
    /// Spike E, clip 3: the wall in front of the player opens as a window onto a dusk skyline seen
    /// from a high floor, holds, and closes again, on a loop. Key 4 / left Y opens or closes it by hand.
    /// </summary>
    public class WallWindowSpike : MonoBehaviour
    {
        const string Tag = "[Spike:WallWindow]";

        public WallRevealer Revealer;
        public string Which = "facing_player";
        public float FirstDelay = 4f;
        public float HoldSeconds = 8f;
        public float GapSeconds = 4f;
        public bool Loop = true;

        IRoomProvider _provider;
        Coroutine _loop;
        public string Status => Revealer == null ? "no revealer" : Revealer.Status;

        public void Bind(IRoomProvider provider)
        {
            if (_provider != null) _provider.RoomChanged -= OnRoom;
            _provider = provider;
            Revealer.Bind(provider);
            _provider.RoomChanged += OnRoom;
            if (_provider.Room != null) OnRoom(_provider.Room);
        }

        void OnDestroy()
        {
            if (_provider != null) _provider.RoomChanged -= OnRoom;
        }

        void OnRoom(RoomModel room)
        {
            if (!room.WithLabel("WALL").Any())
            {
                Debug.LogWarning($"{Tag} no WALL entities in the room data: cannot open a window [risk 1c]");
                return;
            }
            if (_loop != null) StopCoroutine(_loop);
            while (Revealer.OpenCount > 0) Revealer.CloseLast();
            if (Loop) _loop = StartCoroutine(Run());
        }

        /// <summary>Open the next wall, or close the last one if one is open (manual toggle).</summary>
        public void Toggle()
        {
            if (_loop != null) { StopCoroutine(_loop); _loop = null; }
            if (Revealer.OpenCount > 0) Revealer.CloseLast();
            else OpenOne();
        }

        void OpenOne()
        {
            var room = _provider?.Room;
            if (room == null) return;
            Vector3 player = PlayerLocal();
            var wall = Revealer.PickWall(Which, player);
            Revealer.OpenWall(wall, RoomCentre(room, player));
        }

        IEnumerator Run()
        {
            yield return new WaitForSeconds(FirstDelay);
            while (true)
            {
                OpenOne();
                yield return new WaitForSeconds(Revealer.OpenSeconds + HoldSeconds);
                Revealer.CloseLast();
                yield return new WaitForSeconds(Revealer.OpenSeconds + GapSeconds);
            }
        }

        static Vector3 RoomCentre(RoomModel room, Vector3 fallback)
        {
            var walls = room.WithLabel("WALL").ToList();
            if (walls.Count >= 2)
            {
                Vector3 c = Vector3.zero;
                foreach (var w in walls) c += w.center;
                return c / walls.Count;
            }
            var floor = room.WithLabel("FLOOR").FirstOrDefault();
            return floor != null ? floor.center : fallback;
        }

        Vector3 PlayerLocal()
        {
            var cam = Camera.main;
            return cam != null ? transform.parent.InverseTransformPoint(cam.transform.position) : Vector3.zero;
        }
    }
}

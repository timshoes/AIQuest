using System.Collections;
using System.Linq;
using Ri.AIQuest.Room;
using UnityEngine;

namespace Ri.AIQuest.Story
{
    // The way from the gallery down to the basement: a rope lift behind a gate (RopeLift), where the walls
    // have a clear stretch for it. Otherwise a door, and footsteps on stairs in the dark, as before.
    public partial class MansionSequence
    {
        const float ShaftHeight = 2.2f;

        RopeLift _lift;
        (WallPicker.Spot spot, float width)? _cameDown;      // where the lift stood, for the basement

        /// <summary>False if no wall has room for it; then the ordinary door is used.</summary>
        bool PlaceLift(Vector3 player, string to)
        {
            _lift = null;
            foreach (float width in new[] { 1.2f, 1.0f })
            {
                if (!FindWallSpot(width, true, 0f, player, _lastDoorWall, out var spot, "rope lift")) continue;
                _lift = StandLift(spot, width);
                _exit = new Door { To = to, Wall = spot.wall, Inward = spot.n, Base = spot.p + spot.n * 0.01f, Width = width, Height = ShaftHeight, Root = _lift.gameObject, Handle = _lift.Grip };
                _taken.Add((spot.p, width * 0.5f + 0.15f, spot.wall));
                _lastDoorWall = spot.wall;
                _lift.Started += () => StartCoroutine(HallCloses());
                _lift.Arrived += () => StartCoroutine(AtTheBottom(spot, width));
                Debug.Log($"{Tag} rope lift on {spot.wall.id}, {width:F1} m wide");
                return true;
            }
            Debug.Log($"{Tag} no clear stretch for the rope lift: a door, and stairs in the dark");
            return false;
        }

        RopeLift StandLift(WallPicker.Spot spot, float width)
        {
            Vector3 centre = spot.p + Vector3.up * ShaftHeight * 0.5f;
            Breacher.Open("glass", centre, spot.n, width, ShaftHeight, 0.05f);
            var view = Views.Build("lift_shaft", centre, spot.n, width, ShaftHeight, Room.FloorY);
            _pieces.Add(view);
            var go = new GameObject("Rope Lift");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = spot.p;
            go.transform.localRotation = Quaternion.LookRotation(spot.n);
            _pieces.Add(go);
            var lift = go.AddComponent<RopeLift>();
            float ceiling = Room.WithLabel("CEILING").Select(e => e.center.y - Room.FloorY).DefaultIfEmpty(2.5f).First();
            lift.Build(width, ShaftHeight, Mathf.Clamp(ceiling, 2.2f, 3.2f), view.transform.Find("View Mesh"), Views.FrameMaterial, SheetMaterial);
            lift.CreakClip = CreakClip;
            lift.BrakeClip = DoorClip;
            return lift;
        }

        /// <summary>Going down, the hall can't stay where it was: its opening closes as the shaft starts to move.</summary>
        IEnumerator HallCloses()
        {
            _stuck.Progress();
            if (_view == null) yield break;
            Vector3 at = _view.Value.centre;
            _view = null;
            var hall = Breacher.Openings.FirstOrDefault(o => (o.Centre - at).sqrMagnitude < 0.01f);
            if (hall != null) yield return Breacher.Close(hall, 0.8f);
        }

        IEnumerator AtTheBottom(WallPicker.Spot spot, float width)
        {
            _cameDown = (spot, width);
            yield return new WaitForSeconds(0.4f);
            if (_lift != null) yield return _lift.OpenGate(DoorClip);
            yield return new WaitForSeconds(OpenOnNextSeconds);
            _opened = _opened ?? _exit;       // then the dark second, and the basement
        }

        /// <summary>Now and then something moves in the shaft: the rope stirs, and one slow knock comes up from below.</summary>
        IEnumerator DraughtInTheShaft(RopeLift lift)
        {
            while (lift != null && lift.Down <= 0f)
            {
                yield return new WaitForSeconds(Random.Range(8f, 12f));
                if (lift == null || _visiting || lift.Down > 0f) continue;
                lift.Stir();
                yield return new WaitForSeconds(1.6f);
                if (lift != null) Staging.PlayOnce(lift.transform, SafeKnockClip, new Vector3(0f, -3f, -0.6f), 0.6f, 0.85f);
            }
        }

        /// <summary>In the basement the gate stands where the player came down, shut again, if nothing else needs that wall.</summary>
        void GateBehind()
        {
            if (_cameDown == null) return;
            var (spot, width) = _cameDown.Value;
            _cameDown = null;
            if (_taken.Any(t => (t.wall == null || t.wall == spot.wall) && RoomGeometry.Flat(t.p - spot.p).magnitude < width * 0.5f + t.half))
            {
                Debug.Log($"{Tag} no room left for the lift gate in the basement: left out");
                return;
            }
            _taken.Add((spot.p, width * 0.5f + 0.15f, spot.wall));
            var lift = StandLift(spot, width);
            if (lift.Shaft != null) lift.Shaft.localPosition += Vector3.up * 1.6f;      // bricks behind it, not the corridor
        }
    }
}

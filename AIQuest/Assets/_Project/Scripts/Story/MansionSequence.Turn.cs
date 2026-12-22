using System.Collections;
using System.Linq;
using Ri.AIQuest.Combat;
using Ri.AIQuest.Room;
using UnityEngine;

namespace Ri.AIQuest.Story
{
    // The turn-around door (docs/design/freer-story.md, section 2). Nothing rotates and nothing moves the
    // player. They open a door in a real wall, see the next room through it, and after less than a second of
    // dark the same place on the same wall is the inside of that door: the way they came in. The new room is
    // behind them, and a sound and a warm light ask them to turn. Times are starting values [UNVERIFIED].
    public partial class MansionSequence
    {
        const float OpenOnNextSeconds = 1.5f, FadeOutSeconds = 0.25f, DarkSeconds = 0.3f, HeadMoveLimit = 0.3f;
        const float CallAgainSeconds = 8f, TurnedDegrees = 100f;

        /// <summary>The door the player has just come through, for the room being built; null for an ordinary change.</summary>
        Door _cameIn;

        IEnumerator ThroughTheDoor(Door door)
        {
            SetState($"turn-around door to {door.To}");
            Staging.PlayOnce(transform, DoorClip, door.Base + Vector3.up, 0.7f);
            Staging.PlayOnce(transform, CreakClip, door.Base + Vector3.up * 1.2f, 0.8f);
            if (door.Shine != null) Destroy(door.Shine);
            if (door.Strip != null) door.Strip.Level = 0f;

            // One opening: the doorway, with the next room behind it. The leaf swings away from the player.
            Vector3 centre = door.Base + Vector3.up * door.Height * 0.5f;
            Breacher.Open("glass", centre, door.Inward, door.Width, door.Height, 0.05f);
            if (Views != null) _pieces.Add(Views.Build("study_glimpse", centre, door.Inward, door.Width, door.Height, Room.FloorY));
            for (float t = 0f; t < OpenOnNextSeconds; t += Time.deltaTime)
            {
                if (door.Leaf != null) door.Leaf.localRotation = Quaternion.Euler(0f, 92f * Mathf.SmoothStep(0f, 1f, t / 1.2f), 0f);
                yield return null;
            }

            // Dark for under a second. If the head moves, the light comes back at once.
            var fx = ScreenFx.Instance;
            Vector3 head = PlayerLocal();
            float dark = Time.time;
            if (fx != null) yield return fx.Fade(0f, 1f, FadeOutSeconds);
            ClearRoom();
            for (float t = 0f; t < DarkSeconds; t += Time.deltaTime)
            {
                if ((PlayerLocal() - head).magnitude > HeadMoveLimit) { Debug.Log($"[Turn] the head moved in the dark: light back early"); break; }
                yield return null;
            }
            _cameIn = door;
            Debug.Log($"[Turn] through the door to {door.To}; dark for {Time.time - dark:F2} s before the new room lights up");
        }

        /// <summary>
        /// The new room, built around the door the player came in by: that door closed in its place, the view
        /// facing it across the room, and the way on somewhere else.
        /// </summary>
        void ArrangeBehind(Door came, MansionRoom room, Vector3 player)
        {
            var back = new Door { To = came.To == "study" ? "front_door" : came.To, Wall = came.Wall, Base = came.Base, Inward = came.Inward };
            Stand(back, came.Width, came.Height);
            Unlock(back);
            Debug.Log($"{Tag} came in by {(came.Wall != null ? came.Wall.id : "a free-standing door")} (role: came_in_by)");

            var piece = room.Piece("door");
            float w = piece != null ? piece.Width(1.0f) : 1.0f, h = piece != null ? piece.Height(2.1f) : 2.1f;
            bool hasView = !string.IsNullOrEmpty(room.view) && room.view != "none" && Breacher != null && Views != null;
            ViewSize(room.view, out float vw, out float vh, out float sill);
            _walls.Room = Room;
            _exit = new Door { To = After(room.id) };
            if (hasView && _walls.ViewAndDoor(vw, sill, w, player, came.Wall, came.Inward, out var view, out float width, out var door))
            {
                if (width > 0f) CutView(room, view.wall, view.p, view.n, width, vh, sill);
                else Debug.LogWarning($"{Tag} {room.id}: no wall left for the view, so it is dropped");
                _taken.RemoveAt(_taken.Count - 1);   // Stand marks it again
                _exit.Wall = door.wall; _exit.Inward = door.n; _exit.Base = door.p + door.n * 0.01f;
            }
            else
            {
                InFront(player, out _exit.Base, out _exit.Inward);
                Debug.LogWarning($"{Tag} no wall for the way on: standing it 1.5 m from the player");
            }
            Stand(_exit, w, h);
        }

        /// <summary>
        /// Someone should turn round without being told: a sound from the far side of the room, a warm light
        /// there half a second later, and the sound again every few seconds until they have.
        /// </summary>
        IEnumerator CallFromBehind(Door came)
        {
            Vector3 far = _view != null ? _view.Value.centre + _view.Value.inward * 0.35f : _exit.Base + _exit.Inward * 0.35f + Vector3.up * 1.4f;
            var lamp = new GameObject("Warm Light");
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = new Vector3(far.x, Room.FloorY + 1.5f, far.z);
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 3f;
            light.color = new Color(1f, 0.72f, 0.42f);
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            _pieces.Add(lamp);

            float started = Time.time, next = 0f, turned = 0f;
            Vector3 first = Look();
            int calls = 0;
            while (lamp != null && _opened == null)
            {
                next -= Time.deltaTime;
                if (next <= 0f) { next = CallAgainSeconds; calls++; Staging.PlayOnce(transform, CreakClip, far, 1f, 0.8f); }
                if (Time.time - started > 0.5f) light.intensity = Mathf.MoveTowards(light.intensity, 1.4f, Time.deltaTime * 1.8f);
                turned = Vector3.Angle(first, Look());
                bool sees = Vector3.Angle(Look(), RoomGeometry.Flat(far - PlayerLocal())) < 30f && turned > 45f;   // in some rooms the far side is a side wall
                if (turned > TurnedDegrees || sees) break;
                yield return null;
            }
            Debug.Log($"[Turn] turned {turned:F0} degrees after {Time.time - started:F1} s and {calls} calls");
        }

        Vector3 Look()
        {
            var cam = Camera.main;
            return cam != null ? RoomGeometry.DirOr(transform.InverseTransformDirection(cam.transform.forward), Vector3.forward) : Vector3.forward;
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using Ri.AIQuest.Combat;
using Ri.AIQuest.Core;
using Ri.AIQuest.Room;
using UnityEngine;

namespace Ri.AIQuest.Story
{
    // The tenth man, if the player let him go at home: after the gallery fight he stands at the far end of the
    // hall. Words are in freer_story.json (tenth_man). Nothing he says is needed to go on, and nothing says who he is.
    public partial class MansionSequence
    {
        const string MaskedMan = "MASKED MAN";

        Coroutine _visit;
        bool _visiting;

        bool SomeoneComes
        {
            get
            {
#if UNITY_EDITOR
                // Jumping straight to the gallery (K): there was no fight at home, so play it as if he was let go.
                if (PlayerDeeds.TenthMan == "" && _startAt == "gallery") PlayerDeeds.SetTenthMan("spared");
#endif
                return Guards != null && PlayerDeeds.TenthMan == "spared";
            }
        }

        void PutGunAway()
        {
            if (Gun != null) Gun.Holster();
            if (_phone != null) _phone.Blocked = null;
        }

        /// <summary>The player left the room, or the story was stopped, while he was still there.</summary>
        void EndVisit()
        {
            if (_visit != null) StopCoroutine(_visit);
            _visit = null;
            if (!_visiting) return;
            _visiting = false;
            if (Panel != null) Panel.Hide();
            PutGunAway();
        }

        IEnumerator TenthManComes(bool small)
        {
            _visiting = true;
            Vector3? foot = null;
            Vector3 inward = Vector3.forward;
            if (_view != null) { foot = new Vector3(_view.Value.centre.x, Room.FloorY, _view.Value.centre.z); inward = _view.Value.inward; }
            Infiltrator him = null;
            yield return Guards.Visit(Room, foot, inward, small && foot.HasValue, who => Gun != null && Gun.PointsAt(who.ChestPosition, 0.35f), who => him = who);
            if (him != null)
            {
                SetState("gallery: someone at the far end");
                yield return Conversation(him, foot, inward);
                while (him != null && !him.Dead) yield return null;
                // Destroyed objects compare equal to null: only a body still answers here.
                if (him != null) PlayerDeeds.SetTenthMan("shot");
            }
            _visiting = false;
            _visit = null;
            PutGunAway();
        }

        /// <summary>Two exchanges at most. Silence is an answer too: he nods and goes.</summary>
        IEnumerator Conversation(Infiltrator him, Vector3? foot, Vector3 inward)
        {
            var data = FreerStory.Current.tenth_man;
            string line = data.opens;
            var options = new List<string> { data.replies.lie, data.replies.downstairs };
            bool lieCalled = false;
            int exchanges = 0, voiceSeed = 60;
            var voice = NewSource("Masked Man", him.Feet + Vector3.up * 1.5f, 1f);
            _pieces.Add(voice.gameObject);
            while (true)
            {
                while (him != null && !him.Dead && !him.Here && !him.Going) yield return null;
                if (!_visiting || him == null || him.Dead || him.Going) break;

                him.CoversTape = !lieCalled;
                PanelBeside(him, foot, inward);
                voice.transform.localPosition = him.Feet + Vector3.up * 1.5f;
                voice.PlayOneShot(ProceduralSfx.Murmur(++voiceSeed, Mathf.Clamp(line.Length * 0.045f, 0.9f, 3.2f)), 1f);
                int pick = -1;
                bool last = options.Count == 0;
                if (Panel != null) StartCoroutine(last ? Panel.Say(MaskedMan, line) : Panel.Ask(MaskedMan, line, options, i => pick = i));
                float quiet = 0f, wait = last ? 1.5f + line.Length * 0.05f : data.silence_seconds;
                while (_visiting && him != null && him.Here && pick < 0 && quiet < wait)
                {
                    if (Panel == null || !Panel.IsTyping) quiet += Time.deltaTime;
                    if (quiet > 3f) him.LooksAt = null;      // his eyes come back to the player
                    yield return null;
                }
                if (him == null || !him.Here) { if (Panel != null) Panel.Hide(); continue; }   // backed off: the same words when he is back

                if (pick < 0)
                {
                    if (!last) Debug.Log($"{Tag} the player says nothing: he nods");
                    him.Nod();
                    yield return new WaitForSeconds(1f);
                    if (him != null) him.SendOff();
                    break;
                }
                exchanges++;
                string said = options[pick];
                if (said == data.replies.lie)
                {
                    lieCalled = true;
                    PlayerDeeds.Set("called_the_lie");
                    line = data.answers.lie;
                    options = new List<string> { data.replies.downstairs, data.replies.sent };
                }
                else if (said == data.replies.downstairs)
                {
                    line = data.answers.downstairs;
                    options = new List<string> { data.replies.lie };
                    him.LooksAt = () => _exit != null ? _exit.Base + Vector3.up * 1.1f : PlayerLocal();
                }
                else
                {
                    line = data.answers.sent;
                    options = new List<string>();
                    him.LooksAt = () => _phone != null ? transform.InverseTransformPoint(_phone.transform.position) : PlayerLocal();
                }
                Debug.Log($"{Tag} the player says: {said}");
                if (exchanges >= 2) options = new List<string>();
            }
            if (_visiting && Panel != null) Panel.Hide();
        }

        /// <summary>His words beside him, on the player's side of the wall so the real wall never covers them.</summary>
        void PanelBeside(Infiltrator him, Vector3? foot, Vector3 inward)
        {
            if (Panel == null) return;
            Vector3 player = PlayerLocal(), to = RoomGeometry.DirOr(player - him.Feet, inward);
            Vector3 at = him.Feet + to * 0.4f + RoomGeometry.Along(to) * 0.75f;
            if (foot.HasValue)
            {
                float inside = Vector3.Dot(at - foot.Value, inward);
                if (inside < 0.25f) at += inward * (0.25f - inside);
            }
            at.y = Room.FloorY + 1.65f;
            Panel.transform.position = transform.TransformPoint(at);
            var cam = Camera.main;
            Vector3 eyes = cam != null ? cam.transform.position : transform.position;
            Panel.transform.rotation = Quaternion.LookRotation(RoomGeometry.DirOr(Panel.transform.position - eyes, Vector3.forward), Vector3.up);
        }
    }
}

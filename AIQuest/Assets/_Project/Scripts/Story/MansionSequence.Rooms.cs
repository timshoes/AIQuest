using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ri.AIQuest.Combat;
using Ri.AIQuest.Core;
using Ri.AIQuest.Room;
using UnityEngine;
using UnityEngine.UI;

namespace Ri.AIQuest.Story
{
    // Steps 28 and 29: the gallery (four guards, the crooked painting) and the basement (the plan of
    // the player's own home, the safe).
    public partial class MansionSequence
    {
        // ------------------------------------------------------------------ 28. the gallery

        IEnumerator Gallery(MansionRoom room)
        {
            SetState("gallery");
            Vector3 player = PlayerLocal();
            _exit = PlaceDoor(room.Piece("door"), player, preferEntrance: false, After(room.id));
            OpenView(room, player, _exit.Wall);
            var piece = room.Piece("painting");
            Transform painting = PlacePainting(piece, player, out var behind, out var number);

            var fx = ScreenFx.Instance;
            if (fx != null) yield return fx.Fade(1f, 0f, 1f);
            if (Guards != null && room.guards != null && room.guards.Length > 0)
            {
                bool small = RoomPlan.ClearFloor(Room) < 4f;
                var ways = new Dictionary<string, KeyValuePair<Vector3, Vector3>>();
                if (_view != null)
                {
                    Vector3 foot = new Vector3(_view.Value.centre.x, Room.FloorY, _view.Value.centre.z), n = _view.Value.inward;
                    // Small room: they stay in the hall opening.
                    ways["view"] = new KeyValuePair<Vector3, Vector3>(foot - n * 5f, foot + n * (small ? -0.4f : 0.7f));
                }
                // The data's "entrance" is the room's own door; opening it would make a third opening, so
                // that guard steps out from behind furniture instead.
                var waves = room.guards.Select(g => new InfiltrationDirector.Wave
                {
                    Count = g.count,
                    Melee = small ? 0 : g.melee,
                    Entrances = (g.entrances != null && g.entrances.Length > 0 ? g.entrances : new[] { "view" })
                        .Select(e => (small && _view != null) || e == "view" ? "view" : "furniture").ToArray(),
                }).ToArray();
                yield return GivenAway(room);
                int knocksBefore = Player != null ? Player.Knockdowns : 0;
                yield return Guards.Fight(Room, waves, Mathf.Max(1, room.max_standing), ways, small);
                _galleryKnockdowns = Player != null ? Player.Knockdowns - knocksBefore : 0;
            }
            _phone.Ring(false);
            _phone.Show(Contact, Header, "");
            if (Gun != null) Gun.Holster();
            _phone.Blocked = null;
            yield return new WaitForSeconds(1.5f);

            // Quiet again. The way down is open; one painting won't hang still. It swings aside when touched,
            // gripped or clicked, and then the light can find what is behind it.
            Unlock(_exit);
            const string clue = "wall behind the painting";
            _stuck.Notice(painting);
            _stuck.Watch(() => painting != null && !_paintingMoved ? (painting, CreakClip)
                             : behind != null && !_found.Contains(clue) ? (_phone != null && !_phone.LightOn ? _phone.transform : behind, PhotoClip)
                             : (_exit.Handle, CreakClip));
            System.Action tick = null;
            if (painting != null)
            {
                _paintingMoved = false;
                bool swung = false;
                float lit = 0f;
                var box = painting.gameObject.AddComponent<BoxCollider>();
                box.size = new Vector3(0.6f, 0.45f, 0.08f);
                painting.gameObject.AddComponent<Choosable>().Chosen = () => _paintingMoved = true;
                StartCoroutine(Restless(painting));
                tick = () =>
                {
                    if (!_paintingMoved)
                    {
                        var grab = GrabInput.Instance;
                        if (XRRig.XRActive && grab != null)
                            for (int i = 0; i < 2; i++)
                            {
                                // Within 8 cm of the canvas, in the painting's own frame.
                                Vector3 local = Quaternion.Inverse(painting.rotation) * (grab.Anchor((Hand)i).position - painting.position);
                                if (Mathf.Abs(local.x) < 0.38f && Mathf.Abs(local.y) < 0.3f && Mathf.Abs(local.z) < 0.08f) _paintingMoved = true;
                            }
                        return;
                    }
                    if (!swung)
                    {
                        swung = true;
                        box.enabled = false;
                        _stuck.Progress();
                        Debug.Log($"{Tag} painting swung aside");
                        StartCoroutine(SwingAside(painting, piece));
                    }
                    if (_found.Contains(clue)) return;
                    float l = Lit(behind.position);
                    number.alpha = Mathf.Clamp01(l * 1.6f);
                    lit = l > 0f ? lit + Time.deltaTime : 0f;
                    if (lit < LitSeconds) return;
                    number.alpha = 1f;
                    Found(clue, behind.position, 0.5f);
                    StartCoroutine(Beckon(_exit));
                };
            }
            yield return UntilDoorOpens(tick);
        }

        bool _paintingMoved;

        /// <summary>
        /// The fourth time the phone speaks, and the only time it hurts: it rings while the guards don't know
        /// the player is there. Nobody says anything when it is picked up.
        /// </summary>
        IEnumerator GivenAway(MansionRoom room)
        {
            SetState("gallery: not seen yet");
            Vector3 there = _view != null ? _view.Value.centre - _view.Value.inward * 6f : _exit.Base - _exit.Inward * 2f + Vector3.up * 1.4f;
            var voices = NewSource("Guards Talking", there, 1f);
            _pieces.Add(voices.gameObject);
            for (int i = 0; i < 3; i++)
            {
                voices.pitch = i % 2 == 0 ? 1f : 0.88f;
                voices.PlayOneShot(ProceduralSfx.Murmur(20 + i, 1.7f), 0.8f);
                yield return new WaitForSeconds(2.3f);
            }
            _phone.Show(Contact, "INCOMING", "");
            _phone.Moment(4, Contact);
            _phone.Ring(true);
            yield return new WaitForSeconds(1.6f);
            // The voices have stopped. Steps, coming this way.
            for (int i = 0; i < 4; i++) { voices.transform.localPosition += (PlayerLocal() - voices.transform.localPosition) * 0.12f; voices.PlayOneShot(FootstepClip, 0.8f); yield return new WaitForSeconds(0.33f); }
            DrawGun();
            SetState("gallery: found");
            StartCoroutine(StopRinging());
            yield return new WaitForSeconds(Mathf.Max(0f, room.fight_delay_seconds - 1.5f));
        }

        IEnumerator StopRinging()
        {
            yield return new WaitForSeconds(4f);
            _phone.Ring(false);
            _phone.Show(Contact, "", "");
        }

        /// <summary>The crooked painting stirs on its nail now and then, with a creak.</summary>
        IEnumerator Restless(Transform painting)
        {
            Quaternion rest = painting.localRotation;
            yield return new WaitForSeconds(1.5f);
            while (painting != null && !_paintingMoved && _opened == null)
            {
                Staging.PlayOnce(transform, CreakClip, painting.localPosition, 0.6f);
                for (float t = 0f; t < 3f && painting != null && !_paintingMoved; t += Time.deltaTime)
                {
                    painting.localRotation = rest * Quaternion.Euler(0f, 0f, 4f * Mathf.Sin(t * 3.4f) * Mathf.Exp(-t * 1.1f));
                    yield return null;
                }
                for (float t = 0f; t < 16f && !_paintingMoved; t += Time.deltaTime) yield return null;
            }
        }

        void DrawGun()
        {
            if (Gun == null) return;
            if (!Gun.Draw())
            {
                bool xr = XRRig.XRActive;
                Transform hand = xr && RightHand != null ? RightHand : Camera.main != null ? Camera.main.transform : transform;
                Gun.Arm(Props.Spawn("pistol", hand, Vector3.zero, Quaternion.identity), hand, xr);
            }
            _phone.Blocked = Hand.Right;
        }

        Transform PlacePainting(MansionPiece piece, Vector3 player, out Transform behind, out CanvasGroup number)
        {
            behind = null;
            number = null;
            if (piece == null) return null;
            float w = piece.Width(0.6f), h = piece.Height(0.45f), centre = piece.centre_height > 0f ? piece.centre_height : 1.5f;
            Vector3 p, n;
            // Reachable first (open floor in front), then above low furniture, then beside the door.
            if (FindWallSpot(w + 0.3f, true, 0f, player, _exit?.Wall, out var spot, "painting") ||
                FindWallSpot(w, false, centre - h * 0.5f, player, _exit?.Wall, out spot, "painting (above furniture)")) { p = spot.p; n = spot.n; }
            else
            {
                n = _exit.Inward;
                p = _exit.Base + RoomGeometry.Along(n) * 1.05f;
                Debug.Log($"{Tag} painting: no clear stretch, hung beside the door");
            }
            _taken.Add((p, w * 0.5f + 0.2f, spot.wall));
            Vector3 at = p + Vector3.up * centre;

            // What it hides, scratched into the wall.
            var canvas = WorldCanvas("Behind Painting", transform, at + n * 0.012f, Quaternion.LookRotation(-n), new Vector2(600f, 450f), 0.001f, out number);
            var text = WorldText(string.IsNullOrEmpty(piece.hides) ? "4" : piece.hides, canvas, new Vector2(500f, 400f), Vector2.zero, 260, new Color(0.55f, 0.08f, 0.05f));
            text.alignment = TextAnchor.MiddleCenter;
            text.fontStyle = FontStyle.Italic;
            number.alpha = 0f;
            behind = canvas;
            _pieces.Add(canvas.gameObject);

            var go = Props.Spawn("painting", transform, at + n * 0.015f, Quaternion.LookRotation(n) * Quaternion.Euler(0f, 0f, piece.tilt_degrees));
            go.transform.localScale = new Vector3(w / 0.6f, h / 0.45f, 1f);
            _pieces.Add(go);
            return go.transform;
        }

        /// <summary>The painting drops off one nail and hangs from its top corner, clear of the number.</summary>
        IEnumerator SwingAside(Transform painting, MansionPiece piece)
        {
            var src = NewSource("Painting", painting.localPosition, 1f);
            src.PlayOneShot(DoorClip, 0.4f);
            Destroy(src.gameObject, 2f);
            Vector3 corner = new Vector3(piece.Width(0.6f) * 0.5f, piece.Height(0.45f) * 0.5f, 0f);
            Quaternion from = painting.localRotation;
            Vector3 nail = painting.localPosition + from * corner;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
            {
                float swing = 90f * Mathf.SmoothStep(0f, 1f, t) + 9f * Mathf.Sin(t * 14f) * t * (1f - t);
                Quaternion q = from * Quaternion.Euler(0f, 0f, swing);
                painting.localRotation = q;
                painting.localPosition = nail - q * corner;
                yield return null;
            }
        }

        // ------------------------------------------------------------------ 29. the basement

        IEnumerator Basement(MansionRoom room)
        {
            SetState("basement");
            Vector3 player = PlayerLocal();
            StartCoroutine(AskSpai());   // sent now, so the answer is waiting when the safe opens
            // Footsteps going down, in the dark. Nothing moves visually.
            var steps = NewSource("Stairs", player - Vector3.up, 0f);
            _pieces.Add(steps.gameObject);
            for (int i = 0; i < 6; i++)
            {
                steps.pitch = 1f - i * 0.03f;
                steps.PlayOneShot(FootstepClip, 0.7f);
                yield return new WaitForSeconds(0.5f);
            }

            // The safe comes first: it gets the best stretch.
            var piece = room.Piece("safe");
            float w = piece != null ? piece.Width(0.5f) : 0.5f, h = piece != null ? piece.Height(0.5f) : 0.5f;
            float centre = piece != null && piece.centre_height > 0f ? piece.centre_height : 1.1f;
            RoomEntity wall = null;
            Vector3 p, n;
            if (FindWallSpot(w + 0.5f, true, 0f, player, null, out var spot, "safe") ||
                FindWallSpot(w, false, centre - h * 0.5f, player, null, out spot, "safe (above furniture)")) { p = spot.p; n = spot.n; wall = spot.wall; }
            else
            {
                InFront(player, out p, out n);
                Debug.LogWarning($"{Tag} no wall for the safe: standing it 1.5 m from the player");
            }
            var safe = Props.Spawn("safe", transform, p + Vector3.up * centre + n * 0.01f, Quaternion.LookRotation(n));
            safe.transform.localScale = new Vector3(w / 0.5f, h / 0.5f, 1f);
            _pieces.Add(safe);
            _taken.Add((p, w * 0.5f + 0.1f, wall));
            _safe = safe.transform;
            _safeInward = n;
            var dial = safe.AddComponent<SafeDial>();
            dial.Init(_data.code, _data.dial.min, _data.dial.max, _data.dial.hold_seconds);
            var routes = FreerStory.Current.safe;
            dial.SlowSeconds = routes.listen_seconds_per_number;
            dial.Touched += _stuck.Progress;
            var knocks = safe.AddComponent<SafeKnocks>();
            knocks.Init(dial, _data.code, routes, HaloMaterial, SafeKnockClip);
            knocks.Knocked += _stuck.Progress;
            dial.Knocks = knocks;
            _noise = false;
            _guardNear = false;
            dial.Wrong += () => { _noise = true; if (dial.WrongTries == routes.wrong_codes_before_guard) StartCoroutine(GuardLooksIn(dial, knocks)); };
            knocks.Knocked += () => _noise = true;

            var plan = room.Piece("home_plan");
            Transform planAt = null;
            CanvasGroup ink = null;
            if (plan != null) planAt = PlaceHomePlan(plan, player, wall, p, n, out ink);
            OpenView(room, player, wall);

            var fx = ScreenFx.Instance;
            if (fx != null) yield return fx.Fade(1f, 0f, 1.2f);
            StartCoroutine(KnockFromInside(knocks));
            _stuck.Notice(safe.transform);
            _stuck.Notice(planAt);
            _stuck.Watch(() => planAt != null && !_found.Contains("plan on the wall") ? (planAt, RustleClip) : (_safe, SafeKnockClip));
            float lit = 0f;
            bool planFound = planAt == null;
            float nextSteps = 8f;
            while (!dial.Open)
            {
                if (planAt != null)
                {
                    float l = Lit(planAt.position);
                    ink.alpha = Mathf.Max(0.04f, Mathf.Clamp01(l * 1.8f));
                    lit = l > 0f ? lit + Time.deltaTime : 0f;
                    if (!planFound && lit >= LitSeconds) { planFound = true; Found("plan on the wall", planAt.position, 0.6f); PlayerDeeds.Handwriting("the plan"); }
                }
                nextSteps -= Time.deltaTime;
                if (nextSteps <= 0f && !_guardNear)
                {
                    nextSteps = 14f;   // someone walks overhead
                    StartCoroutine(Overhead(player));
                }
                yield return null;
            }
            while (_guardNear) yield return null;   // nobody wakes while he is there
            _stuck.Stop();
            bool reasoned = _found.Contains("clock") && _found.Contains("wall behind the painting") && _found.Contains("plan on the wall");
            PlayerDeeds.SetSafeRoute(knocks.CodeHeard ? "contact" : reasoned ? "reason" : "feel");
            SetState("safe open");
        }

        /// <summary>One slow knock, from inside the safe. Nothing else in the room moves.</summary>
        IEnumerator KnockFromInside(SafeKnocks safe)
        {
            yield return new WaitForSeconds(2.5f);
            if (safe == null) yield break;
            Debug.Log($"{Tag} one knock from inside the safe");
            safe.FromInside();
        }

        bool _noise, _guardNear;

        /// <summary>
        /// Three wrong codes are heard upstairs. The footsteps stop, then one guard comes down the corridor and
        /// looks the room over for a while. Quiet and out of his light, the player is left alone. Once per game.
        /// </summary>
        IEnumerator GuardLooksIn(SafeDial dial, SafeKnocks knocks)
        {
            _guardNear = true;
            Debug.Log($"{Tag} the footsteps overhead stop: someone heard the safe");
            yield return new WaitForSeconds(4f);
            if (dial == null || dial.Open) { _guardNear = false; yield break; }
            Vector3 n = _view != null ? _view.Value.inward : _safeInward;
            Vector3 foot = _view != null ? new Vector3(_view.Value.centre.x, Room.FloorY, _view.Value.centre.z) : new Vector3(_safe.localPosition.x, Room.FloorY, _safe.localPosition.z);
            var steps = NewSource("Guard Coming", foot - n * 6f, 1f);
            _pieces.Add(steps.gameObject);
            knocks.Hush = true;
            for (int i = 0; i < 5 && steps != null; i++)
            {
                steps.transform.localPosition = foot - n * (6f - i * 0.7f);
                steps.PlayOneShot(FootstepClip, 0.7f);
                yield return new WaitForSeconds(0.6f);
            }
            if (_view == null || Guards == null || dial.Open)
            {
                // No corridor to see: he stops outside, listens, and goes.
                Debug.Log($"{Tag} no corridor view: the guard is only heard");
                yield return new WaitForSeconds(6f);
                for (int i = 0; i < 6 && steps != null; i++) { steps.PlayOneShot(FootstepClip, 0.6f - i * 0.09f); yield return new WaitForSeconds(0.6f); }
            }
            else
            {
                _noise = false;
                bool Heard() { bool heard = _noise; _noise = false; return heard; }
                yield return Guards.LookIn(Room, foot - n * 5.5f, foot - n * 0.45f, foot + n * 0.8f, 8f, Heard,
                    (who, light) => { if (Night != null) Night.OtherTorch = light; },
                    () => { dial.Locked = true; DrawGun(); });
                if (Night != null) Night.OtherTorch = null;
                if (dial.Locked && Gun != null) Gun.Holster();
                _phone.Blocked = null;
            }
            dial.Locked = false;
            knocks.Hush = false;
            _guardNear = false;
        }

        IEnumerator Overhead(Vector3 player)
        {
            var src = NewSource("Footsteps Overhead", player + Vector3.up * 2.2f + Vector3.left * 1.5f, 1f);
            _pieces.Add(src.gameObject);
            for (int i = 0; i < 5 && src != null; i++)
            {
                src.transform.localPosition += Vector3.right * 0.6f;
                src.PlayOneShot(FootstepClip, 0.4f);
                yield return new WaitForSeconds(0.6f);
            }
            if (src != null) Destroy(src.gameObject, 1f);
        }

        /// <summary>
        /// The last clue: the player's own home, drawn from the room model, with one red mark for each
        /// infiltrator where they came in. Always exactly the number of marks in the data. Nothing here
        /// leaves the device.
        /// </summary>
        Transform PlaceHomePlan(MansionPiece piece, Vector3 player, RoomEntity safeWall, Vector3 safeAt, Vector3 safeInward, out CanvasGroup ink)
        {
            float w = piece.Width(0.6f), h = piece.Height(0.45f);
            Vector3 pos;
            Quaternion rot;
            if (TryBeside(safeWall, safeAt, safeInward, w, h, 1.35f, out var beside))
            {
                pos = beside + Vector3.up * 1.35f + safeInward * 0.01f;
                rot = Quaternion.LookRotation(safeInward);
                _taken.Add((beside, w * 0.5f + 0.05f, safeWall));
                Debug.Log($"{Tag} home plan beside the safe");
            }
            else
            {
                // Flat on the main surface, its top away from the player.
                var surface = RoomPlan.Current != null ? RoomPlan.Current.MainSurface(player) : null;
                pos = surface != null ? new Vector3(surface.center.x, surface.TopY + 0.004f, surface.center.z)
                                      : new Vector3(player.x, Room.FloorY + 0.004f, player.z) + RoomGeometry.DirOr(safeAt - player, Vector3.forward) * 0.8f;
                rot = Quaternion.LookRotation(Vector3.up, RoomGeometry.DirOr(pos - player, Vector3.forward));
                Debug.Log($"{Tag} home plan: no space beside the safe, laid on the {(surface != null ? surface.label : "floor")}");
            }
            var sheet = Props.Spawn("home_plan", transform, pos, rot);
            sheet.transform.localScale = new Vector3(w / 0.6f, h / 0.45f, 1f);
            _pieces.Add(sheet);

            var size = new Vector2(1200f, 1200f * h / w);
            var canvas = WorldCanvas("Plan Drawing", transform, pos + rot * Vector3.forward * 0.006f, rot * Quaternion.Euler(0f, 180f, 0f), size, w / 1200f, out ink);
            _pieces.Add(canvas.gameObject);

            // Room metres to canvas units, seen from above: x to the right, z up.
            var b = RoomPlan.Extent(Room, Vector3.right, Vector3.forward);
            float scale = Mathf.Min((size.x - 200f) / b.width, (size.y - 220f) / b.depth);
            Vector2 Map(Vector3 v) => new Vector2(v.x - (b.minU + b.maxU) * 0.5f, v.z - (b.minV + b.maxV) * 0.5f) * scale;

            var pen = new Color(0.12f, 0.16f, 0.3f);
            foreach (var e in Room.entities.Where(e => !e.standIn))
            {
                if (e.IsFurniture)
                {
                    Vector3 r = e.rotation * Vector3.right * e.size.x * 0.5f, f = e.rotation * Vector3.forward * e.size.z * 0.5f;
                    Vector2 a = Map(e.center - r - f), c = Map(e.center + r - f), d = Map(e.center + r + f), g = Map(e.center - r + f);
                    Line(canvas, a, c, 4f, pen); Line(canvas, c, d, 4f, pen); Line(canvas, d, g, 4f, pen); Line(canvas, g, a, 4f, pen);
                }
                else if (e.label == "WALL" || e.label == "DOOR" || e.label == "WINDOW")
                {
                    Vector3 half = RoomGeometry.Along(RoomGeometry.InwardNormal(Room, e, player)) * RoomGeometry.HalfWidth(e);
                    bool isWall = e.label == "WALL";
                    Line(canvas, Map(e.center - half), Map(e.center + half), isWall ? 9f : 20f, isWall ? pen : e.label == "DOOR" ? new Color(0.5f, 0.35f, 0.2f) : new Color(0.35f, 0.6f, 0.8f));
                }
            }

            int count = piece.marks > 0 ? piece.marks : 10;
            var entries = Guards != null ? Guards.Entries.Select(e => e.Value).Take(count).ToList() : new List<Vector3>();
            int known = entries.Count;
            while (entries.Count < count) entries.Add(HomeBreach(player).centre);
            var marks = Spread(entries.Select(Map).ToList(), 62f, size * 0.5f - new Vector2(40f, 40f));
            foreach (var m in marks)
            {
                // A red cross, like a pen mark on a plan.
                Line(canvas, m + new Vector2(-17f, -17f), m + new Vector2(17f, 17f), 9f, new Color(0.85f, 0.05f, 0.05f));
                Line(canvas, m + new Vector2(-17f, 17f), m + new Vector2(17f, -17f), 9f, new Color(0.85f, 0.05f, 0.05f));
            }
            // One line in the hand from the envelope, along the top edge.
            Staging.RedPencil(canvas, FreerStory.Current.tenth_man.plan_note, new Vector2(-size.x * 0.5f + 40f, size.y * 0.5f - 14f), size.x - 80f, 62);
            Debug.Log($"{Tag} home plan drawn: {marks.Count} marks ({known} from the fight)");
            return canvas;
        }

        /// <summary>Room for something beside a piece on the same wall: either side, inside the wall's ends, clear of doors, windows and tall furniture.</summary>
        bool TryBeside(RoomEntity wall, Vector3 at, Vector3 n, float w, float h, float centre, out Vector3 spot)
        {
            spot = at;
            if (wall == null) return false;
            Vector3 along = RoomGeometry.Along(n);
            foreach (float side in new[] { 1f, -1f })
            {
                Vector3 p = at + along * side * (0.35f + w * 0.5f);
                if (Mathf.Abs(Vector3.Dot(p - wall.center, along)) > RoomGeometry.HalfWidth(wall) - w * 0.5f) continue;
                if (Room.WithLabel("DOOR").Concat(Room.WithLabel("WINDOW")).Any(f => RoomGeometry.Flat(f.center - p).magnitude < w * 0.5f + RoomGeometry.HalfWidth(f))) continue;
                if (Room.Furniture.Any(f => f.TopY - Room.FloorY > centre - h * 0.5f && !RoomGeometry.FloorClear(RoomOnly(f), p + n * 0.3f, w * 0.5f))) continue;
                spot = p;
                return true;
            }
            return false;
        }

        /// <summary>Pushes marks apart until each can be counted, keeping them on the sheet.</summary>
        static List<Vector2> Spread(List<Vector2> pts, float gap, Vector2 limit)
        {
            for (int i = 0; i < pts.Count; i++)   // a tiny fan first, so marks at the same spot have a direction to go
                pts[i] += new Vector2(Mathf.Cos(i * 2.4f), Mathf.Sin(i * 2.4f)) * (1f + i);
            for (int pass = 0; pass < 200; pass++)
            {
                bool ok = true;
                for (int i = 0; i < pts.Count; i++)
                    for (int j = i + 1; j < pts.Count; j++)
                    {
                        Vector2 d = pts[j] - pts[i];
                        float m = d.magnitude;
                        if (m >= gap) continue;
                        ok = false;
                        Vector2 push = (m > 0.01f ? d / m : Vector2.right) * (gap - m) * 0.52f;
                        pts[i] -= push;
                        pts[j] += push;
                    }
                for (int i = 0; i < pts.Count; i++)
                    pts[i] = new Vector2(Mathf.Clamp(pts[i].x, -limit.x, limit.x), Mathf.Clamp(pts[i].y, -limit.y, limit.y));
                if (ok) break;
            }
            return pts;
        }

        /// <summary>Where the player's home was blown open; after an Editor skip, a clear wall instead.</summary>
        (Vector3 centre, Vector3 inward, float width, float height) HomeBreach(Vector3 player)
        {
            var o = Breacher != null ? Breacher.LastBlast : null;
            if (o != null) return (o.Centre, o.Inward, o.Width, o.Height);
            var taken = _taken.ToList();
            _taken.Clear();
            bool found = FindWallSpot(1.4f, true, 0f, player, null, out var spot, "home breach (none this run)");
            _taken.AddRange(taken);
            if (!found) { InFront(player, out var p, out var n); return (p + Vector3.up * 1.05f, n, 1.4f, 1.9f); }
            return (spot.p + Vector3.up * 1.05f, spot.n, 1.4f, 1.9f);
        }

        // ------------------------------------------------------------------ small drawing helpers

        /// <summary>A world-space canvas. Text reads correctly from its -forward side. Units are scaled by <paramref name="scale"/> metres.</summary>
        public static RectTransform WorldCanvas(string name, Transform parent, Vector3 pos, Quaternion rot, Vector2 size, float scale, out CanvasGroup group)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            group = go.AddComponent<CanvasGroup>();
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = size;
            return rt;
        }

        public static Text WorldText(string words, Transform parent, Vector2 size, Vector2 at, int fontSize, Color colour)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = size;
            rt.anchoredPosition = at;
            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = fontSize;
            t.color = colour;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = words;
            return t;
        }

        public static void Line(Transform canvas, Vector2 a, Vector2 b, float width, Color colour)
        {
            var go = new GameObject("Line", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = (a + b) * 0.5f;
            rt.sizeDelta = new Vector2((b - a).magnitude + width, width);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            var img = go.AddComponent<Image>();
            img.color = colour;
            img.raycastTarget = false;
        }
    }
}

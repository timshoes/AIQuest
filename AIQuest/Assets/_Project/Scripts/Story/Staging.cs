using System;
using System.Collections;
using Ri.AIQuest.Room;
using UnityEngine;

namespace Ri.AIQuest.Story
{
    /// <summary>Small things every scene needs: a place on a surface, a sound at a spot, a photo of what the player sees.</summary>
    public static class Staging
    {
        /// <summary>
        /// A point on top of a real surface, <paramref name="right"/> and <paramref name="toward"/> metres from its
        /// middle as the player sees it, kept <paramref name="margin"/> inside the edges.
        /// </summary>
        public static Vector3 OnSurface(RoomEntity surface, Vector3 player, float right, float toward, float margin = 0.09f)
        {
            Vector3 f = RoomGeometry.DirOr(player - surface.center, Vector3.back);
            Vector3 r = Vector3.Cross(Vector3.up, -f);
            Vector3 local = Quaternion.Inverse(surface.rotation) * (r * right + f * toward);
            Vector3 half = surface.size * 0.5f;
            local.x = Mathf.Clamp(local.x, -Mathf.Max(0f, half.x - margin), Mathf.Max(0f, half.x - margin));
            local.z = Mathf.Clamp(local.z, -Mathf.Max(0f, half.z - margin), Mathf.Max(0f, half.z - margin));
            local.y = 0f;
            Vector3 p = surface.center + surface.rotation * local;
            p.y = surface.TopY;
            return p;
        }

        public static AudioSource Source(Transform space, string name, Vector3 localPos, float spatial = 1f, float reach = 15f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(space, false);
            go.transform.localPosition = localPos;
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = spatial;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1f;
            src.maxDistance = reach;
            src.dopplerLevel = 0f;
            return src;
        }

        public static void PlayOnce(Transform space, AudioClip clip, Vector3 localPos, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return;
            var src = Source(space, clip.name, localPos);
            src.pitch = pitch;
            src.PlayOneShot(clip, volume);
            UnityEngine.Object.Destroy(src.gameObject, clip.length / Mathf.Max(0.1f, pitch) + 0.5f);
        }

        /// <summary>
        /// One person's handwriting: red pencil, pressed hard, a little uneven, the last word underlined twice.
        /// The same hand wrote the note in the envelope, the order card and the plan on the basement wall.
        /// <paramref name="topLeft"/> is in canvas units from the canvas centre.
        /// </summary>
        public static void RedPencil(Transform canvas, string words, Vector2 topLeft, float width, int fontSize)
        {
            var ink = new Color(0.74f, 0.1f, 0.08f, 1f);
            var rng = new System.Random(words.Length * 7 + fontSize);
            float x = 0f, y = 0f, space = fontSize * 0.34f, line = fontSize * 1.25f;
            UnityEngine.UI.Text last = null;
            foreach (var row in words.Split('\n'))
            {
                foreach (var word in row.Split(' '))
                {
                    if (word.Length == 0) continue;
                    var t = MansionSequence.WorldText(word, canvas, new Vector2(fontSize * word.Length, line), Vector2.zero, fontSize, ink);
                    t.fontStyle = FontStyle.BoldAndItalic;
                    t.horizontalOverflow = HorizontalWrapMode.Overflow;
                    t.alignment = TextAnchor.MiddleLeft;
                    float w = t.preferredWidth;
                    if (x > 0f && x + w > width) { x = 0f; y -= line; }
                    var rt = (RectTransform)t.transform;
                    rt.pivot = new Vector2(0f, 0.5f);
                    rt.sizeDelta = new Vector2(w, line);
                    rt.anchoredPosition = topLeft + new Vector2(x, y - line * 0.5f + ((float)rng.NextDouble() - 0.5f) * fontSize * 0.14f);
                    rt.localRotation = Quaternion.Euler(0f, 0f, ((float)rng.NextDouble() - 0.4f) * 4f);
                    x += w + space;
                    last = t;
                }
                x = 0f;
                y -= line;
            }
            if (last == null) return;
            var r = (RectTransform)last.transform;
            for (int i = 0; i < 2; i++)
            {
                Vector2 a = r.anchoredPosition + new Vector2(0f, -fontSize * (0.52f + i * 0.13f));
                MansionSequence.Line(canvas, a, a + new Vector2(r.sizeDelta.x, fontSize * (0.04f - 0.05f * i)), fontSize * 0.055f, ink);
            }
        }

        /// <summary>
        /// The back of a sheet that lies face up: a canvas on its underside, the right way up when the sheet is
        /// turned over sideways, like a page. <paramref name="under"/> is how far below the sheet's pivot.
        /// </summary>
        public static Transform Back(string name, Transform sheet, float under, Vector2 size, float scale)
            => MansionSequence.WorldCanvas(name, sheet, new Vector3(0f, -under, 0f), Quaternion.LookRotation(Vector3.up, Vector3.forward), size, scale, out _);

        /// <summary>Counted by hand in the same red pencil: strokes in a row, the last one circled.</summary>
        public static void RedCount(Transform canvas, int count, float height)
        {
            var ink = new Color(0.74f, 0.1f, 0.08f, 1f);
            var rng = new System.Random(count);
            float R(float by) => ((float)rng.NextDouble() - 0.5f) * by;
            float step = height * 0.55f;
            for (int i = 0; i < count; i++)
            {
                float x = (i - (count - 1) * 0.5f) * step + R(step * 0.2f);
                Vector2 a = new Vector2(x + R(height * 0.14f), height * (0.5f + R(0.14f))), b = new Vector2(x + R(height * 0.14f), -height * (0.5f + R(0.14f)));
                MansionSequence.Line(canvas, a, b, height * 0.07f, ink);
                if (i < count - 1) continue;
                const int parts = 18;
                Vector2 At(int k)
                {
                    float t = (k + 1.5f) / parts * Mathf.PI * 2f * 1.06f, r = 1f + 0.05f * Mathf.Sin(t * 2.3f);   // goes round a little too far, as a hand does
                    return new Vector2(x + Mathf.Cos(t) * height * 0.42f * r, Mathf.Sin(t) * height * 0.86f * r);
                }
                for (int k = 0; k < parts; k++) MansionSequence.Line(canvas, At(k), At(k + 1), height * 0.06f, ink);
            }
        }

        /// <summary>
        /// The player's own room as a plan, seen from above: walls, furniture outlines, doors and windows.
        /// Returns how a place in the room maps onto the canvas. Drawn on the device from the room model.
        /// </summary>
        public static Func<Vector3, Vector2> DrawRoom(Transform canvas, RoomModel room, Vector3 player, Vector2 size, Color pen, Color door, Color window)
        {
            // Room metres to canvas units: x to the right, z up.
            var b = RoomPlan.Extent(room, Vector3.right, Vector3.forward);
            float scale = Mathf.Min((size.x - 200f) / b.width, (size.y - 220f) / b.depth);
            Vector2 Map(Vector3 v) => new Vector2(v.x - (b.minU + b.maxU) * 0.5f, v.z - (b.minV + b.maxV) * 0.5f) * scale;
            foreach (var e in room.entities)
            {
                if (e.standIn) continue;
                if (e.IsFurniture)
                {
                    Vector3 r = e.rotation * Vector3.right * e.size.x * 0.5f, f = e.rotation * Vector3.forward * e.size.z * 0.5f;
                    Vector2 p = Map(e.center - r - f), q = Map(e.center + r - f), s = Map(e.center + r + f), t = Map(e.center - r + f);
                    MansionSequence.Line(canvas, p, q, 4f, pen); MansionSequence.Line(canvas, q, s, 4f, pen); MansionSequence.Line(canvas, s, t, 4f, pen); MansionSequence.Line(canvas, t, p, 4f, pen);
                }
                else if (e.label == "WALL" || e.label == "DOOR" || e.label == "WINDOW")
                {
                    Vector3 half = RoomGeometry.Along(RoomGeometry.InwardNormal(room, e, player)) * RoomGeometry.HalfWidth(e);
                    bool wall = e.label == "WALL";
                    MansionSequence.Line(canvas, Map(e.center - half), Map(e.center + half), wall ? 9f : 20f, wall ? pen : e.label == "DOOR" ? door : window);
                }
            }
            return Map;
        }

        /// <summary>Calls <paramref name="done"/> once the player has had this in the middle of their view, close enough to read, for a moment.</summary>
        public static IEnumerator WhenRead(Transform page, Action done, float within = 1.2f, float seconds = 0.8f)
        {
            float held = 0f;
            while (page != null && held < seconds)
            {
                var eyes = Camera.main;
                Vector3 to = eyes != null ? page.position - eyes.transform.position : Vector3.zero;
                bool reading = eyes != null && to.magnitude < within && Vector3.Angle(eyes.transform.forward, to) < 18f && page.gameObject.activeInHierarchy;
                held = reading ? held + Time.deltaTime : 0f;
                yield return null;
            }
            if (page != null) done();
        }

        /// <summary>
        /// A photo for the phone, taken from the player's eyes with the subject filling the frame: one extra
        /// camera for one frame. Only the game's own things are in it (passthrough is black).
        /// </summary>
        public static IEnumerator Photo(Vector3 worldAt, float size, Action<Texture> done)
        {
            var eyes = Camera.main;
            if (eyes == null) { done(null); yield break; }
            var picture = new RenderTexture(480, 645, 24, RenderTextureFormat.ARGB32) { name = "Photo" };
            var go = new GameObject("Photo Camera");
            Vector3 to = worldAt - eyes.transform.position;
            go.transform.SetPositionAndRotation(eyes.transform.position, Quaternion.LookRotation(to, Vector3.up));
            var cam = go.AddComponent<Camera>();
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 20f;
            cam.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(size * 0.75f / Mathf.Max(0.2f, to.magnitude)) * Mathf.Rad2Deg, 8f, 70f);
            cam.targetTexture = picture;
            cam.depth = -10f;
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();   // one whole frame with the camera in it
            cam.targetTexture = null;
            UnityEngine.Object.Destroy(go);
            done(picture);
        }
    }
}

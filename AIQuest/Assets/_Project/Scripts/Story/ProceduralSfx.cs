using UnityEngine;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// Placeholder sound effects synthesised at start-up (no audio files yet): footsteps, thuds, a
    /// tension sting, phone ring and message tone, beeps, the blast, ear ringing, gunshot, glass, punches. Swap for recorded sounds later by assigning clips on the
    /// <see cref="OpeningSequence"/>; these are only used when a slot is empty.
    /// </summary>
    public static class ProceduralSfx
    {
        const int Rate = 22050;

        public static AudioClip Footstep(int seed = 1)
        {
            var rng = new System.Random(seed);
            int n = (int)(Rate * 0.18f);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.18f;                               // muffled, as if through a wall
                float thump = Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-t * 40f);
                d[i] = (lp * 0.9f * Mathf.Exp(-t * 28f) + thump * 0.8f) * 0.9f;
            }
            return Make("Footstep", d);
        }

        public static AudioClip Thud()
        {
            var rng = new System.Random(7);
            int n = (int)(Rate * 0.6f);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.08f;
                float body = Mathf.Sin(2f * Mathf.PI * (55f - t * 30f) * t) * Mathf.Exp(-t * 9f);
                d[i] = (body + lp * 1.5f * Mathf.Exp(-t * 14f)) * 0.9f;
            }
            return Make("Thud", d);
        }

        public static AudioClip Sting()
        {
            int n = (int)(Rate * 3.5f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Clamp01(t / 0.4f) * Mathf.Clamp01((3.5f - t) / 1.2f);
                float tone = Mathf.Sin(2f * Mathf.PI * 49f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 51.9f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 98f * t);
                d[i] = tone * env * 0.3f;
            }
            return Make("Sting", d);
        }

        /// <summary>One ring burst of a phone (two short trills); loop it with a gap.</summary>
        public static AudioClip PhoneRing()
        {
            int n = (int)(Rate * 1.2f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                bool on = (t < 0.4f) || (t > 0.55f && t < 0.95f);
                float trill = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 20f * t)) > 0 ? 1f : 0.6f;
                float tone = Mathf.Sin(2f * Mathf.PI * 1250f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 1650f * t) * 0.4f;
                d[i] = on ? tone * trill * 0.35f : 0f;
            }
            return Make("PhoneRing", d);
        }

        public static AudioClip MessageTone()
        {
            int n = (int)(Rate * 0.45f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float f = t < 0.15f ? 1320f : 1760f;
                d[i] = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-((t % 0.15f) * 18f)) * 0.4f;
            }
            return Make("MessageTone", d);
        }

        public static AudioClip Beep(float freq = 2200f)
        {
            int n = (int)(Rate * 0.16f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * freq * t)) * 0.18f * Mathf.Clamp01((0.16f - t) / 0.03f);
            }
            return Make("Beep", d);
        }

        /// <summary>Something heavy clamped to the outside of the wall.</summary>
        public static AudioClip Clunk()
        {
            var rng = new System.Random(11);
            int n = (int)(Rate * 0.35f);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.12f;
                float knock = Mathf.Sin(2f * Mathf.PI * 140f * t) * Mathf.Exp(-t * 30f) + Mathf.Sin(2f * Mathf.PI * 410f * t) * Mathf.Exp(-t * 50f) * 0.5f;
                float second = t > 0.12f ? Mathf.Sin(2f * Mathf.PI * 160f * (t - 0.12f)) * Mathf.Exp(-(t - 0.12f) * 35f) * 0.6f : 0f;
                d[i] = (knock + second + lp * Mathf.Exp(-t * 25f)) * 0.7f;
            }
            return Make("Clunk", d);
        }

        public static AudioClip Explosion()
        {
            var rng = new System.Random(21);
            int n = (int)(Rate * 3.2f);
            var d = new float[n];
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.25f;
                lp2 += (noise - lp2) * 0.02f;
                float crack = lp * Mathf.Exp(-t * 7f);
                float boom = Mathf.Sin(2f * Mathf.PI * (38f - t * 8f) * t) * Mathf.Exp(-t * 1.6f);
                float rumble = lp2 * 4f * Mathf.Exp(-t * 0.9f);
                d[i] = Mathf.Clamp((crack * 1.2f + boom * 0.9f + rumble) * 0.9f, -1f, 1f);
            }
            return Make("Explosion", d);
        }

        /// <summary>Tinnitus after the blast: a high whine that fades.</summary>
        public static AudioClip EarRinging()
        {
            int n = (int)(Rate * 5f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Clamp01(t / 0.2f) * Mathf.Clamp01((5f - t) / 3.5f);
                d[i] = (Mathf.Sin(2f * Mathf.PI * 3900f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 4010f * t)) * env * 0.12f;
            }
            return Make("EarRinging", d);
        }

        public static AudioClip Gunshot()
        {
            var rng = new System.Random(31);
            int n = (int)(Rate * 0.5f);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.5f;
                float body = Mathf.Sin(2f * Mathf.PI * 110f * t) * Mathf.Exp(-t * 25f);
                d[i] = Mathf.Clamp((lp * Mathf.Exp(-t * 22f) * 1.3f + body * 0.7f), -1f, 1f) * 0.85f;
            }
            return Make("Gunshot", d);
        }

        public static AudioClip GlassShatter()
        {
            var rng = new System.Random(41);
            int n = (int)(Rate * 1.1f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float tinkle = 0f;
                for (int k = 0; k < 6; k++)
                {
                    float st = k * 0.12f + 0.02f * k * k;
                    if (t > st) tinkle += Mathf.Sin(2f * Mathf.PI * (2500f + 700f * k) * (t - st)) * Mathf.Exp(-(t - st) * 18f);
                }
                d[i] = (noise * Mathf.Exp(-t * 9f) * 0.6f + tinkle * 0.25f) * 0.8f;
            }
            return Make("GlassShatter", d);
        }

        public static AudioClip Punch()
        {
            var rng = new System.Random(51);
            int n = (int)(Rate * 0.2f);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.2f;
                d[i] = (Mathf.Sin(2f * Mathf.PI * 90f * t) * Mathf.Exp(-t * 30f) + lp * Mathf.Exp(-t * 40f)) * 0.8f;
            }
            return Make("Punch", d);
        }

        /// <summary>An enemy being hit: a short, dull impact a little higher than a punch.</summary>
        public static AudioClip Hit()
        {
            int n = (int)(Rate * 0.15f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = Mathf.Sin(2f * Mathf.PI * (260f - t * 600f) * t) * Mathf.Exp(-t * 28f) * 0.6f;
            }
            return Make("Hit", d);
        }

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

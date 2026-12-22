using UnityEngine;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// Placeholder sound effects synthesised at start-up (no audio files yet): footsteps, thuds, a
    /// tension sting, phone ring and message tone, beeps, the blast, ear ringing, gunshot, glass, punches,
    /// and for Tokyo: city hum, door knock, paper slide, key fob click and car chirp, a jet whoosh. Swap for recorded sounds later by assigning clips on the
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

        /// <summary>Tokyo at night from the 25th floor: a low traffic rumble with slow swells (loops).</summary>
        public static AudioClip CityHum()
        {
            var rng = new System.Random(25);
            int n = Rate * 8;
            var d = new float[n];
            float brown = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown + white * 0.02f, -1f, 1f) * 0.998f;
                lp += (white - lp) * 0.02f;
                float swell = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * t / 8f) * Mathf.Sin(2f * Mathf.PI * t / 4f);   // whole cycles: loops cleanly
                d[i] = (brown * 0.9f + lp * 0.6f) * swell * 0.5f;
            }
            // Cross-fade the ends so the loop has no click.
            int f = Rate / 4;
            for (int i = 0; i < f; i++) { float u = i / (float)f; d[i] = d[i] * u + d[n - f + i] * (1f - u); }
            return Make("CityHum", d);
        }

        /// <summary>Three knocks on a hotel door.</summary>
        public static AudioClip Knock() => Knocks("Knock", 1.2f, 0f, 0.28f, 0.56f);
        /// <summary>One knock on wood.</summary>
        public static AudioClip KnockOnce() => Knocks("KnockOnce", 0.3f, 0f);

        static AudioClip Knocks(string name, float seconds, params float[] at)
        {
            var rng = new System.Random(3);
            int n = (int)(Rate * seconds);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.25f;
                float v = 0f;
                foreach (var k in at)
                {
                    float u = t - k;
                    if (u < 0f || u > 0.2f) continue;
                    v += (Mathf.Sin(2f * Mathf.PI * 160f * u) * 0.9f + Mathf.Sin(2f * Mathf.PI * 310f * u) * 0.4f + lp * 0.8f) * Mathf.Exp(-u * 38f);
                }
                d[i] = v * 0.8f;
            }
            return Make(name, d);
        }

        /// <summary>Paper sliding across a floor.</summary>
        public static AudioClip PaperSlide()
        {
            var rng = new System.Random(11);
            int n = (int)(Rate * 0.9f);
            var d = new float[n];
            float hp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                hp = 0.9f * (hp + noise - prev);       // high-pass: a hiss, not a rumble
                prev = noise;
                float env = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((0.9f - t) / 0.35f) * (0.7f + 0.3f * Mathf.Sin(t * 60f));
                d[i] = hp * env * 0.22f;
            }
            return Make("PaperSlide", d);
        }

        /// <summary>A car answering its key fob: two chirps and the lock clunk.</summary>
        public static AudioClip CarChirp()
        {
            int n = (int)(Rate * 0.9f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float v = 0f;
                foreach (var k in new[] { 0.05f, 0.3f })
                {
                    float u = t - k;
                    if (u < 0f || u > 0.13f) continue;
                    v += (Mathf.Sin(2f * Mathf.PI * 2900f * u) + 0.5f * Mathf.Sin(2f * Mathf.PI * 3400f * u)) * Mathf.Clamp01((0.13f - u) / 0.03f) * 0.35f;
                }
                float c = t - 0.55f;
                if (c > 0f) v += Mathf.Sin(2f * Mathf.PI * 90f * c) * Mathf.Exp(-c * 30f) * 0.6f;
                d[i] = v;
            }
            return Make("CarChirp", d);
        }

        /// <summary>The fob's own button click.</summary>
        public static AudioClip FobClick()
        {
            int n = (int)(Rate * 0.05f);
            var d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)Rate; d[i] = Mathf.Sin(2f * Mathf.PI * 1800f * t) * Mathf.Exp(-t * 160f) * 0.4f; }
            return Make("FobClick", d);
        }

        /// <summary>A jet passing over, used under the fade to Tokyo.</summary>
        public static AudioClip Whoosh()
        {
            var rng = new System.Random(5);
            int n = Rate * 4;
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float cut = 0.02f + 0.12f * Mathf.Exp(-Mathf.Pow((t - 2f) / 0.8f, 2f));
                lp += (noise - lp) * cut;
                float env = Mathf.Exp(-Mathf.Pow((t - 2f) / 1.1f, 2f));
                d[i] = (lp * 1.6f + Mathf.Sin(2f * Mathf.PI * (180f - 40f * t) * t) * 0.08f) * env * 0.7f;
            }
            return Make("Whoosh", d);
        }

        /// <summary>An engine idling (loops): firing pulses at ~38 Hz with a little rasp.</summary>
        public static AudioClip EngineIdle()
        {
            var rng = new System.Random(8);
            int n = Rate * 2;
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.05f;
                float f = 38f;   // whole cycles in 2 s, so the loop is seamless
                float pulse = Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * f * t)), 6f);
                d[i] = (pulse * 0.6f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.15f + lp * 0.5f) * 0.5f;
            }
            return Make("EngineIdle", d);
        }

        /// <summary>The starter turning over, then the engine catching.</summary>
        public static AudioClip EngineStart()
        {
            var rng = new System.Random(9);
            int n = (int)(Rate * 1.6f);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.08f;
                float crank = t < 0.7f ? Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * 9f * t)), 4f) * 0.5f : 0f;
                float f = Mathf.Lerp(90f, 38f, Mathf.Clamp01((t - 0.7f) / 0.8f));
                float roar = t >= 0.7f ? Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * f * t)), 5f) * Mathf.Clamp01((t - 0.7f) / 0.05f) : 0f;
                d[i] = (crank + roar * 0.8f + lp * 0.4f) * 0.6f;
            }
            return Make("EngineStart", d);
        }

        /// <summary>A bullet into a wall: a sharp crack and falling plaster.</summary>
        public static AudioClip PlasterHit()
        {
            var rng = new System.Random(41);
            int n = (int)(Rate * 0.35f);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.35f;
                float grit = rng.NextDouble() < 0.02 ? noise * Mathf.Exp(-t * 9f) : 0f;
                d[i] = (noise * Mathf.Exp(-t * 140f) + lp * Mathf.Exp(-t * 35f) + grit * 0.6f) * 0.8f;
            }
            return Make("PlasterHit", d);
        }

        /// <summary>A brass casing on a hard floor.</summary>
        public static AudioClip Casing()
        {
            int n = (int)(Rate * 0.25f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = (Mathf.Sin(2f * Mathf.PI * 5200f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 7900f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 3100f * t) * 0.2f) * Mathf.Exp(-t * 32f) * 0.7f;
            }
            return Make("Casing", d);
        }

        /// <summary>Metal knocked against wood, then rocking to rest: something heavy and small nearby.</summary>
        public static AudioClip Clatter()
        {
            var rng = new System.Random(17);
            int n = (int)(Rate * 0.9f);
            var d = new float[n];
            float[] at = { 0f, 0.13f, 0.23f, 0.31f, 0.37f, 0.42f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, v = 0f;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                for (int k = 0; k < at.Length; k++)
                {
                    float u = t - at[k];
                    if (u < 0f) continue;
                    float ring = Mathf.Sin(2f * Mathf.PI * (1650f + k * 90f) * u) * 0.4f + Mathf.Sin(2f * Mathf.PI * (2870f - k * 60f) * u) * 0.25f;
                    v += (ring * Mathf.Exp(-u * 30f) + (Mathf.Sin(2f * Mathf.PI * 190f * u) + noise * 0.5f) * Mathf.Exp(-u * 70f)) * Mathf.Pow(0.72f, k);
                }
                d[i] = v * 0.6f;
            }
            return Make("Clatter", d);
        }

        /// <summary>Old wood under strain: a run of tiny slips that speeds up and slows down.</summary>
        public static AudioClip Creak(int seed = 23)
        {
            var rng = new System.Random(seed);
            int n = (int)(Rate * 1.1f);
            var d = new float[n];
            float next = 0f, last = -1f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, u = t / 1.1f;
                if (t >= next) { last = t; next = t + Mathf.Lerp(0.017f, 0.009f, Mathf.Sin(u * Mathf.PI)) * (0.85f + 0.3f * (float)rng.NextDouble()); }
                float s = t - last;
                d[i] = (Mathf.Sin(2f * Mathf.PI * 620f * s) * 0.6f + Mathf.Sin(2f * Mathf.PI * 1140f * s) * 0.35f) * Mathf.Exp(-s * 260f) * Mathf.Sin(u * Mathf.PI) * 0.55f;
            }
            return Make("Creak", d);
        }

        /// <summary>A lift arriving: one soft two-note bell.</summary>
        public static AudioClip LiftBell()
        {
            int n = (int)(Rate * 1.6f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, u = t - 0.28f;
                float v = (Mathf.Sin(2f * Mathf.PI * 1318f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 2636f * t)) * Mathf.Exp(-t * 4f);
                if (u > 0f) v += (Mathf.Sin(2f * Mathf.PI * 1047f * u) + 0.3f * Mathf.Sin(2f * Mathf.PI * 2094f * u)) * Mathf.Exp(-u * 3.5f);
                d[i] = v * 0.28f * Mathf.Clamp01(t / 0.004f);
            }
            return Make("LiftBell", d);
        }

        /// <summary>A man's voice through a wall: the tune and rhythm of speech, no words.</summary>
        public static AudioClip Murmur(int seed = 5, float seconds = 1.8f)
        {
            var rng = new System.Random(seed);
            int n = (int)(Rate * seconds);
            var d = new float[n];
            float phase = 0f, lp = 0f, lp2 = 0f, syl = 0f, sylLen = 0.2f, pitch = 115f, target = 115f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                if (t >= syl + sylLen) { syl = t; sylLen = 0.12f + 0.16f * (float)rng.NextDouble(); target = 95f + 45f * (float)rng.NextDouble(); }
                pitch += (target - pitch) * 0.0015f;
                phase += pitch / Rate;
                float saw = 2f * (phase - Mathf.Floor(phase)) - 1f;
                float env = Mathf.Pow(Mathf.Sin(Mathf.Clamp01((t - syl) / sylLen) * Mathf.PI), 0.7f);
                lp += (saw * env - lp) * 0.11f;
                lp2 += (lp - lp2) * 0.13f;     // two gentle low-passes: the wall
                d[i] = lp2 * 1.5f * Mathf.Clamp01((seconds - t) / 0.15f);
            }
            return Make("Murmur", d);
        }

        /// <summary>One slow, heavy knock on thick steel, from the inside.</summary>
        public static AudioClip SafeKnock()
        {
            int n = (int)(Rate * 0.8f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = (Mathf.Sin(2f * Mathf.PI * 92f * t) * Mathf.Exp(-t * 16f) + (Mathf.Sin(2f * Mathf.PI * 233f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 547f * t) * 0.12f) * Mathf.Exp(-t * 9f)) * 0.8f * Mathf.Clamp01(t / 0.002f);
            }
            return Make("SafeKnock", d);
        }

        /// <summary>Something falling into place behind a dial: two low clicks, close together.</summary>
        public static AudioClip Tumbler()
        {
            int n = (int)(Rate * 0.22f);
            var d = new float[n];
            foreach (float at in new[] { 0f, 0.075f })
                for (int i = (int)(at * Rate); i < n; i++)
                {
                    float t = i / (float)Rate - at;
                    d[i] += (Mathf.Sin(2f * Mathf.PI * 310f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 1240f * t) * 0.2f) * Mathf.Exp(-t * 70f) * (at > 0f ? 1f : 0.7f);
                }
            return Make("Tumbler", d);
        }

        /// <summary>A radio with nobody on it: a click, then empty hiss that cuts off.</summary>
        public static AudioClip EmptyRadio()
        {
            var rng = new System.Random(41);
            int n = (int)(Rate * 1.1f);
            var d = new float[n];
            float lp = 0f, slow = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.45f;
                slow += (noise - slow) * 0.002f;
                float gate = t < 0.04f ? 0f : t < 0.85f ? 1f : 0f;
                float click = Mathf.Exp(-t * 300f) + (t > 0.85f ? Mathf.Exp(-(t - 0.85f) * 300f) : 0f);
                d[i] = (lp - slow) * 0.28f * gate * (0.75f + 0.25f * Mathf.Sin(t * 37f)) + noise * click * 0.5f;
            }
            return Make("EmptyRadio", d);
        }

        /// <summary>A rubber stamp coming down on paper.</summary>
        public static AudioClip Stamp()
        {
            var rng = new System.Random(29);
            int n = (int)(Rate * 0.25f);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp += ((float)(rng.NextDouble() * 2.0 - 1.0) - lp) * 0.3f;
                d[i] = (lp * Mathf.Exp(-t * 60f) + Mathf.Sin(2f * Mathf.PI * 130f * t) * Mathf.Exp(-t * 32f) * 0.7f) * 0.9f;
            }
            return Make("Stamp", d);
        }

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

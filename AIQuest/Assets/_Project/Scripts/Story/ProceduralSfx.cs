using UnityEngine;

namespace Ri.AIQuest.Story
{
    /// <summary>
    /// Placeholder sound effects synthesised at start-up (no audio files yet): a footstep, a heavy
    /// thud, and a low tension sting. Swap for recorded sounds later by assigning clips on the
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

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

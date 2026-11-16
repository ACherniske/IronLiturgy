using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// Procedural placeholder sounds for the mech's drive feedback, so the greybox needs no
    /// audio assets. Each clip is built once in Awake; swap in recorded sounds later.
    /// </summary>
    public static class MechSounds
    {
        const int Rate = 44100;

        /// <summary>Turn in place: one foot setting down, a dull thump with a short metal clank.</summary>
        public static AudioClip Footfall()
        {
            var rng = new System.Random(379);
            return Build("Footfall", 0.35f, t =>
            {
                float body = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(70f, 40f, t / 0.35f) * t) * Mathf.Exp(-t * 11f);
                float clank = Mathf.Sin(2f * Mathf.PI * 380f * t) * Mathf.Exp(-t * 35f);
                float grit = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 45f);
                return 0.75f * body + 0.15f * clank + 0.2f * grit;
            });
        }

        /// <summary>Snap turn: a low, heavy thud of a pivot spike hitting the ground.</summary>
        public static AudioClip SpikeSlam()
        {
            var rng = new System.Random(45);
            return Build("SpikeSlam", 0.3f, t =>
            {
                float body = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(90f, 45f, t / 0.3f) * t);
                float crack = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 60f);
                return Mathf.Exp(-t * 14f) * (0.8f * body + 0.4f * crack);
            });
        }

        /// <summary>Roller dash: a whine that spins up, holds, and winds down over the dash.</summary>
        public static AudioClip RollerWhine()
        {
            const float length = 1.5f;
            var rng = new System.Random(15);
            float phase = 0f;
            return Build("RollerWhine", length, t =>
            {
                float u = t / length;
                float freq = Mathf.Lerp(220f, 760f, Mathf.Clamp01(u * 3f)) - 200f * Mathf.Clamp01((u - 0.7f) / 0.3f);
                phase += 2f * Mathf.PI * freq / Rate;
                float saw = 2f * (phase / (2f * Mathf.PI) % 1f) - 1f;
                float grind = (float)(rng.NextDouble() * 2.0 - 1.0);
                float envelope = Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((length - t) / 0.3f);
                return envelope * (0.35f * saw + 0.25f * Mathf.Sin(phase * 0.5f) + 0.12f * grind);
            });
        }

        /// <summary>Refused dash: a harsh, stuttering overheat buzz.</summary>
        public static AudioClip OverheatBuzz()
        {
            return Build("OverheatBuzz", 0.4f, t =>
            {
                float square = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 110f * t));
                float gate = Mathf.Sin(2f * Mathf.PI * 12f * t) > -0.2f ? 1f : 0f;
                float envelope = Mathf.Clamp01(t / 0.01f) * Mathf.Clamp01((0.4f - t) / 0.05f);
                return envelope * gate * 0.45f * square;
            });
        }

        /// <summary>Coolant purge: a sharp release, then a hiss of steam that tails off.</summary>
        public static AudioClip SteamHiss()
        {
            const float length = 1.4f;
            var rng = new System.Random(20);
            float low = 0f;
            return Build("SteamHiss", length, t =>
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += 0.15f * (white - low);               // one-pole low-pass for body
                float hiss = white - low;                   // what's left is the bright hiss
                float pop = Mathf.Sin(2f * Mathf.PI * 140f * t) * Mathf.Exp(-t * 40f);
                float envelope = Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t * 1.6f) * Mathf.Clamp01((length - t) / 0.2f);
                return envelope * (0.55f * hiss + 0.25f * low) + 0.4f * pop;
            });
        }

        /// <summary>Purge pulled while recharging: a dull, dead mechanical clunk.</summary>
        public static AudioClip PurgeClunk()
        {
            var rng = new System.Random(7);
            return Build("PurgeClunk", 0.25f, t =>
            {
                float body = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(160f, 90f, t / 0.25f) * t) * Mathf.Exp(-t * 28f);
                float knock = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 90f);
                return 0.7f * body + 0.25f * knock;
            });
        }

        /// <summary>
        /// Arm and torso servos: a geared electric whir. Loops seamlessly (every partial is a
        /// whole number of cycles in the 0.5 s clip); the controller sets its volume and pitch.
        /// </summary>
        public static AudioClip ServoWhir()
        {
            return Build("ServoWhir", 0.5f, t =>
            {
                float motor = Mathf.Sin(2f * Mathf.PI * 180f * t);
                float gear = Mathf.Sin(2f * Mathf.PI * 540f * t + 0.6f * Mathf.Sin(2f * Mathf.PI * 24f * t));
                float hum = Mathf.Sin(2f * Mathf.PI * 60f * t);
                return 0.35f * motor + 0.2f * gear + 0.25f * hum;
            });
        }

        /// <summary>Torso reaching its twist stop: a low, padded thud of the ring hitting its buffer.</summary>
        public static AudioClip TorsoStopThud()
        {
            var rng = new System.Random(4545);
            return Build("TorsoStopThud", 0.3f, t =>
            {
                float body = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(65f, 38f, t / 0.3f) * t) * Mathf.Exp(-t * 16f);
                float ring = Mathf.Sin(2f * Mathf.PI * 230f * t) * Mathf.Exp(-t * 30f);
                float knock = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 80f);
                return 0.8f * body + 0.12f * ring + 0.15f * knock;
            });
        }

        /// <summary>Torso passing centre: a short, light mechanical detent click.</summary>
        public static AudioClip DetentClick()
        {
            var rng = new System.Random(90);
            return Build("DetentClick", 0.06f, t =>
            {
                float tick = Mathf.Sin(2f * Mathf.PI * 1800f * t) * Mathf.Exp(-t * 160f);
                float body = Mathf.Sin(2f * Mathf.PI * 420f * t) * Mathf.Exp(-t * 90f);
                float snap = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 300f);
                return 0.4f * tick + 0.4f * body + 0.3f * snap;
            });
        }

        static AudioClip Build(string name, float length, System.Func<float, float> sample)
        {
            int n = Mathf.CeilToInt(Rate * length);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                data[i] = Mathf.Clamp(sample((float)i / Rate), -1f, 1f);
            }

            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

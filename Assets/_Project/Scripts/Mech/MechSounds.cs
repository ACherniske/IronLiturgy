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

        /// <summary>A foot landing: the hull's steel ringing after the thud, two dull partials.</summary>
        public static AudioClip MetalClank()
        {
            var rng = new System.Random(911);
            return Build("MetalClank", 0.4f, t =>
            {
                float ring = 0.6f * Mathf.Sin(2f * Mathf.PI * 233f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 587f * t);
                float hit = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 80f);
                return Mathf.Exp(-t * 12f) * (0.7f * ring) + 0.3f * hit;
            });
        }

        /// <summary>A foot landing: a short hydraulic hiss after the thud (0.08 s of silence first).</summary>
        public static AudioClip HydraulicHiss()
        {
            var rng = new System.Random(5150);
            const float delay = 0.08f;
            return Build("HydraulicHiss", 0.38f, t =>
            {
                if (t < delay) return 0f;
                float u = t - delay;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float swell = Mathf.Min(1f, u / 0.03f) * Mathf.Exp(-u * 9f);
                return 0.5f * noise * swell;
            });
        }

        /// <summary>Roller dash: a low rolling rumble of wheels and tracks (loops while rolling).</summary>
        public static AudioClip DashRumble()
        {
            var rng = new System.Random(808);
            float low = 0f;
            return Build("DashRumble", 1f, t =>
            {
                // Filtered noise plus a 31 Hz throb; 1 s of whole cycles so the loop is seamless.
                low += 0.06f * ((float)(rng.NextDouble() * 2.0 - 1.0) - low);
                return 0.7f * low * 4f + 0.25f * Mathf.Sin(2f * Mathf.PI * 31f * t);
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

        /// <summary>The cockpit fan running: a soft motor hum under moving air, a 2 s loop (its tones whole cycles in it,
        /// its ends faded into each other). The fan sets its pitch and volume by its speed.</summary>
        public static AudioClip FanWhirr(int seed = 31)
        {
            const float length = 2f;
            int n = (int)(length * Rate);
            var rng = new System.Random(seed);
            const int Fade = Rate / 10;
            var air = new float[n + Fade];   // a fade's worth run on past the end
            float lp = 0f;
            for (int k = 0; k < air.Length; k++)
            {
                lp += 0.06f * ((float)(rng.NextDouble() * 2.0 - 1.0) - lp);
                air[k] = lp;
            }

            return Build("FanWhirr", length, t =>
            {
                int k = Mathf.Min((int)(t * Rate), n - 1);
                float a = air[k];
                // The loop's seam: the start fades in from the run past the end, which follows straight on from the
                // last sample (review 2026-12-11: the tail faded toward the wrong sample, a click every loop).
                if (k < Fade) a = Mathf.Lerp(air[n + k], a, k / (float)Fade);
                float hum = 0.5f * Mathf.Sin(2f * Mathf.PI * 110f * t) + 0.2f * Mathf.Sin(2f * Mathf.PI * 220f * t);
                return 0.6f * a * 4f + 0.25f * hum;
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

        /// <summary>Lock taken: a clean rising two-note tone.</summary>
        public static AudioClip LockTone()
        {
            return Build("LockTone", 0.24f, t =>
            {
                float f = t < 0.1f ? 880f : 1320f;
                float local = t < 0.1f ? t : t - 0.1f;
                float env = Mathf.Min(1f, local * 400f) * (t < 0.1f ? Mathf.Clamp01((0.1f - t) * 300f) : Mathf.Exp(-local * 14f));
                return 0.45f * env * Mathf.Sin(2f * Mathf.PI * f * t);
            });
        }

        /// <summary>Lock dropped: a short falling blip.</summary>
        public static AudioClip LockLost()
        {
            return Build("LockLost", 0.12f, t =>
            {
                // Phase of a sweep from 990 Hz down to 520 Hz over the clip.
                float phase = 2f * Mathf.PI * (990f * t - (990f - 520f) * t * t / (2f * 0.12f));
                float env = Mathf.Min(1f, t * 500f) * Mathf.Exp(-t * 22f);
                return 0.4f * env * Mathf.Sin(phase);
            });
        }

        /// <summary>A range step or mode change: a small, dry selector click.</summary>
        public static AudioClip RangeClick()
        {
            var rng = new System.Random(311);
            return Build("RangeClick", 0.04f, t =>
            {
                float tick = Mathf.Sin(2f * Mathf.PI * 2600f * t) * Mathf.Exp(-t * 240f);
                float snap = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 400f);
                return 0.35f * tick + 0.25f * snap;
            });
        }

        /// <summary>
        /// A good lase, analog and gritty (owner 2026-12-11, weapon arm Task 3): a relay clacks in, then a two-step tone
        /// (1500 then 2100 Hz) driven into clipping, crackling, through a dull little speaker.
        /// </summary>
        public static AudioClip LaseChirp()
        {
            var rng = new System.Random(1312);
            const float len = 0.2f, start = 0.012f, step = 0.07f;
            float phase = 0f, crackle = 0f, low = 0f;
            return Build("LaseChirp", len, t =>
            {
                // The relay: a hard noise snap and a short metal ring, gone in a few milliseconds.
                float relay = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 900f)
                              + 0.6f * Mathf.Sin(2f * Mathf.PI * 3100f * t) * Mathf.Exp(-t * 700f);
                float tone = 0f;
                float u = t - start;
                if (u > 0f)
                {
                    phase += 2f * Mathf.PI * (u < step ? 1500f : 2100f) / Rate;
                    float env = Mathf.Min(1f, u * 330f) * Mathf.Clamp01((len - t) * 66f);
                    float driven = (float)System.Math.Tanh(3.0 * Mathf.Sin(phase));
                    if (rng.NextDouble() < 0.006)
                    {
                        crackle = (rng.NextDouble() < 0.5 ? -1f : 1f) * (0.25f + 0.2f * (float)rng.NextDouble());
                    }

                    tone = env * (0.22f * driven + crackle);
                }

                crackle *= 0.5f;
                low += (tone - low) * 0.6f;   // the speaker
                return Mathf.Clamp(0.8f * relay + low, -0.95f, 0.95f);
            });
        }

        /// <summary>A cockpit toggle switch flipping: a firm two-stage snap.</summary>
        public static AudioClip SwitchClick()
        {
            var rng = new System.Random(707);
            return Build("SwitchClick", 0.07f, t =>
            {
                float first = Mathf.Sin(2f * Mathf.PI * 1500f * t) * Mathf.Exp(-t * 200f);
                float late = t > 0.018f ? Mathf.Sin(2f * Mathf.PI * 900f * t) * Mathf.Exp(-(t - 0.018f) * 160f) : 0f;
                float snap = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 350f);
                return 0.35f * first + 0.3f * late + 0.25f * snap;
            });
        }

        /// <summary>The arm cannon firing: a hard crack, a deep body thump and a long rumbling tail.</summary>
        public static AudioClip CannonBoom()
        {
            var rng = new System.Random(1911);
            float lowNoise = 0f;
            return Build("CannonBoom", 1.4f, t =>
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lowNoise += 0.04f * (white - lowNoise);   // a one-pole low-pass: the rumble
                float crack = white * Mathf.Exp(-t * 70f);
                float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(65f, 32f, Mathf.Min(1f, t / 0.4f)) * t) * Mathf.Exp(-t * 6f);
                float rumble = lowNoise * 6f * Mathf.Min(1f, t * 40f) * Mathf.Exp(-t * 2.6f);
                return 0.55f * crack + 0.75f * thump + 0.5f * rumble;
            });
        }

        /// <summary>A trigger pull that does not fire (SAFE or empty): a dull, dry firing-pin click.</summary>
        public static AudioClip DryClick()
        {
            var rng = new System.Random(66);
            return Build("DryClick", 0.08f, t =>
            {
                float pin = Mathf.Sin(2f * Mathf.PI * 1100f * t) * Mathf.Exp(-t * 180f);
                float body = Mathf.Sin(2f * Mathf.PI * 260f * t) * Mathf.Exp(-t * 70f);
                float snap = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 500f);
                return 0.3f * pin + 0.45f * body + 0.3f * snap;
            });
        }

        /// <summary>A spent casing landing: a bright, ringing brass clink.</summary>
        public static AudioClip CasingClink()
        {
            var rng = new System.Random(808);
            return Build("CasingClink", 0.35f, t =>
            {
                float ring = Mathf.Sin(2f * Mathf.PI * 2350f * t) * Mathf.Exp(-t * 14f);
                float overtone = Mathf.Sin(2f * Mathf.PI * 3720f * t) * Mathf.Exp(-t * 22f);
                float hit = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 300f);
                return 0.3f * ring + 0.15f * overtone + 0.3f * hit;
            });
        }

        /// <summary>A shell shattering a range plate: a sharp crack and a ringing steel clang.</summary>
        public static AudioClip TargetHit()
        {
            var rng = new System.Random(1213);
            return Build("TargetHit", 0.9f, t =>
            {
                float crack = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 45f);
                float clang = (Mathf.Sin(2f * Mathf.PI * 523f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 1391f * t)) * Mathf.Exp(-t * 6f);
                float body = Mathf.Sin(2f * Mathf.PI * 140f * t) * Mathf.Exp(-t * 18f);
                return 0.6f * crack + 0.3f * clang + 0.35f * body;
            });
        }

        /// <summary>A loose ammo box landing: a hollow steel clatter with a rattle of rounds inside.</summary>
        public static AudioClip BoxClatter()
        {
            var rng = new System.Random(2604);
            return Build("BoxClatter", 0.4f, t =>
            {
                float body = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(210f, 150f, t / 0.4f) * t) * Mathf.Exp(-t * 18f);
                float shell = (Mathf.Sin(2f * Mathf.PI * 760f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1270f * t)) * Mathf.Exp(-t * 26f);
                float rattle = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 12f) * (Mathf.Sin(2f * Mathf.PI * 31f * t) > 0.3f ? 1f : 0.2f);
                return 0.55f * body + 0.2f * shell + 0.25f * rattle;
            });
        }

        /// <summary>A box dropping into a rack slot: a heavy, short steel-on-steel clank.</summary>
        public static AudioClip BoxClank()
        {
            var rng = new System.Random(1515);
            return Build("BoxClank", 0.3f, t =>
            {
                float hit = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 120f);
                float ring = (Mathf.Sin(2f * Mathf.PI * 480f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 1130f * t)) * Mathf.Exp(-t * 20f);
                float body = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(130f, 80f, t / 0.3f) * t) * Mathf.Exp(-t * 22f);
                return 0.4f * hit + 0.25f * ring + 0.6f * body;
            });
        }

        /// <summary>A box seating in the mount: a deep, solid clunk and a latch tick.</summary>
        public static AudioClip BoxSeat()
        {
            var rng = new System.Random(3131);
            return Build("BoxSeat", 0.3f, t =>
            {
                float body = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(110f, 70f, t / 0.3f) * t) * Mathf.Exp(-t * 20f);
                float latch = t > 0.05f ? Mathf.Sin(2f * Mathf.PI * 1700f * t) * Mathf.Exp(-(t - 0.05f) * 150f) : 0f;
                float hit = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 140f);
                return 0.75f * body + 0.25f * latch + 0.3f * hit;
            });
        }

        /// <summary>The chain dragged across the cradle: a run of metallic link rattles.</summary>
        public static AudioClip ChainRattle()
        {
            var rng = new System.Random(4242);
            return Build("ChainRattle", 0.35f, t =>
            {
                float links = Mathf.Sin(2f * Mathf.PI * 22f * t) > 0.6f ? 1f : 0f;
                float ring = Mathf.Sin(2f * Mathf.PI * 1900f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 2900f * t);
                float grit = (float)(rng.NextDouble() * 2.0 - 1.0);
                float envelope = Mathf.Clamp01(t / 0.02f) * Mathf.Clamp01((0.35f - t) / 0.08f);
                return envelope * (0.25f * links * ring + 0.12f * grit * links);
            });
        }

        /// <summary>The breech lid slammed shut: a heavy steel bang with a short ring.</summary>
        public static AudioClip LidSlam()
        {
            var rng = new System.Random(5150);
            return Build("LidSlam", 0.45f, t =>
            {
                float hit = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 90f);
                float body = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(150f, 85f, t / 0.45f) * t) * Mathf.Exp(-t * 14f);
                float ring = Mathf.Sin(2f * Mathf.PI * 620f * t) * Mathf.Exp(-t * 18f);
                return 0.5f * hit + 0.7f * body + 0.18f * ring;
            });
        }

        /// <summary>An empty box kicked out: a spring clack, then a scrape down the chute.</summary>
        public static AudioClip BoxKick()
        {
            var rng = new System.Random(6060);
            float low = 0f;
            return Build("BoxKick", 0.6f, t =>
            {
                float clack = Mathf.Sin(2f * Mathf.PI * 900f * t) * Mathf.Exp(-t * 70f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += 0.2f * (white - low);
                float scrape = t > 0.06f ? low * Mathf.Exp(-(t - 0.06f) * 5f) * Mathf.Clamp01((0.6f - t) / 0.1f) : 0f;
                return 0.5f * clack + 1.2f * scrape;
            });
        }

        /// <summary>The prime lever thrown: a heavy two-part mechanical clack.</summary>
        public static AudioClip PrimeClack()
        {
            var rng = new System.Random(7070);
            return Build("PrimeClack", 0.35f, t =>
            {
                float first = Mathf.Sin(2f * Mathf.PI * 240f * t) * Mathf.Exp(-t * 35f);
                float second = t > 0.09f ? Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(130f, 90f, t / 0.35f) * t) * Mathf.Exp(-(t - 0.09f) * 22f) : 0f;
                float snap = (float)(rng.NextDouble() * 2.0 - 1.0) * (Mathf.Exp(-t * 200f) + (t > 0.09f ? Mathf.Exp(-(t - 0.09f) * 160f) : 0f));
                return 0.4f * first + 0.7f * second + 0.35f * snap;
            });
        }

        /// <summary>The power cell seating: a heavy clunk, then an electric hum that rises and settles.</summary>
        public static AudioClip CellSeat()
        {
            var rng = new System.Random(8181);
            float phase = 0f;
            return Build("CellSeat", 1.1f, t =>
            {
                float clunk = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 70f, Mathf.Min(1f, t / 0.25f)) * t) * Mathf.Exp(-t * 16f);
                float hit = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 120f);
                float freq = Mathf.Lerp(55f, 110f, Mathf.Clamp01((t - 0.1f) / 0.7f));
                phase += 2f * Mathf.PI * freq / Rate;
                float hum = (Mathf.Sin(phase) + 0.35f * Mathf.Sin(3f * phase)) * Mathf.Clamp01((t - 0.08f) / 0.2f) * Mathf.Clamp01((1.1f - t) / 0.4f);
                return 0.7f * clunk + 0.3f * hit + 0.3f * hum;
            });
        }

        /// <summary>A start-up switch accepted: a short tone that rises with each stage (0, 1, 2).</summary>
        public static AudioClip PowerStage(int stage)
        {
            float baseFreq = 330f * Mathf.Pow(1.26f, Mathf.Clamp(stage, 0, 4));
            float phase = 0f;
            return Build($"PowerStage{stage}", 0.35f, t =>
            {
                float freq = baseFreq * Mathf.Lerp(0.9f, 1.05f, Mathf.Min(1f, t / 0.2f));
                phase += 2f * Mathf.PI * freq / Rate;
                float env = Mathf.Min(1f, t * 200f) * Mathf.Exp(-t * 7f);
                return 0.35f * env * (Mathf.Sin(phase) + 0.25f * Mathf.Sin(2f * phase));
            });
        }

        /// <summary>The armour shutters sliding: a long, rough metal grind with a clunk at each end.</summary>
        public static AudioClip ShutterGrind()
        {
            const float length = 1.6f;
            var rng = new System.Random(2323);
            float low = 0f;
            return Build("ShutterGrind", length, t =>
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += 0.08f * (white - low);
                float judder = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 17f * t);
                float grind = low * 4f * judder * Mathf.Clamp01(t / 0.1f) * Mathf.Clamp01((length - 0.1f - t) / 0.2f);
                float start = Mathf.Sin(2f * Mathf.PI * 90f * t) * Mathf.Exp(-t * 25f);
                float te = t - (length - 0.12f);
                float stop = te > 0f ? Mathf.Sin(2f * Mathf.PI * 70f * te) * Mathf.Exp(-te * 30f) : 0f;
                return 0.45f * grind + 0.5f * start + 0.6f * stop;
            });
        }

        /// <summary>
        /// The reactor idling: a low, quiet hum. Loops seamlessly (every partial is a whole number of
        /// cycles in the 1 s clip); played in-head while the mech is powered.
        /// </summary>
        public static AudioClip ReactorIdle()
        {
            return Build("ReactorIdle", 1f, t =>
            {
                float hum = Mathf.Sin(2f * Mathf.PI * 48f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 96f * t);
                float beat = 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 3f * t);
                return 0.3f * hum * beat + 0.05f * Mathf.Sin(2f * Mathf.PI * 240f * t);
            });
        }

        // ---- the start-up and cabin (cockpit finish Task 20) ----------------------------------------------------
        // Loops are 1 or 2 s with every tone a whole number of cycles in them, and their noise run on a fade past the end
        // and faded back in at the start (LoopNoise), so they loop without a click.

        /// <summary>Low-passed noise, n samples, its start faded in from a run past its end: it loops seamlessly.</summary>
        static float[] LoopNoise(int seed, float length, float smooth)
        {
            int n = Mathf.CeilToInt(Rate * length);
            const int Fade = Rate / 10;
            var rng = new System.Random(seed);
            var raw = new float[n + Fade];
            float lp = 0f;
            for (int k = 0; k < raw.Length; k++)
            {
                lp += smooth * ((float)(rng.NextDouble() * 2.0 - 1.0) - lp);
                raw[k] = lp;
            }
            var o = new float[n];
            for (int k = 0; k < n; k++) o[k] = k < Fade ? Mathf.Lerp(raw[n + k], raw[k], k / (float)Fade) : raw[k];
            float peak = 1e-6f;
            foreach (float v in o) peak = Mathf.Max(peak, Mathf.Abs(v));
            for (int k = 0; k < n; k++) o[k] /= peak;
            return o;
        }

        static float Noise(float[] loop, float t) => loop[Mathf.Min((int)(t * Rate), loop.Length - 1)];

        /// <summary>A relay pulling in (or dropping out): a hard tick with a short metal ring and a small thump.</summary>
        public static AudioClip RelayClick()
        {
            var rng = new System.Random(808);
            return Build("RelayClick", 0.09f, t =>
            {
                float tick = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 900f);
                float ring = Mathf.Sin(2f * Mathf.PI * 2400f * t) * Mathf.Exp(-t * 110f);
                float thump = Mathf.Sin(2f * Mathf.PI * 170f * t) * Mathf.Exp(-t * 70f);
                return 0.8f * tick + 0.3f * ring + 0.35f * thump;
            });
        }

        /// <summary>The APU running: a turbine whine over rushing air, a 1 s loop; its source sets the pitch by its speed.</summary>
        public static AudioClip ApuWhine()
        {
            float[] air = LoopNoise(4101, 1f, 0.25f);
            return Build("ApuWhine", 1f, t =>
            {
                float w = 2f * Mathf.PI * t;
                float whine = Mathf.Sin(w * 420f) + 0.45f * Mathf.Sin(w * 840f) + 0.2f * Mathf.Sin(w * 1260f) + 0.1f * Mathf.Sin(w * 2950f);
                float wobble = 0.85f + 0.15f * Mathf.Sin(w * 7f);
                return 0.22f * whine * wobble + 0.25f * Noise(air, t);
            });
        }

        /// <summary>A starter turning a drive over: a geared grind that swells on each compression stroke, five a second,
        /// a 1 s loop.</summary>
        public static AudioClip StarterCrank()
        {
            float[] grit = LoopNoise(4202, 1f, 0.3f);
            return Build("StarterCrank", 1f, t =>
            {
                float w = 2f * Mathf.PI * t;
                float stroke = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(w * 5f), 2f);   // 0..1, five strokes
                // a buzzy motor (a few harmonics of 95 Hz: a raw saw would jump at the loop's seam)
                float motor = 0.6f * (Mathf.Sin(w * 95f) + 0.5f * Mathf.Sin(w * 190f) + 0.33f * Mathf.Sin(w * 285f) + 0.25f * Mathf.Sin(w * 380f));
                return (0.15f + 0.85f * stroke) * (0.35f * motor + 0.3f * Noise(grit, t)) + 0.25f * stroke * Mathf.Sin(w * 45f);
            });
        }

        /// <summary>A drive cut to IDLE before it was turning fast enough: two or three wet pops and a sag.</summary>
        public static AudioClip DriveCough()
        {
            var rng = new System.Random(4303);
            float low = 0f;
            float[] pops = { 0f, 0.17f, 0.31f };
            return Build("DriveCough", 0.7f, t =>
            {
                low += 0.12f * ((float)(rng.NextDouble() * 2.0 - 1.0) - low);
                float e = 0f;
                for (int i = 0; i < pops.Length; i++)
                {
                    float d = t - pops[i];
                    if (d >= 0f) e += (1f - 0.3f * i) * Mathf.Exp(-d * 28f);
                }
                return Mathf.Clamp(e, 0f, 1.2f) * (0.7f * low * 3f + 0.4f * Mathf.Sin(2f * Mathf.PI * 55f * t));
            });
        }

        /// <summary>A drive catching: a bark, then its note climbing and settling into the run.</summary>
        public static AudioClip DriveCatch()
        {
            var rng = new System.Random(4404);
            float low = 0f, phase = 0f;
            return Build("DriveCatch", 1.0f, t =>
            {
                low += 0.15f * ((float)(rng.NextDouble() * 2.0 - 1.0) - low);
                float f = Mathf.Lerp(30f, 52f, Mathf.Clamp01(t / 0.4f));
                phase += 2f * Mathf.PI * f / Rate;
                float bark = Mathf.Exp(-t * 18f);
                float roar = Mathf.Clamp01(t / 0.08f) * Mathf.Exp(-t * 4.5f);
                return 0.9f * bark * low * 3f + 0.6f * roar * (Mathf.Sin(phase) + 0.4f * Mathf.Sin(2f * phase)) + 0.25f * roar * low * 2f;
            });
        }

        /// <summary>A drive running, with its generator: a low throb of firing pulses, twelve a second, and a faint
        /// generator whine; a 1 s loop, its source setting the pitch by the drive's speed.</summary>
        public static AudioClip DriveRun()
        {
            float[] rough = LoopNoise(4505, 1f, 0.08f);
            return Build("DriveRun", 1f, t =>
            {
                float w = 2f * Mathf.PI * t;
                float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(w * 12f), 3f);
                float body = Mathf.Sin(w * 36f) + 0.5f * Mathf.Sin(w * 72f) + 0.2f * Mathf.Sin(w * 108f);
                float gen = 0.06f * Mathf.Sin(w * 400f) + 0.03f * Mathf.Sin(w * 800f);
                return 0.3f * body * (0.55f + 0.45f * pulse) + 0.3f * pulse * Noise(rough, t) + gen;
            });
        }

        /// <summary>A CRT coming on: the degauss thunk, a buzz dying away under it, and a faint rising sweep.</summary>
        public static AudioClip CrtThunk()
        {
            var rng = new System.Random(4606);
            float phase = 0f;
            return Build("CrtThunk", 0.6f, t =>
            {
                float thump = Mathf.Sin(2f * Mathf.PI * 75f * t) * Mathf.Exp(-t * 22f);
                float buzz = (Mathf.Sin(2f * Mathf.PI * 60f * t) > 0f ? 1f : -1f) * 0.25f * Mathf.Exp(-t * 9f);
                phase += 2f * Mathf.PI * Mathf.Lerp(900f, 3200f, t / 0.6f) / Rate;
                float sweep = 0.05f * Mathf.Sin(phase) * Mathf.Exp(-t * 6f);
                float crack = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 300f);
                return 0.7f * thump + 0.5f * buzz + sweep + 0.4f * crack;
            });
        }

        /// <summary>A CRT on: its 15.7 kHz line whine, faint, over a little mains buzz; a 1 s loop.</summary>
        public static AudioClip CrtWhine()
        {
            return Build("CrtWhine", 1f, t =>
            {
                float w = 2f * Mathf.PI * t;
                return 0.045f * Mathf.Sin(w * 15734f) + 0.03f * Mathf.Sin(w * 100f) + 0.012f * Mathf.Sin(w * 200f);
            });
        }

        /// <summary>The cabin: a deep structural rumble and moving air, a 2 s loop; louder as the drives spin.</summary>
        public static AudioClip CabinBed()
        {
            float[] deep = LoopNoise(4707, 2f, 0.01f);
            float[] air = LoopNoise(4708, 2f, 0.2f);
            return Build("CabinBed", 2f, t =>
            {
                float hum = Mathf.Sin(2f * Mathf.PI * 31f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 62f * t);
                return 0.5f * Noise(deep, t) + 0.12f * Noise(air, t) + 0.15f * hum;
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

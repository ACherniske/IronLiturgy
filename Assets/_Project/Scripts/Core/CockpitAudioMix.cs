using System;

namespace IronLiturgy.Core
{
    /// <summary>What the cockpit's sounds listen to: the start-up as it stands this frame.</summary>
    public struct AudioState
    {
        public bool Live;               // key and BATT: the bus
        public float ApuRpm;            // 0..1
        public bool CrankL, CrankR;     // a starter turning its drive over
        public float RpmL, RpmR;        // 0..1, spinning up or winding down
        public bool RunL, RunR;         // caught and running
        public int CoughsL, CoughsR;    // cut to IDLE too soon, counted
        public bool Powered;            // LEG LOCKS home: all five steps done
    }

    /// <summary>The one-shots a change sets off.</summary>
    [Flags]
    public enum AudioCue
    {
        None = 0,
        RelayOn = 1,
        RelayOff = 2,
        CrtOn = 4,
        CoughL = 8,
        CoughR = 16,
        CatchL = 32,
        CatchR = 64,
        LocksFree = 128,
    }

    /// <summary>
    /// The cockpit's start-up and cabin sounds as rules (cockpit finish Task 20): from the start-up's state, each loop's
    /// level (0..1) and pitch, and the one-shots its changes set off. The APU and the drives are heard by their speed,
    /// so they spin down audibly after the key comes out; the screens and the relay follow the bus at once. The first
    /// update only learns the state (a mech loaded powered clicks nothing). No allocations.
    /// </summary>
    public sealed class CockpitAudioMix
    {
        public float Apu, ApuPitch = 1f;
        public float CrankL, CrankR;
        public float DriveL, DriveR, DrivePitchL = 1f, DrivePitchR = 1f;
        public float Bed;
        public float Crt;

        AudioState _last;
        bool _known;

        public AudioCue Update(in AudioState s)
        {
            Apu = s.ApuRpm > 0.01f ? (float)Math.Pow(s.ApuRpm, 0.7) : 0f;
            ApuPitch = 0.35f + 0.75f * s.ApuRpm;
            CrankL = s.CrankL ? 1f : 0f;
            CrankR = s.CrankR ? 1f : 0f;
            DriveL = Drive(s.RpmL, s.RunL);
            DriveR = Drive(s.RpmR, s.RunR);
            DrivePitchL = 0.45f + 0.65f * s.RpmL;
            DrivePitchR = 0.45f + 0.65f * s.RpmR;
            float spin = Math.Max(s.RpmL, s.RpmR);
            Bed = spin > 0.01f || s.Live ? Math.Min(1f, (s.Live ? 0.15f : 0f) + 0.85f * spin) : 0f;
            Crt = s.Live ? 1f : 0f;

            AudioCue cue = AudioCue.None;
            if (_known)
            {
                if (s.Live && !_last.Live) cue |= AudioCue.RelayOn | AudioCue.CrtOn;
                if (!s.Live && _last.Live) cue |= AudioCue.RelayOff;
                if (s.CoughsL > _last.CoughsL) cue |= AudioCue.CoughL;
                if (s.CoughsR > _last.CoughsR) cue |= AudioCue.CoughR;
                if (s.RunL && !_last.RunL) cue |= AudioCue.CatchL;
                if (s.RunR && !_last.RunR) cue |= AudioCue.CatchR;
                if (s.Powered && !_last.Powered) cue |= AudioCue.LocksFree;
            }
            _last = s;
            _known = true;
            return cue;
        }

        // A drive: heard by its speed; running, the firing adds weight over a freewheeling spin.
        static float Drive(float rpm, bool running) => rpm > 0.01f ? (float)Math.Pow(rpm, 0.8) * (running ? 1f : 0.55f) : 0f;
    }
}

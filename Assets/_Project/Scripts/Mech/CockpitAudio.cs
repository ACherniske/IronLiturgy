using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The cockpit's start-up and cabin sounds (cockpit finish Task 20). Each frame it reads the start-up
    /// (<see cref="CockpitStartup"/>) into a <see cref="CockpitAudioMix"/> and plays what that says through 3D sources
    /// at the parts: the APU behind the seat, a drive under each side of the floor, the bus relay at POWER, a whine at
    /// each CRT, the leg locks' release, and the cabin's rumble round the pilot. Loops ease toward their levels and stop
    /// when silent; the clips are made once and shared. No allocations after Awake.
    /// </summary>
    public class CockpitAudio : MonoBehaviour
    {
        [SerializeField] CockpitStartup startup;
        [Header("Where each is heard")]
        [SerializeField] Transform apuAt;
        [SerializeField] Transform driveLAt;
        [SerializeField] Transform driveRAt;
        [SerializeField] Transform relayAt;
        [SerializeField] Transform[] crtAt = new Transform[0];
        [SerializeField] Transform locksAt;
        [SerializeField] Transform bedAt;
        [Header("Levels")]
        [SerializeField, Range(0f, 1f)] float master = 1f;
        [SerializeField, Range(0f, 1f)] float apuVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] float crankVolume = 0.7f;
        [SerializeField, Range(0f, 1f)] float driveVolume = 0.65f;
        [SerializeField, Range(0f, 1f)] float bedVolume = 0.35f;
        [SerializeField, Range(0f, 1f)] float crtVolume = 0.5f;
        [SerializeField, Range(0f, 1f)] float cueVolume = 0.8f;
        [Tooltip("How fast a loop's level follows its system, per second.")]
        [SerializeField] float ease = 3f;

        public CockpitStartup Startup => startup;
        public Transform ApuAt => apuAt;
        public Transform DriveLAt => driveLAt;
        public Transform DriveRAt => driveRAt;
        public Transform RelayAt => relayAt;
        public Transform[] CrtAt => crtAt;
        public Transform LocksAt => locksAt;
        public Transform BedAt => bedAt;

        static AudioClip s_apu, s_crank, s_drive, s_bed, s_crt, s_relay, s_cough, s_catch, s_thunk, s_hiss, s_clank;

        readonly CockpitAudioMix _mix = new CockpitAudioMix();
        AudioSource _apu, _crankL, _crankR, _driveL, _driveR, _bed, _relay, _locks, _cueL, _cueR;
        AudioSource[] _crt, _crtCue;
        bool _ready;

        /// <summary>The scene's wiring, from the builder.</summary>
        public void Bind(CockpitStartup start, Transform apu, Transform driveL, Transform driveR, Transform relay,
                         Transform[] crts, Transform locks, Transform bed)
        {
            startup = start;
            apuAt = apu;
            driveLAt = driveL;
            driveRAt = driveR;
            relayAt = relay;
            crtAt = crts;
            locksAt = locks;
            bedAt = bed;
        }

        void Awake()
        {
            if (s_apu == null)
            {
                s_apu = MechSounds.ApuWhine();
                s_crank = MechSounds.StarterCrank();
                s_drive = MechSounds.DriveRun();
                s_bed = MechSounds.CabinBed();
                s_crt = MechSounds.CrtWhine();
                s_relay = MechSounds.RelayClick();
                s_cough = MechSounds.DriveCough();
                s_catch = MechSounds.DriveCatch();
                s_thunk = MechSounds.CrtThunk();
                s_hiss = MechSounds.HydraulicHiss();
                s_clank = MechSounds.MetalClank();
            }
            _apu = Source(apuAt, s_apu, true, 2f);
            _crankL = Source(driveLAt, s_crank, true, 1.5f);
            _crankR = Source(driveRAt, s_crank, true, 1.5f);
            _driveL = Source(driveLAt, s_drive, true, 2f);
            _driveR = Source(driveRAt, s_drive, true, 2f);
            _bed = Source(bedAt, s_bed, true, 3f);
            _relay = Source(relayAt, null, false, 1f);
            _locks = Source(locksAt, null, false, 1.5f);
            _cueL = Source(driveLAt, null, false, 2f);
            _cueR = Source(driveRAt, null, false, 2f);
            _crt = new AudioSource[crtAt.Length];
            _crtCue = new AudioSource[crtAt.Length];
            for (int i = 0; i < crtAt.Length; i++)
            {
                _crt[i] = Source(crtAt[i], s_crt, true, 0.6f);
                _crtCue[i] = Source(crtAt[i], null, false, 1f);
            }
            _crankR.timeSamples = s_crank.samples / 3;   // the two starters out of step
            _driveR.timeSamples = s_drive.samples / 2;
            _ready = true;
        }

        // A 3D source on its own child at the part (or here when the part is missing).
        AudioSource Source(Transform at, AudioClip loop, bool looping, float near)
        {
            var go = new GameObject(loop != null ? "Audio_" + loop.name : "Audio_Cue");
            go.transform.SetParent(at != null ? at : transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = looping;
            s.clip = loop;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = near;
            s.maxDistance = near * 6f;
            s.dopplerLevel = 0f;
            s.volume = 0f;
            return s;
        }

        void Update()
        {
            if (!_ready || startup == null) return;
            StartupChecklist c = startup.Checklist;
            var state = new AudioState
            {
                Live = startup.BusLive,
                ApuRpm = c.ApuRpm01,
                CrankL = c.Cranking(0),
                CrankR = c.Cranking(1),
                RpmL = c.DriveRpm01(0),
                RpmR = c.DriveRpm01(1),
                RunL = c.DriveRunning(0),
                RunR = c.DriveRunning(1),
                CoughsL = c.Coughs(0),
                CoughsR = c.Coughs(1),
                Powered = startup.Powered,
            };
            AudioCue cue = _mix.Update(state);
            float dt = Time.deltaTime;

            Loop(_apu, _mix.Apu * apuVolume, _mix.ApuPitch, dt);
            Loop(_crankL, _mix.CrankL * crankVolume, 1f, dt * 4f);
            Loop(_crankR, _mix.CrankR * crankVolume, 1f, dt * 4f);
            Loop(_driveL, _mix.DriveL * driveVolume, _mix.DrivePitchL, dt);
            Loop(_driveR, _mix.DriveR * driveVolume, _mix.DrivePitchR, dt);
            Loop(_bed, _mix.Bed * bedVolume, 0.9f + 0.2f * Mathf.Max(state.RpmL, state.RpmR), dt);
            for (int i = 0; i < _crt.Length; i++) Loop(_crt[i], _mix.Crt * crtVolume, 1f, dt * 10f);

            if (cue == AudioCue.None) return;
            float v = cueVolume * master;
            if ((cue & (AudioCue.RelayOn | AudioCue.RelayOff)) != 0) _relay.PlayOneShot(s_relay, v);
            if ((cue & AudioCue.CrtOn) != 0) for (int i = 0; i < _crtCue.Length; i++) _crtCue[i].PlayOneShot(s_thunk, v * 0.7f);
            if ((cue & AudioCue.CoughL) != 0) _cueL.PlayOneShot(s_cough, v);
            if ((cue & AudioCue.CoughR) != 0) _cueR.PlayOneShot(s_cough, v);
            if ((cue & AudioCue.CatchL) != 0) _cueL.PlayOneShot(s_catch, v);
            if ((cue & AudioCue.CatchR) != 0) _cueR.PlayOneShot(s_catch, v);
            if ((cue & AudioCue.LocksFree) != 0)
            {
                _locks.PlayOneShot(s_clank, v);
                _locks.PlayOneShot(s_hiss, v * 0.8f);
            }
        }

        // A loop eased toward its level; started when heard, stopped when silent.
        void Loop(AudioSource s, float level, float pitch, float dt)
        {
            float target = level * master;
            s.volume = Mathf.MoveTowards(s.volume, target, ease * dt);
            s.pitch = pitch;
            if (s.volume > 0.001f) { if (!s.isPlaying) s.Play(); }
            else if (s.isPlaying) s.Stop();
        }
    }
}

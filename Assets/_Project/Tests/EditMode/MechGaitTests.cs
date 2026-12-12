using System.Collections.Generic;
using System.Reflection;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The gait component on a mover built from new GameObjects: walking moves the hips and jolts
    /// the cabin, each plant pulses both hands (harder on its side) and is raised once, the sway and
    /// shake settings take the motion out, a dash rolls with no steps, the mover no longer plays its
    /// own footfalls or snap slam, a still mech is still, and the swinging leg's servo sings.
    /// </summary>
    public class MechGaitTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const float Dt = 1f / 90f;

        static readonly System.Type LeverType = System.Type.GetType("IronLiturgy.Mech.ThrottleLever, IronLiturgy.Mech");
        static readonly System.Type StickType = System.Type.GetType("IronLiturgy.Mech.AimStick, IronLiturgy.Mech");

        readonly List<GameObject> _made = new List<GameObject>();
        readonly List<(Hand hand, float amp, float dur)> _pulses = new List<(Hand, float, float)>();
        readonly List<FootPlant> _plants = new List<FootPlant>();
        MechMover _mover;
        MechGait _gait;
        MechHaptics _haptics;
        Component _lever;
        Component _stick;
        Transform _hips, _cabin;
        AudioSource _footLeftAudio, _footRightAudio;

        GameObject Make(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            _made.Add(go);
            return go;
        }

        static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, F).SetValue(target, value);

        void SetGear(ThrottleStep step)
        {
            var detents = LeverType.GetField("_detents", F).GetValue(_lever);
            typeof(ThrottleDetents).GetProperty("Current", F).SetValue(detents, step);
        }

        void Hold(Vector2 tilt) => StickType.GetMethod("DebugHold").Invoke(_stick, new object[] { tilt });
        void Release() => StickType.GetMethod("DebugRelease").Invoke(_stick, null);

        void Run(float seconds)
        {
            int n = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < n; i++)
            {
                _mover.Tick(Dt);
                _gait.Tick(Dt);
            }
        }

        [SetUp]
        public void SetUp()
        {
            _pulses.Clear();
            _plants.Clear();
            _lever = Make("GearLever").AddComponent(LeverType);
            _stick = Make("MoveStick").AddComponent(StickType);
            var mech = Make("Mech");
            _mover = mech.AddComponent<MechMover>();
            _haptics = mech.AddComponent<MechHaptics>();
            Set(_mover, "throttle", _lever);
            Set(_mover, "moveStick", _stick);
            Set(_mover, "haptics", _haptics);

            var body = Make("Body", mech.transform).transform;
            _hips = Make("Hips", body).transform;
            _hips.localPosition = new Vector3(0f, 1.75f, 0f);
            var torso = Make("Torso", _hips).transform;
            torso.localPosition = new Vector3(0f, -1.75f, 0f);
            _cabin = Make("Cabin", Make("Cockpit", torso).transform).transform;
            _cabin.localPosition = new Vector3(0f, 3.2f, -0.25f);
            var hull = Make("Hull", body).transform;
            var footL = Make("Foot_L", hull).transform;
            footL.localPosition = new Vector3(-0.7f, 0.1f, 0.25f);
            var footR = Make("Foot_R", hull).transform;
            footR.localPosition = new Vector3(0.7f, 0.1f, 0.25f);
            _footLeftAudio = footL.gameObject.AddComponent<AudioSource>();
            _footRightAudio = footR.gameObject.AddComponent<AudioSource>();
            Set(_mover, "footLeft", _footLeftAudio);
            Set(_mover, "footRight", _footRightAudio);

            _gait = mech.AddComponent<MechGait>();
            Set(_gait, "mover", _mover);
            Set(_gait, "haptics", _haptics);
            Set(_gait, "hips", _hips);
            Set(_gait, "cabin", _cabin);
            Set(_gait, "footLeft", footL);
            Set(_gait, "footRight", footR);
            Set(_gait, "footLeftAudio", _footLeftAudio);
            Set(_gait, "footRightAudio", _footRightAudio);

            _mover.Init();
            _gait.Init();
            _haptics.Pulsed += (h, a, d) => _pulses.Add((h, a, d));
            _gait.Planted += p => _plants.Add(p);

            // Through Stop (the neutral interlock), then into Walk.
            Run(0.1f);
            SetGear(ThrottleStep.Walk);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        [Test]
        public void Walking_MovesTheHips_AndJoltsTheCabin()
        {
            Hold(new Vector2(0f, 1f));
            float minY = float.MaxValue, maxY = float.MinValue, maxDrop = 0f;
            for (int i = 0; i < 270; i++)
            {
                _mover.Tick(Dt);
                _gait.Tick(Dt);
                minY = Mathf.Min(minY, _hips.localPosition.y);
                maxY = Mathf.Max(maxY, _hips.localPosition.y);
                maxDrop = Mathf.Max(maxDrop, 3.2f - _cabin.localPosition.y);
            }
            Assert.Greater(maxY - minY, 0.02f, "hips bob");
            Assert.Greater(maxDrop, 0.005f, "cabin jolts on a landing");
            Assert.Greater(_plants.Count, 2);
        }

        [Test]
        public void EachPlant_PulsesBothHands_HarderOnItsSide()
        {
            Hold(new Vector2(0f, 1f));
            for (int i = 0; i < 360; i++)
            {
                int before = _pulses.Count, plantsBefore = _plants.Count;
                _mover.Tick(Dt);
                _gait.Tick(Dt);
                if (_plants.Count == plantsBefore) continue;
                var p = _plants[_plants.Count - 1];
                var mine = p.Foot == Foot.Left ? Hand.Left : Hand.Right;
                var frame = _pulses.GetRange(before, _pulses.Count - before);
                Assert.AreEqual(2, frame.Count, "two pulses per plant");
                var near = frame.Find(x => x.hand == mine);
                var far = frame.Find(x => x.hand != mine);
                Assert.AreEqual(0.8f * p.Strength, near.amp, 1e-4f);
                Assert.AreEqual(0.35f * p.Strength, far.amp, 1e-4f);
            }
            Assert.Greater(_plants.Count, 2);
        }

        [Test]
        public void EachPlant_RaisesPlanted_Once()
        {
            Hold(new Vector2(0f, 1f));
            int seen = 0;
            for (int i = 0; i < 360; i++)
            {
                _mover.Tick(Dt);
                _gait.Tick(Dt);
                if (_gait.Last.Plant.Foot != Foot.None) seen++;
            }
            Assert.Greater(seen, 2);
            Assert.AreEqual(seen, _plants.Count);
        }

        [Test]
        public void SwayZero_HipsStill_ShakeZero_CabinStill()
        {
            _gait.Sway = 0f;
            _gait.Shake = 0f;
            Hold(new Vector2(0f, 1f));
            for (int i = 0; i < 270; i++)
            {
                _mover.Tick(Dt);
                _gait.Tick(Dt);
                Assert.AreEqual(1.75f, _hips.localPosition.y, 1e-5f);
                Assert.AreEqual(0f, _hips.localPosition.x, 1e-5f);
                Assert.AreEqual(3.2f, _cabin.localPosition.y, 1e-5f);
            }
            Assert.Greater(_plants.Count, 2, "the steps still happen");
        }

        [Test]
        public void Dash_NoPlants_ThenOneHeavy()
        {
            Hold(new Vector2(0f, 1f));
            Run(2f);
            int before = _plants.Count;
            Assert.IsTrue(_mover.Motion.RequestDash(1f));
            int guard = 0;
            while (guard++ < 1000)
            {
                _mover.Tick(Dt);
                if (!_mover.Motion.IsRolling) break;   // the roll ends on this frame
                _gait.Tick(Dt);
            }
            Assert.Less(guard, 1000);
            Assert.Greater(guard, 100, "rolled through the dash and its braking");
            Assert.AreEqual(before, _plants.Count, "no steps while rolling");
            _gait.Tick(Dt);
            Assert.AreEqual(before + 1, _plants.Count);
            Assert.AreEqual(StepKind.Heavy, _plants[_plants.Count - 1].Kind);
        }

        [Test]
        public void DashLaunchKick_IsNotCutByTheRumble()
        {
            // A new impulse replaces the one playing, so the rumble waits out the mover's 0.3 s launch kick.
            Hold(new Vector2(0f, 1f));
            Run(2f);
            _pulses.Clear();
            _mover.Tick(Dt, dashPressed: true);   // the pilot's dash: the mover sends its launch kick
            _gait.Tick(Dt);
            int frames = Mathf.RoundToInt(0.29f / Dt);
            for (int i = 1; i < frames; i++)
            {
                _mover.Tick(Dt);
                _gait.Tick(Dt);
            }
            Assert.IsTrue(_mover.Motion.IsRolling, "still rolling");
            Assert.IsTrue(_pulses.Exists(x => Mathf.Approximately(x.amp, 0.5f)), "the launch kick went out");
            Assert.IsFalse(_pulses.Exists(x => Mathf.Approximately(x.amp, 0.15f)), "no rumble pulse during the launch kick");

            Run(0.2f);
            Assert.IsTrue(_pulses.Exists(x => Mathf.Approximately(x.amp, 0.15f)), "the rumble starts after it");
        }

        [Test]
        public void MechMover_NoLongerPlaysFootfalls_OrTheSnapSlam()
        {
            // Modern, stepping round: every pulse comes from a gait plant (two per plant).
            Hold(new Vector2(1f, 0f));
            Run(3f);
            Assert.Greater(_plants.Count, 2);
            Assert.AreEqual(2 * _plants.Count, _pulses.Count, "the mover adds no footfall pulses of its own");

            // Classic snap: one heavy plant, and no slam pulse from the mover.
            Release();
            Run(1f);
            Set(_mover, "scheme", DriveScheme.Classic);
            _mover.Turn.Mode = TurnMode.Snap;
            _plants.Clear();
            _pulses.Clear();
            Hold(new Vector2(1f, 0f));
            _mover.Tick(Dt);
            _gait.Tick(Dt);
            Assert.IsTrue(_mover.SnappedThisFrame, "snapped");
            Assert.AreEqual(1, _plants.Count);
            Assert.AreEqual(StepKind.Heavy, _plants[0].Kind);
            Assert.IsFalse(_pulses.Exists(x => x.hand == Hand.Left && Mathf.Approximately(x.amp, 0.6f) && Mathf.Approximately(x.dur, 0.1f)),
                "no snap slam pulse");
            Assert.AreEqual(2, _pulses.Count);
        }

        [Test]
        public void StandingStill_NoMotion_AfterSettle()
        {
            Run(2f);
            Assert.AreEqual(0, _plants.Count);
            Assert.AreEqual(1.75f, _hips.localPosition.y, 1e-4f);
            Assert.AreEqual(0f, _hips.localPosition.x, 1e-4f);
            Assert.AreEqual(3.2f, _cabin.localPosition.y, 1e-4f);
            Assert.AreEqual(0f, _footLeftAudio.volume, 1e-5f);
            Assert.AreEqual(0f, _footRightAudio.volume, 1e-5f);
        }

        [Test]
        public void SwingingFoot_ServoRises_PlantedFootSilent()
        {
            Hold(new Vector2(0f, 1f));
            int guard = 0;
            do
            {
                _mover.Tick(Dt);
                _gait.Tick(Dt);
            }
            while (!(_gait.Last.Swinging == Foot.Left && Mathf.Abs(_gait.Last.Phase - 0.5f) < 0.02f) && ++guard < 2000);
            Assert.Less(guard, 2000);
            float expected = 0.35f * Mathf.Sin(Mathf.PI * _gait.Last.Phase);
            Assert.AreEqual(expected, _footLeftAudio.volume, 0.01f);
            Assert.AreEqual(0f, _footRightAudio.volume, 1e-5f);
        }
    }
}

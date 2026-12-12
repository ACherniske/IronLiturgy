using System.Collections.Generic;
using System.Reflection;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The flick-driven PokeSwitch on a lever built from new GameObjects, with fake fingertips. The
    /// fingertip is measured in the lever's state frame (its pose for the current state, without the
    /// follow tilt), so mech motion and the lever's own give cancel out.
    /// </summary>
    public class FlickSwitchTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const float Dt = 1f / 72f;
        static readonly Vector3 ToggleCentre = new Vector3(0f, 0.03f, 0f);
        static readonly Vector3 LidCentre = new Vector3(0f, 0f, -0.16f);
        static readonly Vector3 Far = new Vector3(0f, 0f, 5f);

        readonly List<GameObject> _made = new List<GameObject>();
        Transform _root, _left, _right;
        int _changes;

        [SetUp]
        public void SetUp()
        {
            var root = new GameObject("Root");
            _made.Add(root);
            _root = root.transform;
            _left = new GameObject("LeftTip").transform;
            _right = new GameObject("RightTip").transform;
            _left.SetParent(_root, false);
            _right.SetParent(_root, false);
            _left.localPosition = Far;
            _right.localPosition = -Far;
            root.AddComponent<Fingertips>().Bind(_left, _right);
            _changes = 0;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        PokeSwitch Make(float off, float on, bool startOn, Vector3 centre, Vector3 size, out Transform lever)
        {
            var sw = new GameObject("Switch");
            sw.transform.SetParent(_root, false);
            sw.transform.localPosition = new Vector3(0.3f, 1f, 0.2f);
            lever = new GameObject("Lever").transform;
            lever.SetParent(sw.transform, false);
            lever.localRotation = Quaternion.Euler(startOn ? on : off, 0f, 0f);
            var s = sw.AddComponent<PokeSwitch>();
            void Field(string name, object value) => typeof(PokeSwitch).GetField(name, F).SetValue(s, value);
            Field("lever", lever);
            Field("offAngle", off);
            Field("onAngle", on);
            Field("startOn", startOn);
            Field("fingertips", _root.GetComponent<Fingertips>());
            Field("zoneCentre", centre);
            Field("zoneSize", size);
            s.Set(startOn, false);
            s.onChanged.AddListener(_ => _changes++);
            return s;
        }

        // Headset check (owner, 2026-12-08): a switch inside a prefab (the throttle's AUX toggles) can't name
        // the scene's Fingertips; empty, it finds them when it wakes.
        [Test]
        public void EmptyFingertips_FindsTheScenesOnAwake()
        {
            var s = Make(-25f, 25f, false, ToggleCentre, new Vector3(0.06f, 0.06f, 0.06f), out _);
            typeof(PokeSwitch).GetField("fingertips", F).SetValue(s, null);
            typeof(PokeSwitch).GetMethod("Awake", F).Invoke(s, null);
            Assert.AreSame(_root.GetComponent<Fingertips>(), typeof(PokeSwitch).GetField("fingertips", F).GetValue(s));
        }

        PokeSwitch Toggle(out Transform lever) =>
            Make(-25f, 25f, false, ToggleCentre, new Vector3(0.06f, 0.06f, 0.06f), out lever);

        // Where a point / direction of the lever's state frame is in the world (the rest pose is identity here).
        static Vector3 At(Transform lever, float angle, Vector3 local) =>
            lever.parent.TransformPoint(lever.localPosition + Quaternion.Euler(angle, 0f, 0f) * local);

        static Vector3 Dir(Transform lever, float angle, Vector3 local) =>
            lever.parent.TransformDirection(Quaternion.Euler(angle, 0f, 0f) * local);

        static void Tick(PokeSwitch s, int frames = 1)
        {
            for (int i = 0; i < frames; i++) s.Tick(Dt);
        }

        [Test]
        public void FlickForward_TurnsOn_FlickBack_TurnsOff()
        {
            var s = Toggle(out Transform lever);
            _right.position = At(lever, -25f, ToggleCentre);
            Tick(s);
            _right.position += Dir(lever, -25f, Vector3.forward) * 0.016f;
            Tick(s);
            Assert.IsTrue(s.IsOn, "flicked forward: on");
            Assert.AreEqual(1, _changes);
            Assert.AreEqual(Hand.Right, s.LastPokedBy);

            _right.localPosition = -Far;
            Tick(s);
            _left.position = At(lever, 25f, ToggleCentre);
            Tick(s);
            _left.position += Dir(lever, 25f, Vector3.back) * 0.016f;
            Tick(s);
            Assert.IsFalse(s.IsOn, "flicked back: off");
            Assert.AreEqual(2, _changes);
            Assert.AreEqual(Hand.Left, s.LastPokedBy);
        }

        [Test]
        public void SidewaysBrush_DoesNotFlip()
        {
            var s = Toggle(out Transform lever);
            _right.position = At(lever, -25f, ToggleCentre + new Vector3(-0.025f, 0f, 0f));
            Tick(s);
            for (int i = 1; i <= 10; i++)
            {
                _right.position = At(lever, -25f, ToggleCentre + new Vector3(-0.025f + i * 0.005f, 0f, 0f));
                Tick(s);
            }

            Assert.IsFalse(s.IsOn);
            Assert.AreEqual(0, _changes);
        }

        [Test]
        public void OutsideTheZone_DoesNothing()
        {
            var s = Toggle(out Transform lever);
            _right.position = At(lever, -25f, ToggleCentre + new Vector3(0f, 0.05f, 0f));
            Tick(s);
            _right.position += Dir(lever, -25f, Vector3.forward) * 0.03f;
            Tick(s);
            Assert.IsFalse(s.IsOn);
            Assert.AreEqual(0, _changes);
        }

        [Test]
        public void Locked_Refuses_KeepsState()
        {
            var s = Toggle(out Transform lever);
            s.Locked = true;
            _right.position = At(lever, -25f, ToggleCentre);
            Tick(s);
            _right.position += Dir(lever, -25f, Vector3.forward) * 0.02f;
            Tick(s, 20);
            Assert.IsFalse(s.IsOn);
            Assert.AreEqual(0, _changes);
            Assert.Less(Quaternion.Angle(lever.localRotation, Quaternion.Euler(-25f, 0f, 0f)), 0.01f, "the wobble has died away");
        }

        [Test]
        public void NotPokeable_IgnoresTheFinger()
        {
            var s = Toggle(out Transform lever);
            s.Pokeable = false;
            _right.position = At(lever, -25f, ToggleCentre);
            Tick(s);
            _right.position += Dir(lever, -25f, Vector3.forward) * 0.02f;
            Tick(s);
            Assert.IsFalse(s.IsOn);
            Assert.AreEqual(0, _changes);
        }

        [Test]
        public void MechMoving_WithAFingerInTheZone_DoesNotFlip()
        {
            var s = Toggle(out Transform lever);
            _right.position = At(lever, -25f, ToggleCentre);
            Tick(s);
            for (int i = 0; i < 6; i++)
            {
                _root.position += new Vector3(0.5f, 0f, 0.2f);
                _root.rotation *= Quaternion.Euler(0f, 10f, 0f);
                Tick(s);
            }

            Assert.IsFalse(s.IsOn, "the finger rides with the cockpit");
            Assert.AreEqual(0, _changes);
        }

        [Test]
        public void TrackingLost_ThenBackInside_NeedsAFreshPass()
        {
            var s = Toggle(out Transform lever);
            Vector3 forward = Dir(lever, -25f, Vector3.forward);
            _right.position = At(lever, -25f, ToggleCentre) - forward * 0.01f;
            Tick(s);
            _right.position += forward * 0.01f;
            Tick(s);
            _right.gameObject.SetActive(false);
            Tick(s);
            _right.position += forward * 0.02f;
            _right.gameObject.SetActive(true);
            Tick(s);
            Assert.IsFalse(s.IsOn, "the travel while untracked does not count");

            _right.localPosition = -Far;
            Tick(s);
            _right.position = At(lever, -25f, ToggleCentre);
            Tick(s);
            _right.position += forward * 0.016f;
            Tick(s);
            Assert.IsTrue(s.IsOn, "a fresh pass flips it");
        }

        [Test]
        public void SecondHandInTheZone_DoesNotFlipItAgain()
        {
            var s = Toggle(out Transform lever);
            _right.position = At(lever, -25f, ToggleCentre);
            Tick(s);
            _right.position += Dir(lever, -25f, Vector3.forward) * 0.016f;
            Tick(s);
            Assert.IsTrue(s.IsOn);

            // The right hand stays in the zone; the left comes in and pushes back.
            // (It starts 1 cm forward so both pushes, 3.6 cm in all, stay in the 6 cm zone.)
            _left.position = At(lever, 25f, ToggleCentre + new Vector3(0f, 0f, 0.01f));
            Tick(s);
            _left.position += Dir(lever, 25f, Vector3.back) * 0.02f;
            Tick(s);
            Assert.IsTrue(s.IsOn, "the right hand owns the zone");
            Assert.AreEqual(1, _changes);

            _right.localPosition = -Far;
            Tick(s, 2);
            _left.position += Dir(lever, 25f, Vector3.back) * 0.016f;
            Tick(s);
            Assert.IsFalse(s.IsOn, "the left hand owns it once the right has gone");
            Assert.AreEqual(Hand.Left, s.LastPokedBy);
        }

        [Test]
        public void LeverFollow_DoesNotFeedBack()
        {
            var s = Toggle(out Transform lever);
            Vector3 forward = Dir(lever, -25f, Vector3.forward);
            _right.position = At(lever, -25f, ToggleCentre);
            Tick(s);
            _right.position += forward * 0.0075f;
            Tick(s);
            Assert.AreEqual(10f, Quaternion.Angle(lever.localRotation, Quaternion.Euler(-25f, 0f, 0f)), 0.5f,
                "half the travel: 40 % of half the 50 deg swing");
            Assert.IsFalse(s.IsOn);
            _right.position += forward * 0.0076f;
            Tick(s);
            Assert.IsTrue(s.IsOn, "1.51 cm in all, measured in the state frame");
        }

        [Test]
        public void HingedLid_LiftOpens_PushOverShuts()
        {
            var s = Make(105f, 0f, true, LidCentre, new Vector3(0.22f, 0.08f, 0.10f), out Transform lever);
            _right.position = At(lever, 0f, LidCentre);
            Tick(s);
            _right.position += Dir(lever, 0f, Vector3.up) * 0.02f;
            Tick(s);
            Assert.IsFalse(s.IsOn, "lifted the shut lid: open");

            _right.localPosition = -Far;
            Tick(s);
            // Open at 105 deg the lid stands past upright: shutting pushes its raised edge back over.
            _right.position = At(lever, 105f, LidCentre);
            Tick(s);
            _right.position += Dir(lever, 105f, Vector3.down) * 0.02f;
            Tick(s);
            Assert.IsTrue(s.IsOn, "pushed back over: shut");
            Assert.AreEqual(2, _changes);
        }

        // A point of the lever's parent frame (the hinge, before the lever's tilt) in the world.
        static Vector3 Hinge(Transform lever, Vector3 local) => lever.parent.TransformPoint(lever.localPosition + local);

        [Test]
        public void ContinuousPass_PushThroughThenPullBack_FlipsOnce()
        {
            // Final review 1: the zone moves with the lever when it flips; the finger that flipped it
            // must not re-arm in the gap and flip it back on its way out.
            var s = Toggle(out Transform lever);
            for (float z = -0.05f; z <= 0.0135f; z += 0.003f)
            {
                _right.position = Hinge(lever, new Vector3(0f, 0.03f, z));
                Tick(s);
            }

            Assert.IsTrue(s.IsOn, "pushed through: on");
            for (float z = 0.0135f; z >= -0.06f; z -= 0.003f)
            {
                _right.position = Hinge(lever, new Vector3(0f, 0.03f, z));
                Tick(s);
            }

            Assert.IsTrue(s.IsOn, "pulled back out: still on");
            Assert.AreEqual(1, _changes, "one flip for one pass");
        }

        [Test]
        public void Lid_FollowedDownAfterShutting_ThenLifted_DoesNotReopen()
        {
            var s = Make(105f, 0f, true, LidCentre, new Vector3(0.22f, 0.08f, 0.10f), out Transform lever);
            s.Set(false, false);   // open
            Vector3 shut = Dir(lever, 105f, Vector3.down);
            Vector3 start = At(lever, 105f, LidCentre) - shut * 0.01f;
            for (int i = 0; i <= 10; i++)
            {
                _right.position = start + shut * (0.002f * i);
                Tick(s);
            }

            Assert.IsTrue(s.IsOn, "pushed back over: shut");
            // The finger follows the lid's front edge down, 2 cm above it, then lifts away.
            for (int i = 0; i <= 15; i++)
            {
                _right.position = At(lever, 105f * (1f - i / 15f), LidCentre + new Vector3(0f, 0.02f, 0f));
                Tick(s);
            }

            for (int i = 1; i <= 10; i++)
            {
                _right.position += Dir(lever, 0f, Vector3.up) * 0.003f;
                Tick(s);
            }

            Assert.IsTrue(s.IsOn, "lifting the hand away after shutting does not reopen it");
            Assert.AreEqual(1, _changes);
        }

        [Test]
        public void FastFlick_CountsTheFrameItCameIn()
        {
            // Final review 2: a zone 4 cm deep along the flick, crossed in two frames.
            var s = Make(-25f, 25f, false, ToggleCentre, new Vector3(0.06f, 0.06f, 0.04f), out Transform lever);
            Vector3 c = At(lever, -25f, ToggleCentre);
            Vector3 f = Dir(lever, -25f, Vector3.forward);
            _right.position = c - f * 0.03f;
            Tick(s);
            _right.position = c + f * 0.005f;
            Tick(s);
            _right.position = c + f * 0.03f;
            Tick(s);
            Assert.IsTrue(s.IsOn, "the travel from the zone face counts");
        }

        [Test]
        public void HoldingHand_CannotFlick()
        {
            // Final review 4: as with the old poke (in the hand's interaction group), a hand holding
            // something (a cell, a box, the prime lever) has no fingertip.
            _root.GetComponent<Fingertips>().Bind(_left, _right, h => h == Hand.Right);
            var s = Toggle(out Transform lever);
            _right.position = At(lever, -25f, ToggleCentre);
            Tick(s);
            _right.position += Dir(lever, -25f, Vector3.forward) * 0.02f;
            Tick(s);
            Assert.IsFalse(s.IsOn, "the holding hand does not flick");
            _left.position = At(lever, -25f, ToggleCentre);
            Tick(s, 2);
            _left.position += Dir(lever, -25f, Vector3.forward) * 0.02f;
            Tick(s);
            Assert.IsTrue(s.IsOn, "the free hand does");
        }

        [Test]
        public void Tick_AllocatesNothing()
        {
            var s = Toggle(out Transform lever);
            Vector3 centre = At(lever, -25f, ToggleCentre);
            Tick(s, 3);
            using (var gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame"))
            {
                long start = gc.CurrentValue;
                var control = new byte[1024];
                Assert.GreaterOrEqual(gc.CurrentValue - start, 1024, "the counter must see a known 1 KB allocation");
                System.GC.KeepAlive(control);

                long least = long.MaxValue;
                for (int window = 0; window < 3; window++)
                {
                    long before = gc.CurrentValue;
                    for (int i = 0; i < 1000; i++)
                    {
                        int k = i % 40;
                        _right.position = k == 39 ? centre + Vector3.up : centre + Vector3.forward * (k * 0.001f) * (s.IsOn ? -1f : 1f);
                        s.Tick(Dt);
                    }

                    least = System.Math.Min(least, gc.CurrentValue - before);
                }

                Assert.Greater(_changes, 0, "it flipped while measured");
                Assert.AreEqual(0, least, "bytes allocated by 1000 ticks (least of 3 windows)");
            }
        }
    }
}

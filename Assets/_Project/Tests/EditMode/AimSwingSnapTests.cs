using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Snap twist (settings D6.4): with the arm held against its yaw stop, each tilt of the
    /// stick past 75 % twists the torso one fixed step at once; the next step waits for the
    /// stick to come back under 25 %. B's return to centre stays smooth.
    /// </summary>
    public class AimSwingSnapTests
    {
        private const float Dt = 1f / 90f;
        private static readonly Vector2 Right = new Vector2(1, 0);

        /// <summary>A snap-mode swing with the arm already at its right yaw stop.</summary>
        private static AimSwing SnapPinned(float twistLimit = 45f)
        {
            var s = new AimSwing { TwistMode = TurnMode.Snap, TwistLimit = twistLimit };
            s.SetAim(new Vector2(20, 0));
            return s;
        }

        /// <summary>Puts the torso at <paramref name="twist"/> through the legs seam (the hull turns the other way).</summary>
        private static void SetTwist(AimSwing s, float twist)
        {
            s.FollowLegs(-twist, false);
            Assert.AreEqual(twist, s.Twist, 1e-4, "setup");
        }

        private static int Run(AimSwing s, Vector2 stick, int frames)
        {
            int snaps = 0;
            for (int i = 0; i < frames; i++)
            {
                s.Update(stick, 0f, Dt);
                if (s.SnappedThisFrame) snaps++;
                Assert.AreEqual(0f, s.TwistRate, "a snap never leaves a twist rate");
            }
            return snaps;
        }

        [Test]
        public void Snap_OneTilt_OneStep()
        {
            var s = SnapPinned();
            Assert.AreEqual(30f, s.Update(Right, 0f, Dt), 1e-4, "the step lands on the first frame");
            Assert.IsTrue(s.SnappedThisFrame);
            Assert.AreEqual(0, Run(s, Right, 29));
            Assert.AreEqual(30f, s.Twist);
        }

        [Test]
        public void Snap_HeldOver_OneStep()
        {
            var s = SnapPinned();
            Assert.AreEqual(1, Run(s, Right, 270));
            Assert.AreEqual(30f, s.Twist);
        }

        [Test]
        public void Snap_ReleaseAndTiltAgain_SecondStep()
        {
            var s = SnapPinned(90f);
            Run(s, Right, 10);
            Run(s, new Vector2(0.1f, 0), 5);
            Assert.AreEqual(1, Run(s, Right, 10));
            Assert.AreEqual(60f, s.Twist);
        }

        [Test]
        public void Snap_PartBack_NotUnderRearm_NoSecondStep()
        {
            var s = SnapPinned(90f);
            Run(s, Right, 10);
            Run(s, new Vector2(0.4f, 0), 5); // still pinned, but above the 25 % rearm
            Assert.AreEqual(0, Run(s, Right, 10));
            Assert.AreEqual(30f, s.Twist);
        }

        [Test]
        public void Snap_Left_StepsLeft()
        {
            var s = new AimSwing { TwistMode = TurnMode.Snap };
            s.SetAim(new Vector2(-20, 0));
            Assert.AreEqual(1, Run(s, new Vector2(-1, 0), 10));
            Assert.AreEqual(-30f, s.Twist);
        }

        [Test]
        public void Snap_45()
        {
            var s = SnapPinned(90f);
            s.SnapDegrees = 45f;
            Run(s, Right, 10);
            Assert.AreEqual(45f, s.Twist);
        }

        [Test]
        public void Snap_AtStop_NeverPasses()
        {
            var s = SnapPinned(90f);
            SetTwist(s, 75f);
            Assert.AreEqual(1, Run(s, Right, 10));
            Assert.AreEqual(90f, s.Twist);
            Assert.AreEqual(0f, s.LegDrag);
        }

        [Test]
        public void Snap_FlickedEveryOtherFrame_OneStepPerFlick_NeverPasses()
        {
            // Review N3 (Review Focus 3, "flicked once per frame"): full tilt, then centre, frame after frame.
            var s = SnapPinned(90f);
            for (int flick = 0; flick < 6; flick++)
            {
                s.Update(Right, 0f, Dt);
                Assert.AreEqual(flick < 3, s.SnappedThisFrame, $"flick {flick}: a step until the stop");
                Assert.AreEqual(Mathf.Min(30f * (flick + 1), 90f), s.Twist, 1e-4);
                s.Update(Vector2.zero, 0f, Dt);
                Assert.IsFalse(s.SnappedThisFrame, "centring never steps");
            }
            Assert.AreEqual(0f, s.LegDrag);
        }

        [Test]
        public void Snap_LegsFollow_FlickedAtStop_EachFlickToLegs()
        {
            var s = SnapPinned(90f);
            s.LegsFollowAtStop = true;
            SetTwist(s, 90f);
            for (int flick = 0; flick < 4; flick++)
            {
                s.Update(Right, 0f, Dt);
                Assert.AreEqual(30f, s.LegDrag, 1e-4, $"flick {flick}: the whole step goes to the legs");
                Assert.IsTrue(s.SnappedThisFrame);
                s.Update(Vector2.zero, 0f, Dt);
                Assert.AreEqual(0f, s.LegDrag);
            }
            Assert.AreEqual(90f, s.Twist, 1e-4);
        }

        [Test]
        public void Snap_LegsFollow_OverflowToLegs()
        {
            var s = SnapPinned(90f);
            s.LegsFollowAtStop = true;
            SetTwist(s, 75f);
            Assert.AreEqual(15f, s.Update(Right, 0f, Dt), 1e-4);
            Assert.AreEqual(90f, s.Twist);
            Assert.AreEqual(15f, s.LegDrag, 1e-4);
            s.Update(Right, 0f, Dt);
            Assert.AreEqual(0f, s.LegDrag, "the overflow goes to the legs once, not every frame");
        }

        [Test]
        public void Snap_NotPinned_NoStep()
        {
            var s = new AimSwing { TwistMode = TurnMode.Snap };
            Assert.AreEqual(0, Run(s, Right, 10));
            Assert.Greater(s.Aim.x, 0f, "the stick still swings the arm");
            Assert.IsFalse(s.YawPinned);
            Assert.AreEqual(0f, s.Twist);
        }

        [Test]
        public void Snap_PushIntoTheStop_StepsWhenPinned()
        {
            var s = new AimSwing { TwistMode = TurnMode.Snap };
            Assert.AreEqual(1, Run(s, Right, 60)); // the arm reaches its 20° stop in 0.44 s
            Assert.AreEqual(30f, s.Twist);
        }

        [Test]
        public void Snap_ReturnStaysSmooth()
        {
            var s = SnapPinned(90f);
            SetTwist(s, 60f);
            s.ReturnToCentre();
            float first = s.Update(Vector2.zero, 0f, Dt);
            Assert.Less(first, 0f, "the return starts");
            Assert.Greater(first, -0.1f, "it eases in, no jump");
            Assert.Less(s.TwistRate, 0f);
            for (int i = 0; i < 900 && s.Returning; i++) s.Update(Vector2.zero, 0f, Dt);
            Assert.IsFalse(s.Returning);
            Assert.AreEqual(0f, s.Twist);
        }

        [Test]
        public void Snap_TorsoAssist_DoesNotTurn()
        {
            var s = new AimSwing { TwistMode = TurnMode.Snap };
            for (int i = 0; i < 180; i++)
            {
                s.SetTwistAssist(40f); // a plate well past the lock reach
                s.Update(Vector2.zero, 0f, Dt);
            }
            Assert.AreEqual(0f, s.Twist);
        }

        [Test]
        public void Snap_ZeroDt_ChangesNothing()
        {
            var s = SnapPinned();
            Assert.AreEqual(0f, s.Update(Right, 0f, 0f));
            Assert.IsFalse(s.SnappedThisFrame);
            Assert.AreEqual(0f, s.Twist);
            s.Update(Right, 0f, Dt);
            Assert.AreEqual(30f, s.Twist, "the paused frame did not use up the tilt");
        }

        [Test]
        public void Snap_NaNDt_ChangesNothing()
        {
            var s = SnapPinned();
            Assert.AreEqual(0f, s.Update(Right, 0f, float.NaN));
            Assert.IsFalse(s.SnappedThisFrame);
            s.Update(Right, 0f, Dt);
            Assert.AreEqual(30f, s.Twist);
        }

        [Test]
        public void Snap_AlreadyAtTheStop_NoSnapReported()
        {
            var s = SnapPinned(); // stop 45
            Run(s, Right, 5);
            Run(s, Vector2.zero, 5);
            Run(s, Right, 5);
            Assert.AreEqual(45f, s.Twist, "the second step stops at the stop");
            Run(s, Vector2.zero, 5);
            Assert.AreEqual(0, Run(s, Right, 5), "a step that cannot move is no snap (no thud, no vignette)");
            Assert.AreEqual(45f, s.Twist);
        }

        [Test]
        public void Snap_LegsFollow_Left_OverflowToLegs()
        {
            var s = new AimSwing { TwistMode = TurnMode.Snap, TwistLimit = 90f, LegsFollowAtStop = true };
            s.SetAim(new Vector2(-20, 0));
            SetTwist(s, -75f);
            s.Update(new Vector2(-1, 0), 0f, Dt);
            Assert.AreEqual(-90f, s.Twist);
            Assert.AreEqual(-15f, s.LegDrag, 1e-4);
        }

        [Test]
        public void Snap_LegsFollow_AtTheStop_WholeStepToLegs()
        {
            var s = SnapPinned(90f);
            s.LegsFollowAtStop = true;
            SetTwist(s, 90f);
            Assert.AreEqual(1, Run(s, Right, 1), "the legs turned, so it is a snap");
            Assert.AreEqual(90f, s.Twist);
        }

        [Test]
        public void Snap_PinnedSmallTilt_Rearms()
        {
            var s = SnapPinned(90f);
            Run(s, Right, 5);
            Run(s, new Vector2(0.2f, 0), 5); // past the 0.15 deadzone, so still pinned, but under 25 %
            Assert.IsTrue(s.YawPinned);
            Assert.AreEqual(1, Run(s, Right, 5));
            Assert.AreEqual(60f, s.Twist);
        }

        [Test]
        public void Snap_StickLetGoAsBIsPressed_StillRearms()
        {
            var s = SnapPinned(90f);
            Run(s, Right, 5); // 30, trigger spent
            s.ReturnToCentre();
            for (int i = 0; i < 20; i++) s.Update(Vector2.zero, 0f, Dt); // the stick is let go on the return's own frames
            Assert.IsTrue(s.Returning);
            float before = s.Twist;
            s.Update(Right, 0f, Dt);
            Assert.IsFalse(s.Returning, "pushing into the stop takes the torso back");
            Assert.IsTrue(s.SnappedThisFrame, "the let-go during the return rearmed the step");
            Assert.AreEqual(before + 30f, s.Twist, 1e-4);
            Assert.AreEqual(0f, s.TwistRate);
        }

        [Test]
        public void Snap_SwitchedOnWhileTwisting_NeedsAFreshTilt()
        {
            var s = new AimSwing();
            s.SetAim(new Vector2(20, 0));
            for (int i = 0; i < 45; i++) s.Update(Right, 0f, Dt); // smooth, twisting at speed
            Assert.Greater(s.TwistRate, 0f);
            s.TwistMode = TurnMode.Snap;
            float held = s.Twist;
            Assert.AreEqual(0, Run(s, Right, 10), "a tilt begun in Smooth is not a snap");
            Assert.AreEqual(held, s.Twist, "the torso holds");
            Run(s, Vector2.zero, 2);
            Assert.AreEqual(1, Run(s, Right, 2));
            Assert.AreEqual(held + 30f, s.Twist, 1e-4);
        }

        [Test]
        public void Snap_BackFromSmooth_NotPinned_FirstTiltSteps()
        {
            var s = SnapPinned(90f);
            Run(s, Right, 2); // 30, trigger spent
            s.TwistMode = TurnMode.Smooth;
            s.Update(Vector2.zero, 0f, Dt); // let go in Smooth: the trigger hears nothing
            s.TwistMode = TurnMode.Snap;
            Assert.AreEqual(1, Run(s, Right, 1), "not pinned at the switch, so the trigger starts ready");
            Assert.AreEqual(60f, s.Twist, 1e-4);
        }

        [Test]
        public void Snap_SetToSnapAgain_KeepsTheTrigger()
        {
            var s = SnapPinned(90f);
            Run(s, Right, 2);
            Run(s, Vector2.zero, 2); // rearmed
            s.TwistMode = TurnMode.Snap; // a settings write of the same value is no switch
            Assert.AreEqual(1, Run(s, Right, 2));
        }

        /// <summary>Guards the Smooth path through the mode setter; the full Smooth rules are AimSwingTests.</summary>
        [Test]
        public void Smooth_Unchanged()
        {
            var today = new AimSwing();
            today.SetAim(new Vector2(20, 0));
            var s = SnapPinned();
            s.TwistMode = TurnMode.Smooth;
            for (int i = 0; i < 90; i++)
            {
                today.Update(Right, 0f, Dt);
                s.Update(Right, 0f, Dt);
                Assert.IsFalse(s.SnappedThisFrame);
            }
            Assert.AreEqual(today.Twist, s.Twist);
            Assert.AreEqual(today.TwistRate, s.TwistRate);
            Assert.Greater(s.Twist, 0f);
        }
    }
}

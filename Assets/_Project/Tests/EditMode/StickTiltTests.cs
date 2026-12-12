using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The aim joystick's tilt: two angles read from the hand's position around the stick
    /// pivot, relative to where it was grabbed, normalised to -1..1, springing back to
    /// centre when let go.
    /// </summary>
    public class StickTiltTests
    {
        const float h = 0.1f;
        static readonly float half = 0.1f * Mathf.Tan(12.5f * Mathf.Deg2Rad);   // half of the 25 degree throw

        [Test]
        public void Grab_NeverMakesTheStickJump()
        {
            var s = new StickTilt();
            var p = new Vector3(0.03f, 0.1f, 0.02f);
            s.BeginGrab(p);
            s.Drag(p);
            Assert.AreEqual(Vector2.zero, s.Value);
        }

        [Test]
        public void Tilt_RightAndForward_Normalized()
        {
            var s = new StickTilt();
            s.BeginGrab(new Vector3(0, h, 0));
            s.Drag(new Vector3(half, h, 0));
            Assert.AreEqual(0.5f, s.Value.x, 1e-3);
            Assert.AreEqual(0f, s.Value.y, 1e-3);
            s.Drag(new Vector3(0, h, half));
            Assert.AreEqual(0.5f, s.Value.y, 1e-3);
        }

        [Test]
        public void Tilt_ClampsAtFullDeflection()
        {
            var s = new StickTilt();
            s.BeginGrab(new Vector3(0, h, 0));
            s.Drag(new Vector3(-1f, h, 1f));
            Assert.AreEqual(new Vector2(-1f, 1f), s.Value);
        }

        [Test]
        public void Spring_ReturnsToCentre_WithoutOvershoot()
        {
            var s = new StickTilt();
            s.BeginGrab(new Vector3(0, h, 0));
            s.Drag(new Vector3(1f, h, 0));
            s.Spring(0.1f);
            Assert.AreEqual(0.5f, s.Value.x, 1e-4);
            s.Spring(1f);
            Assert.AreEqual(Vector2.zero, s.Value);
        }

        // Owner ruling 2026-11-16: grabbing the stick while it is still springing back holds
        // it where it is; the hand then moves it from there.
        [Test]
        public void Regrab_WhileSpringing_KeepsCurrentTilt()
        {
            var s = new StickTilt();
            s.BeginGrab(new Vector3(0, h, 0));
            s.Drag(new Vector3(1f, h, 0));
            s.Spring(0.12f);                                      // 1.0 -> 0.4 on the way back
            Assert.AreEqual(0.4f, s.Value.x, 1e-4);

            var p = new Vector3(0, h, 0);
            s.BeginGrab(p);
            s.Drag(p);
            Assert.AreEqual(0.4f, s.Value.x, 1e-4, "no jump on the re-grab");
            s.Drag(new Vector3(half, h, 0));
            Assert.AreEqual(0.9f, s.Value.x, 1e-3, "the hand moves it on from 0.4");
        }
    }
}

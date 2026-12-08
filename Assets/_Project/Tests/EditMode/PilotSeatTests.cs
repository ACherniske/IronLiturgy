using IronLiturgy.Mech;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    public class PilotSeatTests
    {
        GameObject root;
        Transform eye;
        XROrigin origin;
        Transform head;
        PilotSeat seat;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Mech");
            root.transform.SetPositionAndRotation(new Vector3(10f, 0f, -4f), Quaternion.Euler(0f, 40f, 0f));

            eye = new GameObject("PilotEyePoint").transform;
            eye.SetParent(root.transform, false);
            eye.localPosition = new Vector3(0f, 3.2f, 0.5f);

            var originGo = new GameObject("XR Origin");
            originGo.transform.SetParent(eye, false);
            origin = originGo.AddComponent<XROrigin>();
            var offset = new GameObject("Camera Offset").transform;
            offset.SetParent(originGo.transform, false);
            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.transform.SetParent(offset, false);
            origin.CameraFloorOffsetObject = offset.gameObject;
            origin.Camera = cam;
            head = cam.transform;

            // A seated pilot: head 1.2 m above the floor, off to one side, turned 70 degrees, level
            // (a tilted head lands off the eye point on purpose: see the pitched test).
            head.localPosition = new Vector3(0.3f, 1.2f, 0.1f);
            head.localRotation = Quaternion.Euler(0f, 70f, 0f);

            seat = root.AddComponent<PilotSeat>();
            var so = new SerializedObject(seat);
            so.FindProperty("origin").objectReferenceValue = origin;
            so.FindProperty("eyePoint").objectReferenceValue = eye;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root);

        static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up).normalized;

        [Test]
        public void Recenter_PutsHeadOnEyePoint()
        {
            seat.Recenter();
            Assert.That(Vector3.Distance(head.position, eye.position), Is.LessThan(1e-3f));
        }

        [Test]
        public void Recenter_TurnsHeadToFaceEyeForward()
        {
            seat.Recenter();
            Assert.That(Vector3.Angle(Flat(head.forward), Flat(eye.forward)), Is.LessThan(0.1f));
        }

        [Test]
        public void Recenter_StandsATiltedOriginUpright()
        {
            origin.transform.localRotation = Quaternion.Euler(0f, 0f, 15f);
            seat.Recenter();
            Assert.That(Vector3.Angle(origin.transform.up, eye.up), Is.LessThan(0.1f));
        }

        [Test]
        public void Recenter_AgainAfterHeadMoves_RealignsHead()
        {
            seat.Recenter();
            head.localPosition += new Vector3(-0.4f, 0.2f, 0.3f);
            head.localRotation = Quaternion.Euler(0f, -50f, 0f);

            seat.Recenter();

            Assert.That(Vector3.Distance(head.position, eye.position), Is.LessThan(1e-3f));
            Assert.That(Vector3.Angle(Flat(head.forward), Flat(eye.forward)), Is.LessThan(0.1f));
        }

        [Test]
        public void NeckOffset_Default()
        {
            var so = new SerializedObject(seat);
            Assert.AreEqual(new Vector3(0f, -0.116f, -0.034f), so.FindProperty("neckOffset").vector3Value);
        }

        [Test]
        public void Recenter_HeadPitched45Down_LandsLikeTheNaturalSample()
        {
            // Looking down at the sticks at the hold: the head turns about the neck, so it sits
            // forward and low of the eye point, where the owner's "pretty natural" pose had it
            // (head vs eye point, eye frame: x -0.028, y -0.058, z +0.072; 2026-12-07).
            head.localRotation = Quaternion.Euler(45f, 70f, 0f);

            seat.Recenter();

            Vector3 rel = eye.InverseTransformPoint(head.position);
            Assert.That(Mathf.Abs(rel.x), Is.LessThan(0.002f), "x " + rel.x);
            Assert.That(Mathf.Abs(rel.y - -0.058f), Is.LessThan(0.002f), "y " + rel.y);
            Assert.That(Mathf.Abs(rel.z - 0.072f), Is.LessThan(0.002f), "z " + rel.z);
            Assert.That(Vector3.Angle(Flat(head.forward), Flat(eye.forward)), Is.LessThan(0.1f));
        }

        [Test]
        public void ReseatWhenSteady_IsPublic_ForAFutureMenu()
        {
            // A later in-game floating menu reseats the pilot on close (owner, 2026-12-07).
            var m = typeof(PilotSeat).GetMethod("ReseatWhenSteady", System.Type.EmptyTypes);
            Assert.IsNotNull(m, "PilotSeat.ReseatWhenSteady()");
            Assert.IsTrue(m.IsPublic);
            seat.ReseatWhenSteady();
        }

        [Test]
        public void AfterRecenter_HeadRidesAlongWhenMechMoves()
        {
            seat.Recenter();
            root.transform.position += new Vector3(0f, 0f, 25f);
            root.transform.Rotate(0f, 90f, 0f);

            Assert.That(Vector3.Distance(head.position, eye.position), Is.LessThan(1e-3f));
            Assert.That(Vector3.Angle(Flat(head.forward), Flat(eye.forward)), Is.LessThan(0.1f));
        }
    }
}

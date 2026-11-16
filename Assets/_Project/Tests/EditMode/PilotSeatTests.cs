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

            // A seated pilot: head 1.2 m above the floor, off to one side, turned 70 degrees.
            head.localPosition = new Vector3(0.3f, 1.2f, 0.1f);
            head.localRotation = Quaternion.Euler(10f, 70f, 0f);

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

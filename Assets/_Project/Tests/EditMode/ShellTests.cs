using System.Collections.Generic;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Task 11: a shell has no collider and no Rigidbody. Each step it raycasts the whole distance
    /// it is about to move, so one long frame cannot carry it through a plate; it stops on what it
    /// hits and finishes, or finishes unspent at its maximum range. Built far above the scene;
    /// steps are driven by hand. (The <see cref="IShellTarget"/> call is tested with Task 12's
    /// range target: Unity will not add a MonoBehaviour from this Editor-only test assembly.)
    /// </summary>
    public class ShellTests
    {
        static readonly Vector3 Origin = new Vector3(0f, 5000f, 0f);
        const float Speed = 200f;

        readonly List<GameObject> _made = new List<GameObject>();
        Shell _shell;
        int _done;
        LayerMask _mask;

        [SetUp]
        public void SetUp()
        {
            var go = Make(new GameObject("TestShell"));
            go.AddComponent<TrailRenderer>();
            _shell = go.AddComponent<Shell>();
            _mask = LayerMask.GetMask("Default", "Target");
            _done = 0;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        GameObject Make(GameObject go)
        {
            _made.Add(go);
            return go;
        }

        // A 3 x 3 x 0.3 m plate across the shell's path, its near face at distance - 0.15.
        Collider Plate(float distance, string layer)
        {
            var face = Make(GameObject.CreatePrimitive(PrimitiveType.Cube));
            face.layer = LayerMask.NameToLayer(layer);
            face.transform.position = Origin + Vector3.forward * distance;
            face.transform.localScale = new Vector3(3f, 3f, 0.3f);
            Physics.SyncTransforms();
            return face.GetComponent<Collider>();
        }

        void Launch(float maxRange = 300f) =>
            _shell.Launch(Origin, Vector3.forward, Speed, maxRange, _mask, s => _done++);

        [Test]
        public void Launch_StartsAtTheOrigin_WithAClearedTracer()
        {
            var trail = _shell.GetComponent<TrailRenderer>();
            trail.AddPosition(Origin + Vector3.back * 50f);   // where a pooled shell last flew
            Assert.AreEqual(1, trail.positionCount, "set-up: the trail has a point");
            Launch();
            Assert.IsTrue(_shell.gameObject.activeSelf);
            Assert.AreEqual(Origin, _shell.transform.position);
            Assert.AreEqual(0, _shell.GetComponent<TrailRenderer>().positionCount, "no streak from where it last was");
            Assert.IsFalse(_shell.Hit);
        }

        [Test]
        public void Step_MovesSpeedTimesDt()
        {
            Launch();
            _shell.Step(0.01f);
            Assert.AreEqual(2f, Vector3.Distance(Origin, _shell.transform.position), 1e-3f);
            Assert.AreEqual(0, _done);
        }

        [Test]
        public void OneLongStep_StillHitsAPlateInsideIt()
        {
            var plate = Plate(10f, "Target");
            Launch();
            _shell.Step(0.1f);   // 20 m in one step, the plate is at 10 m

            Assert.AreEqual(1, _done, "finished once");
            Assert.IsTrue(_shell.Hit);
            Assert.AreSame(plate, _shell.HitCollider);
            Assert.AreEqual(9.85f, _shell.HitPoint.z - Origin.z, 1e-3f, "on the near face");
            Assert.AreEqual(_shell.HitPoint, _shell.transform.position, "stopped there");
            Assert.IsFalse(_shell.gameObject.activeSelf, "put away");
        }

        [Test]
        public void DefaultLayer_IsHitToo()
        {
            var wall = Plate(10f, "Default");
            Launch();
            _shell.Step(0.1f);
            Assert.AreSame(wall, _shell.HitCollider);
        }

        [Test]
        public void LayersOutsideTheMask_AreFlownThrough()
        {
            Plate(10f, "MechParts");
            Launch();
            _shell.Step(0.1f);
            Assert.IsFalse(_shell.Hit);
            Assert.AreEqual(0, _done);
            Assert.AreEqual(20f, _shell.transform.position.z - Origin.z, 1e-3f);
        }

        [Test]
        public void MaxRange_FinishesUnspent_AndNoFurther()
        {
            Plate(31f, "Target");   // its near face is 0.85 m past the range
            Launch(30f);
            for (int i = 0; i < 20 && _done == 0; i++) _shell.Step(0.02f);   // 4 m a step, the last one cut short

            Assert.AreEqual(1, _done);
            Assert.IsFalse(_shell.Hit, "the last step stops at the range");
            Assert.IsNull(_shell.HitCollider);
            Assert.AreEqual(30f, _shell.transform.position.z - Origin.z, 1e-3f);
        }

        [Test]
        public void FinishedShell_DoesNothingMore()
        {
            Plate(10f, "Target");
            Launch();
            _shell.Step(0.1f);
            _shell.Step(0.1f);
            Assert.AreEqual(1, _done);
        }

        [Test]
        public void Relaunch_ClearsTheLastHit()
        {
            Plate(10f, "Target");
            Launch();
            _shell.Step(0.1f);
            Launch();
            Assert.IsFalse(_shell.Hit);
            Assert.IsNull(_shell.HitCollider);
        }
    }
}

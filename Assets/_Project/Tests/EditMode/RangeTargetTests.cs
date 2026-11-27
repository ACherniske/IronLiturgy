using System.Collections.Generic;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Task 12: the pop-up target prefab. A hinged plate (Target layer, Lockable) rises from flat,
    /// stays up, drops; a shell hit while it can be hit scores once, hides the plate and throws six
    /// chunks (Debris, convex, hidden and kinematic until then); the next pop-up puts every chunk
    /// back. Works on a copy far above the scene, driven by hand with <see cref="RangeTarget.Tick"/>.
    /// </summary>
    public class RangeTargetTests
    {
        const string PrefabPath = "Assets/_Project/Prefabs/RangeTarget.prefab";

        GameObject _go;
        RangeTarget _target;
        GameObject _plate;
        Transform _hinge;
        Rigidbody[] _chunks;
        Lockable _lockable;
        int _popped, _scored, _expired;
        TargetHit _lastHit;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath);
            _go = Object.Instantiate(prefab, new Vector3(0f, 5000f, 0f), Quaternion.identity);
            _target = _go.GetComponent<RangeTarget>();
            Assert.IsNotNull(_target, "RangeTarget on the root");
            var so = new SerializedObject(_target);
            _plate = (GameObject)so.FindProperty("plate").objectReferenceValue;
            _hinge = (Transform)so.FindProperty("hinge").objectReferenceValue;
            var list = so.FindProperty("chunks");
            _chunks = new Rigidbody[list.arraySize];
            for (int i = 0; i < _chunks.Length; i++) _chunks[i] = (Rigidbody)list.GetArrayElementAtIndex(i).objectReferenceValue;
            _lockable = _plate != null ? _plate.GetComponent<Lockable>() : null;

            _popped = _scored = _expired = 0;
            _target.Popped += t => _popped++;
            _target.HitScored += (t, h) => { _scored++; _lastHit = h; };
            _target.Expired += t => _expired++;
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
            foreach (var g in _extra) if (g != null) Object.DestroyImmediate(g);
            _extra.Clear();
        }

        const string ShellPath = "Assets/_Project/Prefabs/Shell.prefab";
        readonly List<GameObject> _extra = new List<GameObject>();

        // A real shell from 20 m out on the pad side, aimed at <paramref name="at"/>, flown 40 m in one
        // step: the collider -> GetComponentInParent<IShellTarget> path the cannon uses.
        Shell Fire(Vector3 at)
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ShellPath));
            _extra.Add(go);
            var shell = go.GetComponent<Shell>();
            Vector3 from = at + _go.transform.forward * 20f;
            shell.Launch(from, at - from, 200f, 300f, LayerMask.GetMask("Default", "Target"), null);
            shell.Step(0.2f);
            return shell;
        }

        bool Upright => Vector3.Angle(_plate.transform.up, _go.transform.up) < 0.5f;

        void ShootCentre()
        {
            Vector3 dir = -_plate.transform.forward;   // from the pad side into the face
            _target.OnShellHit(_plate.transform.position - dir * 0.04f, dir);
        }

        [Test]
        public void Prefab_HasAPlate_AndSixHiddenKinematicChunks()
        {
            Assert.IsNotNull(_plate, "plate");
            Assert.IsNotNull(_hinge, "hinge");
            Assert.AreEqual(LayerMask.NameToLayer("Target"), _plate.layer);
            Assert.IsNotNull(_plate.GetComponent<BoxCollider>());
            Assert.IsNotNull(_lockable, "Lockable on the plate");
            Assert.AreEqual(_plate.transform.position, _lockable.AimPoint, "the lock aims at the plate's centre");
            Assert.IsTrue(_plate.transform.IsChildOf(_hinge));

            Assert.AreEqual(6, _chunks.Length);
            int debris = LayerMask.NameToLayer("Debris");
            float area = 0f;
            foreach (var c in _chunks)
            {
                Assert.IsNotNull(c, "chunk");
                Assert.AreEqual(debris, c.gameObject.layer, c.name);
                Assert.IsTrue(c.isKinematic, c.name + " kinematic");
                Assert.IsFalse(c.gameObject.activeSelf, c.name + " hidden");
                var mc = c.GetComponent<MeshCollider>();
                Assert.IsTrue(mc != null && mc.convex, c.name + " convex collider");
                Assert.IsTrue(c.transform.IsChildOf(_hinge), c.name + " rides the hinge");
                area += FaceArea(mc.sharedMesh);
            }

            Assert.AreEqual(1.2f * 1.6f, area, 0.01f, "the chunks tile the 1.2 x 1.6 m plate");
        }

        // The area of the faces looking along +Z (the chunk's front).
        static float FaceArea(Mesh mesh)
        {
            var v = mesh.vertices;
            var n = mesh.normals;
            var t = mesh.triangles;
            float a = 0f;
            for (int i = 0; i < t.Length; i += 3)
            {
                if (n[t[i]].z > 0.99f) a += Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).magnitude * 0.5f;
            }

            return a;
        }

        [Test]
        public void StartsDown_FlatAndNotLockable()
        {
            _target.Tick(0.02f);
            Assert.AreEqual(TargetState.Down, _target.State);
            Assert.AreEqual(90f, Vector3.Angle(_plate.transform.up, _go.transform.up), 0.5f, "lying flat");
            Assert.Less(Vector3.Dot(_plate.transform.up, _go.transform.forward), -0.99f, "fallen back, away from the pad");
            Assert.IsFalse(_lockable.IsLockable);
        }

        [Test]
        public void PopUp_RisesInPointFourSeconds_AndCanBeLocked()
        {
            Assert.IsTrue(_target.PopUp());
            Assert.AreEqual(1, _popped);
            _target.Tick(0.2f);
            Assert.AreEqual(TargetState.Rising, _target.State);
            Assert.AreEqual(45f, Vector3.Angle(_plate.transform.up, _go.transform.up), 1f, "half way");
            Assert.IsTrue(_lockable.IsLockable, "lockable while rising");
            _target.Tick(0.2f);
            Assert.IsTrue(Upright);
            Assert.IsTrue(_lockable.IsLockable);
        }

        [Test]
        public void Expires_Once_AfterItsUpTime_ThenLiesDown()
        {
            _target.PopUp();
            _target.Tick(0.4f);
            _target.Tick(5.9f);
            Assert.AreEqual(0, _expired);
            _target.Tick(0.2f);
            Assert.AreEqual(1, _expired);
            Assert.IsFalse(_lockable.IsLockable, "not lockable while dropping");
            _target.Tick(1f);
            _target.Tick(1f);
            Assert.AreEqual(1, _expired);
            Assert.AreEqual(TargetState.Down, _target.State);
        }

        [Test]
        public void Hit_ScoresOnce_HidesThePlate_AndThrowsTheChunks()
        {
            _target.PopUp();
            _target.Tick(0.4f);
            _target.Tick(1.1f);
            Vector3 face = _plate.transform.position;
            ShootCentre();

            Assert.AreEqual(1, _scored);
            Assert.AreEqual(TargetState.Broken, _target.State);
            Assert.AreEqual(0f, _lastHit.OffsetFromCentre, 1e-3f);
            Assert.AreEqual(_target.Range, _lastHit.Range);
            Assert.AreEqual(1.5f, _lastHit.SecondsUp, 1e-3f);
            Assert.IsFalse(_plate.activeSelf, "plate hidden");
            Assert.IsFalse(_lockable.IsLockable);

            var mode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            try { Physics.Simulate(0.02f); }
            finally { Physics.simulationMode = mode; }

            foreach (var c in _chunks)
            {
                Assert.IsTrue(c.gameObject.activeSelf, c.name + " shown");
                Assert.IsFalse(c.isKinematic, c.name + " dynamic");
                Vector3 away = c.worldCenterOfMass - (face - (-_plate.transform.forward) * 0.2f);
                Assert.Greater(Vector3.Dot(c.linearVelocity, away), 0f, c.name + " thrown away from the hit");
            }

            ShootCentre();
            Assert.AreEqual(1, _scored, "a second shell into the debris scores nothing");
        }

        [Test]
        public void HitWhileDown_ScoresNothing()
        {
            ShootCentre();
            Assert.AreEqual(0, _scored);
            Assert.IsTrue(_plate.activeSelf);
            foreach (var c in _chunks) Assert.IsFalse(c.gameObject.activeSelf);
        }

        [Test]
        public void NextPopUp_PutsEveryChunkBack()
        {
            var poses = new List<(Vector3, Quaternion)>();
            foreach (var c in _chunks) poses.Add((c.transform.localPosition, c.transform.localRotation));

            _target.PopUp();
            _target.Tick(0.4f);
            ShootCentre();
            var mode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            try { for (int i = 0; i < 10; i++) Physics.Simulate(0.02f); }
            finally { Physics.simulationMode = mode; }

            Assert.IsTrue(_target.PopUp());
            Assert.IsTrue(_plate.activeSelf, "plate back");
            for (int i = 0; i < _chunks.Length; i++)
            {
                var c = _chunks[i];
                Assert.IsFalse(c.gameObject.activeSelf, c.name + " hidden");
                Assert.IsTrue(c.isKinematic, c.name + " kinematic");
                Assert.Less(Vector3.Distance(poses[i].Item1, c.transform.localPosition), 1e-4f, c.name + " home");
                Assert.Less(Quaternion.Angle(poses[i].Item2, c.transform.localRotation), 0.01f, c.name + " home");
            }
        }

        [Test]
        public void RealShell_IntoThePlate_Scores()
        {
            _target.PopUp();
            _target.Tick(0.4f);
            var shell = Fire(_plate.transform.position);
            Assert.IsTrue(shell.Hit);
            Assert.AreSame(_plate.GetComponent<Collider>(), shell.HitCollider);
            Assert.AreEqual(1, _scored);
            Assert.AreEqual(0f, _lastHit.OffsetFromCentre, 0.01f);
        }

        [Test]
        public void RealShell_IntoTheBase_ScoresNothing()
        {
            _target.PopUp();
            _target.Tick(0.4f);
            Transform stand = _go.transform.Find("Base");
            Assert.IsNotNull(stand, "Base");
            var shell = Fire(stand.position);
            Assert.IsTrue(shell.Hit, "the shell stops on the base");
            Assert.AreEqual("Base", shell.HitCollider.name);
            Assert.AreEqual(0, _scored, "a low shot into the base is a miss");
            Assert.AreEqual(TargetState.Up, _target.State);
            Assert.IsTrue(_plate.activeSelf, "plate still whole");
        }

        [Test]
        public void WhileBroken_TheHingeIsLeftAlone()
        {
            _target.PopUp();
            _target.Tick(0.4f);
            ShootCentre();
            _hinge.hasChanged = false;
            for (int i = 0; i < 5; i++) _target.Tick(0.02f);
            Assert.IsFalse(_hinge.hasChanged, "the hinge stays still while broken: the flying chunks hang under it");
        }

        [Test]
        public void EveryTarget_SharesOneCrackClip()
        {
            AudioClip a = RangeTarget.CrackClip;
            Assert.IsNotNull(a);
            Assert.AreSame(a, RangeTarget.CrackClip);
        }

        [Test]
        public void ResetDown_PutsItDown_WithThePlateWhole()
        {
            _target.PopUp();
            _target.Tick(0.4f);
            ShootCentre();
            _target.ResetDown();
            Assert.AreEqual(TargetState.Down, _target.State);
            Assert.IsTrue(_plate.activeSelf);
            foreach (var c in _chunks) Assert.IsFalse(c.gameObject.activeSelf);
            Assert.AreEqual(90f, Vector3.Angle(_plate.transform.up, _go.transform.up), 0.5f, "flat again");
        }
    }
}

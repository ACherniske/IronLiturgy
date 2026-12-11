using System.Collections.Generic;
using System.Linq;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Weapon arm plan (2026-12-11): the gun is seen through the right side window with the shutters open, so it sits
    /// inside the band that window shows at the gun's distance; the left arm is gone; the barrel stays clear of the
    /// cockpit for every direction the aim can give it.
    /// </summary>
    public class WeaponArmTests
    {
        const string MechPath = "Assets/_Project/Prefabs/Mech.prefab";
        GameObject _mech;
        Transform _torso;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MechPath);
            _mech = Object.Instantiate(prefab, new Vector3(0f, 5000f, 0f), Quaternion.identity);
            _torso = Find("Torso");
        }

        [TearDown]
        public void TearDown()
        {
            if (_mech != null) Object.DestroyImmediate(_mech);
        }

        Transform Find(string name) => _mech.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        Transform Eye => _mech.GetComponentsInChildren<Transform>(true).First(t => t.name == "EyePoint" && t.GetComponentInParent<MechPower>() != null);

        /// <summary>
        /// The height band (eye space) the right side window shows at eye-space x: its glass's sill and head, seen
        /// from the eye, carried out to x.
        /// </summary>
        public static (float yMin, float yMax) WindowBand(Transform eye, Renderer glass, float x)
        {
            Bounds b = glass.bounds;
            var corners = new List<Vector3>();
            for (int i = 0; i < 8; i++)
                corners.Add(eye.InverseTransformPoint(new Vector3(i % 2 == 0 ? b.min.x : b.max.x, (i / 2) % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z)));
            float side = corners.Max(c => c.x);
            float scale = x / side;
            return (corners.Min(c => c.y) * scale, corners.Max(c => c.y) * scale);
        }

        Renderer Glass => _mech.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "Glass" && r.transform.parent.name == "Shell");

        [Test]
        public void Gun_InsideTheRightSideWindow()
        {
            // Owner, 2026-12-11: with the shutters open you see the gun out of the right side window; it sat with only
            // its top edge above the sill.
            Transform eye = Eye;
            Bounds gun = Find("ArmCannon_R").GetComponent<Renderer>().bounds;
            var y = new List<float>();
            float inner = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = eye.InverseTransformPoint(new Vector3(i % 2 == 0 ? gun.min.x : gun.max.x, (i / 2) % 2 == 0 ? gun.min.y : gun.max.y, i / 4 == 0 ? gun.min.z : gun.max.z));
                y.Add(c.y);
                inner = Mathf.Min(inner, c.x);
            }

            var band = WindowBand(eye, Glass, inner);   // the window's band is narrowest at the gun's near face
            Assert.Greater(y.Min(), band.yMin + 0.02f, $"the gun's bottom above the sill's line (band {band.yMin:F2}..{band.yMax:F2} at x {inner:F2})");
            Assert.Less(y.Max(), band.yMax - 0.02f, "its top below the window's head");
        }

        [Test]
        public void LeftArm_Gone()
        {
            // Owner, 2026-12-11: the left arm doesn't have to exist (it did nothing; seen only as a grey box).
            Assert.IsNull(_torso.Find("Arm_L"), "no left arm");
            Assert.IsNotNull(_torso.Find("Shoulder_L"), "the left shoulder stays (seen through the left window)");
        }

        [Test]
        public void Barrel_ClearOfTheCockpit_EveryAim()
        {
            // Ported from Plan 2 Task 7's sweep (ledger/builders/P2T7_BarrelClearance.cs): every arm direction the
            // aim gives (window yaw -20..20, pitch -10..20, range 15..150 m with the toe-in), the barrel's box against
            // every cockpit part's box, 2 cm apart. (The greybox shoulder is the gun's mount in Task 2, not checked here.)
            Transform cockpit = Find("Cockpit"), pivot = Find("ArmPivot_R"), barrel = Find("ArmCannon_R");
            Matrix4x4 w2t = _torso.worldToLocalMatrix;
            var parts = cockpit.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null)
                .Select(f => (f.name, box: Obb(f.sharedMesh.bounds, w2t * f.transform.localToWorldMatrix))).ToList();
            Vector3 eye = _torso.InverseTransformPoint(Eye.position);
            Vector3 piv = _torso.InverseTransformPoint(pivot.position);
            Matrix4x4 barrelInPivot = pivot.worldToLocalMatrix * barrel.localToWorldMatrix;
            Bounds mesh = barrel.GetComponent<MeshFilter>().sharedMesh.bounds;
            var hits = new List<string>();
            for (int yaw = -20; yaw <= 20; yaw += 2)
            for (int pitch = -10; pitch <= 20; pitch += 2)
            foreach (float r in new[] { 15f, 50f, 150f })
            {
                Vector3 dir = Convergence.ArmDirection(piv, Convergence.AimPoint(eye, new Vector2(yaw, pitch), r));
                var b = Obb(mesh, Matrix4x4.TRS(piv, Quaternion.LookRotation(dir, Vector3.up), Vector3.one) * barrelInPivot);
                foreach (var p in parts)
                    if (Overlap(b, p.box, 0.02f) && hits.Count < 6) hits.Add($"{p.name} at yaw {yaw} pitch {pitch} r {r}");
            }

            CollectionAssert.IsEmpty(hits, "the barrel clear of the cockpit");
        }

        static (Vector3 c, Vector3[] a, Vector3 h) Obb(Bounds mb, Matrix4x4 m)
        {
            Vector3 ax = m.MultiplyVector(new Vector3(mb.extents.x, 0, 0)), ay = m.MultiplyVector(new Vector3(0, mb.extents.y, 0)), az = m.MultiplyVector(new Vector3(0, 0, mb.extents.z));
            return (m.MultiplyPoint3x4(mb.center), new[] { ax.normalized, ay.normalized, az.normalized }, new Vector3(ax.magnitude, ay.magnitude, az.magnitude));
        }

        static bool Overlap((Vector3 c, Vector3[] a, Vector3 h) A, (Vector3 c, Vector3[] a, Vector3 h) B, float pad)
        {
            var axes = new List<Vector3>(15);
            axes.AddRange(A.a);
            axes.AddRange(B.a);
            foreach (var u in A.a)
            foreach (var v in B.a)
            {
                var x = Vector3.Cross(u, v);
                if (x.sqrMagnitude > 1e-8f) axes.Add(x.normalized);
            }

            Vector3 d = B.c - A.c;
            foreach (var L in axes)
            {
                float ra = A.h.x * Mathf.Abs(Vector3.Dot(A.a[0], L)) + A.h.y * Mathf.Abs(Vector3.Dot(A.a[1], L)) + A.h.z * Mathf.Abs(Vector3.Dot(A.a[2], L));
                float rb = B.h.x * Mathf.Abs(Vector3.Dot(B.a[0], L)) + B.h.y * Mathf.Abs(Vector3.Dot(B.a[1], L)) + B.h.z * Mathf.Abs(Vector3.Dot(B.a[2], L));
                if (Mathf.Abs(Vector3.Dot(d, L)) > ra + rb + pad) return false;
            }

            return true;
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
    /// cockpit for every direction the aim can give it. Task 2: the gun is a receiver, a rangefinder and a barrel group on a
    /// yoke that turns on a pedestal on the right shoulder; only the barrel group recoils; cases leave by the receiver's
    /// underside; the gun, mount and shoulders come to at most 8,000 triangles, every piece mounted on another.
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
            var cannon = _mech != null ? _mech.GetComponentInChildren<Cannon>(true) : null;
            if (cannon != null)
            {
                // Pools made outside the prefab (OnDestroy does not run in edit mode), as CannonFireTests does.
                if (typeof(Cannon).GetField("_shells", F).GetValue(cannon) is Shell[] shells)
                    foreach (var s in shells) if (s != null) Object.DestroyImmediate(s.gameObject);
                if (typeof(Cannon).GetField("_casings", F).GetValue(cannon) is Rigidbody[] casings)
                    foreach (var c in casings) if (c != null) Object.DestroyImmediate(c.gameObject);
            }

            if (_mech != null) Object.DestroyImmediate(_mech);
        }

        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        // The gun's pieces that move with the arm (the lens rides on the rangefinder, inside its box).
        static readonly string[] GunPieces = { "Receiver", "Rangefinder", "BarrelGroup" };

        Bounds GunBounds()
        {
            Transform gun = Find("Gun");
            Assert.IsNotNull(gun, "ArmPivot_R/Gun");
            var rs = gun.GetComponentsInChildren<MeshRenderer>(true);
            Assert.IsNotEmpty(rs, "the gun's renderers");
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        Transform Find(string name) => _mech.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        // By path: the cab fan has a Yoke too, and other parts a Lens.
        Transform Yoke => _torso.Find("Shoulder_R/Pedestal/Yoke");
        Transform GunPiece(string path) => Find("ArmPivot_R").Find("Gun/" + path);

        Transform Piece(string name) => name switch
        {
            "Pedestal" => _torso.Find("Shoulder_R/Pedestal"),
            "Yoke" => Yoke,
            "Lens" => GunPiece("Rangefinder/Lens"),
            "Shoulder_R" or "Shoulder_L" => _torso.Find(name),
            _ => GunPiece(name),
        };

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
            Bounds gun = GunBounds();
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
            // aim gives (window yaw -20..20, pitch -10..20, range 15..150 m with the toe-in), each gun piece's box
            // against every cockpit part's box, 2 cm apart. Task 2: also against both shoulders and the pedestal, and
            // the yoke (which turns with the yaw only) against the shoulders. Where two boxes meet, the moving piece's
            // own vertices are tested against the fixed box: the boxes alone are too coarse (the shoulder's hanger
            // stretches its box forward, the trunnion pins and the throat widen the receiver's).
            Transform cockpit = Find("Cockpit"), pivot = Find("ArmPivot_R"), yoke = Yoke;
            Assert.IsNotNull(yoke, "the yoke");
            Matrix4x4 w2t = _torso.worldToLocalMatrix;
            var fixedParts = cockpit.GetComponentsInChildren<MeshFilter>(true)
                .Concat(new[] { "Shoulder_R", "Shoulder_L", "Pedestal" }.Select(n => Piece(n).GetComponent<MeshFilter>()))
                .Where(f => f.sharedMesh != null)
                .Select(f => (f.name, box: Obb(f.sharedMesh.bounds, w2t * f.transform.localToWorldMatrix))).ToList();
            var shoulders = fixedParts.Where(p => p.name.StartsWith("Shoulder")).ToList();
            Vector3 eye = _torso.InverseTransformPoint(Eye.position);
            Vector3 piv = _torso.InverseTransformPoint(pivot.position);
            var pieces = GunPieces.Select(GunPiece)
                .Select(t => (t.name, mesh: t.GetComponent<MeshFilter>().sharedMesh.bounds, verts: t.GetComponent<MeshFilter>().sharedMesh.vertices, inPivot: pivot.worldToLocalMatrix * t.localToWorldMatrix)).ToList();
            Vector3 yokeAt = _torso.InverseTransformPoint(yoke.position);
            Mesh yokeMesh = yoke.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] yokeVerts = yokeMesh.vertices;
            var hits = new List<string>();
            for (int yaw = -20; yaw <= 20; yaw += 2)
            for (int pitch = -10; pitch <= 20; pitch += 2)
            foreach (float r in new[] { 15f, 50f, 150f })
            {
                Vector3 dir = Convergence.ArmDirection(piv, Convergence.AimPoint(eye, new Vector2(yaw, pitch), r));
                Matrix4x4 arm = Matrix4x4.TRS(piv, Quaternion.LookRotation(dir, Vector3.up), Vector3.one);
                foreach (var g in pieces)
                {
                    Matrix4x4 m = arm * g.inPivot;
                    var b = Obb(g.mesh, m);
                    foreach (var p in fixedParts)
                        if (Overlap(b, p.box, 0.02f) && Inside(g.verts, m, p.box, 0.02f) && hits.Count < 6) hits.Add($"{g.name} into {p.name} at yaw {yaw} pitch {pitch} r {r}");
                }

                Vector3 flat = Vector3.ProjectOnPlane(dir, Vector3.up);
                Matrix4x4 ym = Matrix4x4.TRS(yokeAt, Quaternion.LookRotation(flat, Vector3.up), Vector3.one);
                var y = Obb(yokeMesh.bounds, ym);
                foreach (var p in shoulders)
                    if (Overlap(y, p.box, 0.02f) && Inside(yokeVerts, ym, p.box, 0.02f) && hits.Count < 6) hits.Add($"Yoke into {p.name} at yaw {yaw} pitch {pitch} r {r}");
            }

            CollectionAssert.IsEmpty(hits, "the gun and its yoke clear of the cockpit, the shoulders and the pedestal");
        }

        [Test]
        public void Gun_NestedOnItsMount()
        {
            // Plan Task 2 Produces: Torso/Shoulder_R/Pedestal/Yoke; ArmPivot_R/Gun/{Receiver, Rangefinder/Lens,
            // BarrelGroup, FeedMouth}; the cannon recoils the barrel group; the grey cube is gone.
            Transform pivot = Find("ArmPivot_R");
            Assert.IsNotNull(_torso.Find("Shoulder_R/Pedestal/Yoke"), "Shoulder_R/Pedestal/Yoke");
            foreach (var path in new[] { "Gun/Receiver", "Gun/Rangefinder/Lens", "Gun/BarrelGroup", "Gun/FeedMouth" })
                Assert.IsNotNull(pivot.Find(path), "ArmPivot_R/" + path);
            Assert.IsNull(pivot.Find("ArmCannon_R"), "the grey cube removed");
            var cannon = pivot.GetComponent<Cannon>();
            Assert.AreSame(pivot.Find("Gun/BarrelGroup"), new SerializedObject(cannon).FindProperty("barrel").objectReferenceValue, "Cannon.barrel");
            Assert.IsNotNull(_mech.GetComponentInChildren<ArmYoke>(true), "an ArmYoke turns the yoke");
        }

        [Test]
        public void Yoke_FollowsYawOnly()
        {
            // Design 2: the yoke turns on the ring with the arm's yaw; the gun pitches between its trunnions.
            _mech.transform.rotation = Quaternion.Euler(0f, 37f, 0f);   // not the world's axes
            var follow = _mech.GetComponentInChildren<ArmYoke>(true);
            Assert.IsNotNull(follow, "ArmYoke");
            Transform pivot = Find("ArmPivot_R"), yoke = Yoke;
            pivot.rotation = _torso.rotation * Quaternion.Euler(-15f, 20f, 0f);   // 15 up, 20 right
            follow.Follow();
            Vector3 up = _torso.up;
            float yawError = Vector3.Angle(Vector3.ProjectOnPlane(pivot.forward, up), Vector3.ProjectOnPlane(yoke.forward, up));
            Assert.Less(yawError, 0.5f, "the yoke's heading is the arm's");
            Assert.Less(Mathf.Abs(Vector3.Dot(yoke.forward, up)), 0.01f, "the yoke doesn't pitch");
            Assert.Less(Vector3.Angle(yoke.up, up), 0.5f, "nor roll");
        }

        [Test]
        public void Recoil_MovesTheBarrelGroupOnly()
        {
            // Design 3: the barrel group slides back into the receiver on a shot; the receiver stays put.
            var cannon = _mech.GetComponentInChildren<Cannon>(true);
            var so = new SerializedObject(cannon);
            var masterArm = (GuardedToggle)so.FindProperty("armSwitch").objectReferenceValue;
            masterArm.Init();
            cannon.Fire.Refill(24);
            var power = _mech.GetComponent<MechPower>();
            power.Init();
            _mech.GetComponentInChildren<CockpitStartup>(true).PowerUp();
            masterArm.Cover.Set(true);
            masterArm.Toggle.Set(true);
            Transform barrel = GunPiece("BarrelGroup"), receiver = GunPiece("Receiver");
            Assert.IsNotNull(barrel, "BarrelGroup");
            float z0 = barrel.localPosition.z;
            Vector3 r0 = receiver.position;
            Assert.AreEqual(FireOutcome.Fired, cannon.PullTrigger());
            cannon.Tick(1e-4f);   // Tick(0) is skipped; a tenth of a millisecond into the 0.3 s recovery
            Assert.AreEqual(z0 - so.FindProperty("recoilDistance").floatValue, barrel.localPosition.z, 2e-3f, "the barrel group back by the recoil");
            Assert.Less((receiver.position - r0).magnitude, 1e-5f, "the receiver put");
        }

        [Test]
        public void Cases_FromTheReceiversUnderside()
        {
            // Design 3: an ejection port on the receiver's underside; casingPort (the breech's space) moves there.
            var cannon = _mech.GetComponentInChildren<Cannon>(true);
            var so = new SerializedObject(cannon);
            Transform breech = (Transform)so.FindProperty("breech").objectReferenceValue, receiver = GunPiece("Receiver");
            Assert.IsNotNull(receiver, "Receiver");
            Vector3 port = receiver.InverseTransformPoint(breech.TransformPoint(so.FindProperty("casingPort").vector3Value));
            Bounds b = receiver.GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.IsTrue(port.x > b.min.x && port.x < b.max.x && port.z > b.min.z && port.z < b.max.z, $"the port {port:F3} over the receiver's footprint {b.min:F3}..{b.max:F3}");
            Assert.Less(port.y, b.center.y, "below its centre");
        }

        [Test]
        public void GunMountShoulders_WithinBudget()
        {
            // Plan Global Constraints: the gun, mount and shoulders together come to about 8,000 triangles.
            var roots = new[] { Find("Gun"), Find("Shoulder_R"), Find("Shoulder_L") };
            Assert.IsTrue(roots.All(t => t != null), "Gun and both shoulders");
            int tris = roots.SelectMany(t => t.GetComponentsInChildren<MeshFilter>(true)).Where(f => f.sharedMesh != null)
                .Sum(f => (int)Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(i => (long)f.sharedMesh.GetIndexCount(i)) / 3);
            Assert.LessOrEqual(tris, 8000, "triangles over the gun, pedestal, yoke and shoulders");
            Assert.Greater(tris, 1000, "finished art, not boxes");
        }

        [Test]
        public void Every_PartOnSomething()
        {
            // Owner (mounting must make sense): each piece touches what it is fixed to, within 2 mm, at rest.
            var mounts = new[] { ("Pedestal", "Shoulder_R"), ("Yoke", "Pedestal"), ("Receiver", "Yoke"), ("Rangefinder", "Receiver"), ("Lens", "Rangefinder"), ("BarrelGroup", "Receiver") };
            foreach (var (part, on) in mounts)
            {
                Transform a = Piece(part), b = Piece(on);
                Assert.IsNotNull(a, part);
                Assert.IsNotNull(b, on);
                Bounds ab = a.GetComponent<Renderer>().bounds, bb = b.GetComponent<Renderer>().bounds;
                ab.Expand(0.004f);
                Assert.IsTrue(ab.Intersects(bb), $"{part} touches {on}");
            }
        }

        // Any vertex (through m) within pad of the box.
        static bool Inside(Vector3[] verts, Matrix4x4 m, (Vector3 c, Vector3[] a, Vector3 h) box, float pad)
        {
            foreach (var v in verts)
            {
                Vector3 d = m.MultiplyPoint3x4(v) - box.c;
                if (Mathf.Abs(Vector3.Dot(d, box.a[0])) <= box.h.x + pad && Mathf.Abs(Vector3.Dot(d, box.a[1])) <= box.h.y + pad && Mathf.Abs(Vector3.Dot(d, box.a[2])) <= box.h.z + pad)
                    return true;
            }

            return false;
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

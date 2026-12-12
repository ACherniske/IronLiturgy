using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Task 11: the arm cannon in the Mech prefab is wired (aim, Master Arm, bore, shell, feedback)
    /// and the shell prefab is a bare tracer (no collider, no Rigidbody). Firing itself is checked
    /// in Play (builders/P2T11_Play.cs) and on the headset.
    /// </summary>
    public class CannonPrefabTests
    {
        const string MechPath = "Assets/_Project/Prefabs/Mech.prefab";
        const string ShellPath = "Assets/_Project/Prefabs/Shell.prefab";

        GameObject _mech;
        Cannon _cannon;
        SerializedObject _so;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MechPath);
            _mech = Object.Instantiate(prefab, new Vector3(0f, 5000f, 0f), Quaternion.identity);
            _cannon = _mech.GetComponentInChildren<Cannon>(true);
            _so = _cannon != null ? new SerializedObject(_cannon) : null;
        }

        [TearDown]
        public void TearDown()
        {
            if (_mech != null) Object.DestroyImmediate(_mech);
        }

        T Ref<T>(string field) where T : Object
        {
            Assert.IsNotNull(_cannon, "a Cannon in the Mech prefab");
            return (T)_so.FindProperty(field).objectReferenceValue;
        }

        [Test]
        public void Cannon_IsWired()
        {
            Assert.AreSame(_mech.GetComponentInChildren<AimController>(true), Ref<AimController>("aim"));
            Assert.AreSame(_mech.transform.Find("Body/Hips/Torso/Cockpit/Cockpit_New/Panels/Panel_Armament/MASTER_ARM").GetComponent<GuardedToggle>(),
                Ref<GuardedToggle>("armSwitch"), "ARMAMENT's MASTER ARM (cockpit move Task 8)");
            Assert.IsNotNull(Ref<MechHaptics>("haptics"), "haptics");
            Assert.IsNotNull(Ref<ParticleSystem>("flash"), "muzzle flash");
            Assert.IsNotNull(Ref<ParticleSystem>("impact"), "impact puff");
            var feed = _mech.GetComponentInChildren<FeedMechanism>(true);
            Assert.IsNotNull(feed, "a feed mechanism in the mech (Plan 3: the gun feeds from the chain)");
            Assert.AreSame(feed, Ref<FeedMechanism>("feed"));
            Assert.AreEqual(0.8f, _so.FindProperty("cycleSeconds").floatValue, 1e-6f);
            Assert.AreEqual(200f, _so.FindProperty("shellSpeed").floatValue, 1e-6f);
        }

        [Test]
        public void Bore_RunsFromTheBreechOutThroughTheMuzzle()
        {
            var muzzle = Ref<Transform>("muzzle");
            var breech = Ref<Transform>("breech");
            var barrel = Ref<Transform>("barrel");
            Assert.IsNotNull(muzzle, "muzzle");
            Assert.IsNotNull(breech, "breech");
            Assert.IsNotNull(barrel, "barrel");
            Assert.AreEqual("Muzzle", muzzle.name);
            Assert.AreEqual("ArmPivot_R", breech.name);

            // A shell starts at the breech and flies along the muzzle's forward, so its first step
            // covers the barrel: a muzzle pushed through a wall hits the wall (review note, Task 2).
            Vector3 bore = muzzle.position - breech.position;
            Assert.Greater(bore.magnitude, 1f);
            Assert.Less(Vector3.Angle(bore, muzzle.forward), 0.01f, "the muzzle is on the breech's bore line");
            Assert.IsTrue(barrel.IsChildOf(breech), "the barrel turns with the arm");
            Assert.IsFalse(muzzle.IsChildOf(barrel), "the muzzle does not kick back with the barrel mesh");
        }

        [Test]
        public void Boom_IsA3DSourceAtTheMuzzle()
        {
            var boom = Ref<AudioSource>("boom");
            Assert.IsNotNull(boom, "boom");
            Assert.AreEqual(1f, boom.spatialBlend, "3D");
            Assert.IsFalse(boom.playOnAwake);
            Assert.AreSame(Ref<Transform>("muzzle"), boom.transform);
        }

        [Test]
        public void ShellPrefab_IsABareTracer()
        {
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>(ShellPath);
            Assert.IsNotNull(shell, ShellPath);
            Assert.AreSame(shell.GetComponent<Shell>(), Ref<Shell>("shellPrefab"));
            Assert.IsEmpty(shell.GetComponentsInChildren<Collider>(true), "no collider");
            Assert.IsEmpty(shell.GetComponentsInChildren<Rigidbody>(true), "no Rigidbody");
            Assert.IsNotNull(shell.GetComponent<TrailRenderer>(), "tracer");
        }

        [Test]
        public void AimHud_ShowsTheAmmo()
        {
            var hud = _mech.GetComponentInChildren<AimHud>(true);
            var so = new SerializedObject(hud);
            Assert.AreSame(_cannon, so.FindProperty("cannon").objectReferenceValue, "a Cannon in the Mech prefab, wired to the HUD");
            var ammo = so.FindProperty("ammoText")?.objectReferenceValue as Component;   // a TMP_Text (no TMPro reference here)
            Assert.IsNotNull(ammo, "ammo box");
            Assert.AreEqual("AMMO 24", new SerializedObject(ammo).FindProperty("m_text").stringValue);
            Assert.AreNotSame(ammo, so.FindProperty("armText").objectReferenceValue);
        }
    }
}

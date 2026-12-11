using System.Linq;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The cockpit fan (deferred clean-up, owner 2026-12-09: "a mounted round fan, like a bus driver's", spun by
    /// FAN; owner 2026-12-11: hung from the top like a bus's): under the overhead over the windscreen's right corner
    /// (the FAN switch's side), aimed at the pilot, on the cockpit's electrics; FAN OFF / LO / HI.
    /// </summary>
    public class CockpitFanTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";
        const float Dt = 1f / 72f;
        Scene _scene;
        bool _opened;
        Transform _rig;
        CockpitFan _fan;
        ThreeWaySwitch _switch;
        CockpitStartup _startup;

        [SetUp]
        public void SetUp()
        {
            _scene = SceneManager.GetSceneByPath(ScenePath);
            _opened = !_scene.isLoaded;
            if (_opened) _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            GameObject fitting = _scene.GetRootGameObjects().First(g => g.name == "Fitting");
            _rig = Object.Instantiate(fitting).transform;
            _fan = _rig.GetComponentInChildren<CockpitFan>(true);
            Assert.IsNotNull(_fan, "a cockpit fan");
            _switch = _rig.Find("Panels/Panel_Environment/FAN").GetComponent<ThreeWaySwitch>();
            _startup = _rig.GetComponentInChildren<CockpitStartup>(true);
        }

        [TearDown]
        public void TearDown()
        {
            if (_rig != null) Object.DestroyImmediate(_rig.gameObject);
            if (_opened) EditorSceneManager.CloseScene(_scene, true);
        }

        Transform Blades => (Transform)new SerializedObject(_fan).FindProperty("blades").objectReferenceValue;

        void Run(float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) _fan.Tick(Dt);
        }

        void SetFan(string printed)
        {
            ThreeWay off = (ThreeWay)new SerializedObject(_switch).FindProperty("start").intValue;   // FAN starts at OFF
            ThreeWay hi = off == ThreeWay.Down ? ThreeWay.Up : ThreeWay.Down;
            _switch.Set(printed == "OFF" ? off : printed == "HI" ? hi : ThreeWay.Centre, false);
        }

        [Test]
        public void Wired_ToFanAndTheCockpitsPower()
        {
            var so = new SerializedObject(_fan);
            Assert.AreSame(_switch, so.FindProperty("fanSwitch").objectReferenceValue, "FAN runs it");
            Assert.AreSame(_startup, so.FindProperty("startup").objectReferenceValue, "on the cockpit's electrics");
            Assert.IsNotNull(Blades, "its blades");
        }

        [Test]
        public void Dead_NothingTurns_PoweredFanLoThenHi()
        {
            _startup.ColdStart();
            SetFan("HI");
            Run(3f);
            Assert.AreEqual(0f, _fan.Revs, 1e-6f, "the key OFF: no power, no fan");
            _startup.PowerUp();
            SetFan("OFF");
            Run(3f);
            Assert.AreEqual(0f, _fan.Revs, 1e-6f, "FAN OFF");
            SetFan("LO");
            Run(3f);
            Assert.AreEqual(CockpitFan.LoRevs, _fan.Revs, 1e-3f, "LO");
            SetFan("HI");
            Run(3f);
            Assert.AreEqual(CockpitFan.HiRevs, _fan.Revs, 1e-3f, "HI");
            SetFan("OFF");
            _fan.Tick(Dt);
            Assert.Greater(_fan.Revs, CockpitFan.HiRevs * 0.9f, "OFF: it coasts, never stops dead");
            Run(CockpitFan.CoastSeconds + 0.2f);
            Assert.AreEqual(0f, _fan.Revs, 1e-6f, "then stops");
        }

        [Test]
        public void Blades_TurnAboutTheHub_ReadableAt72Hz()
        {
            _startup.PowerUp();
            SetFan("HI");
            Run(3f);
            Transform blades = Blades;
            Vector3 hub = blades.position;
            Quaternion was = blades.rotation;
            _fan.Tick(Dt);
            float step = Quaternion.Angle(was, blades.rotation);
            Assert.Greater(step, 5f, "turning");
            Assert.Less(step, 45f, "under 45 deg a frame: four blades never seem to stand or run backwards");
            Assert.Less(Vector3.Distance(hub, blades.position), 1e-5f, "about its hub");
            Quaternion d = blades.rotation * Quaternion.Inverse(was);
            d.ToAngleAxis(out _, out Vector3 spin);
            Vector3 eye = _rig.Find("EyePoint").position;
            Assert.Greater(Mathf.Abs(Vector3.Dot(spin.normalized, (eye - hub).normalized)), 0.97f, "its axis at the pilot");
        }

        [Test]
        public void Hung_UnderTheOverhead_OverTheRightCorner_ClearOfTheShell()
        {
            // Owner 2026-12-11: hung from the top, like a bus's.
            Transform root = _fan.transform;
            var overhead = _rig.Find("Shell/Overhead");
            var probe = overhead.gameObject.AddComponent<MeshCollider>();   // its own surface (the shell's colliders are boxes)
            probe.sharedMesh = overhead.GetComponent<MeshFilter>().sharedMesh;
            Physics.SyncTransforms();
            bool hit = probe.Raycast(new Ray(root.position - root.up * 0.01f, root.up), out RaycastHit under, 0.03f);
            Object.DestroyImmediate(probe);
            Assert.IsTrue(hit, "the overhead above its plate");
            Assert.Less(Mathf.Abs(under.distance - 0.01f), 0.001f, "the plate flush on it, bolted");
            Assert.Greater(Vector3.Dot(root.up, -under.normal), 0.999f, "square to it");
            Vector3 local = _rig.InverseTransformPoint(root.position);
            Assert.Greater(local.x, 0.25f, "over the right corner (FAN's side)");
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                Vector3 min = _rig.InverseTransformPoint(r.bounds.min), max = _rig.InverseTransformPoint(r.bounds.max);
                Assert.Less(Mathf.Max(min.x, max.x), 0.475f, r.name + " clear of the right wall");
                Assert.Less(Mathf.Max(min.z, max.z), 0.665f, r.name + " clear of the glass");
                foreach (var v in r.GetComponent<MeshFilter>().sharedMesh.vertices)
                {
                    float above = Vector3.Dot(r.transform.TransformPoint(v) - root.position, root.up);
                    if (above > 0.0005f) Assert.Fail(r.name + " above its plate's face by " + above.ToString("F4"));
                }

                Assert.Greater(Mathf.Min(min.y, max.y), 3.05f, r.name + " well up, over the window's top");
            }

            Assert.IsNull(root.GetComponentInChildren<Collider>(), "nothing for a hand or the gaze to catch");
        }

        [Test]
        public void Guard_PaintedBlack_NoChippedSteel()
        {
            // Owner 2026-12-11: the guard black like the bus fan's; its thin wires baked as all edge, so all bare steel.
            Transform guard = _fan.transform.Find("Base/Yoke/Head/Guard");
            Assert.IsNotNull(guard, "the guard its own piece on the head (tilts with it, doesn't spin)");
            var r = guard.GetComponent<Renderer>();
            Color c = r.sharedMaterial.GetColor("_BaseColor");
            Assert.Less(c.maxColorComponent, 0.15f, r.sharedMaterial.name + ": black (Kit_Paint's grey read silver against the window)");
            Assert.Less(r.sharedMaterial.GetFloat("_Metallic"), 0.05f, "a matte black finish, no sheen to catch the window");
            var atlas = new Texture2D(2, 2);
            atlas.LoadImage(System.IO.File.ReadAllBytes("Assets/_Project/Textures/ControlKit/KitMasks.png"));
            float most = 0f;
            foreach (var uv in guard.GetComponent<MeshFilter>().sharedMesh.uv)
                most = Mathf.Max(most, atlas.GetPixelBilinear(uv.x, uv.y).r);
            Object.DestroyImmediate(atlas);
            Assert.Less(most, 0.05f, "no edge wear on it: black all over");
        }
    }
}

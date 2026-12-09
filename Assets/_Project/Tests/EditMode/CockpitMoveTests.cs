using System.Collections.Generic;
using System.Linq;
using IronLiturgy.Mech;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronLiturgy.Tests
{
    // Cockpit-into-the-mech plan (2026-12-09): the old cockpit's remaining parts, fitted into Cockpit_Fitting.unity
    // before the new cockpit moves into the mech.
    public class CockpitMoveTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";
        Scene _scene;
        bool _opened, _listed;
        Transform _fitting;
        readonly List<Component> _added = new List<Component>();

        [SetUp]
        public void SetUp()
        {
            _scene = SceneManager.GetSceneByPath(ScenePath);
            _listed = _scene.IsValid();
            _opened = !_scene.isLoaded;
            if (_opened) _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            _fitting = _scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Fitting")?.transform;
            Assert.IsNotNull(_fitting, "a root Fitting");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var c in _added) if (c != null) Object.DestroyImmediate(c);
            _added.Clear();
            if (_opened && _scene.IsValid()) EditorSceneManager.CloseScene(_scene, !_listed);
        }

        void Collide(string under, params string[] skip)
        {
            foreach (var mf in _fitting.Find(under).GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || skip.Contains(mf.name) || mf.GetComponent<TMP_Text>() != null || mf.GetComponent<Collider>() != null) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                _added.Add(mc);
            }
        }

        [Test]
        public void Views_InTheFitting_OnTheEyeLine()
        {
            // Task 1: the HUD under the aim glass, low in the front window; the aim panel right of the glass, as in the mech.
            Transform views = _fitting.Find("Views");
            Assert.IsNotNull(views, "Fitting/Views");
            Assert.IsNotNull(views.Find("Hud")?.GetComponent<CockpitHud>(), "Views/Hud with its CockpitHud");
            Assert.IsNotNull(views.Find("AimPanel")?.GetComponent<AimHud>(), "Views/AimPanel with its AimHud");
            Transform glass = views.Find("AimGlass");
            Assert.IsNotNull(glass, "Views/AimGlass");
            Vector3 eye = _fitting.Find("EyePoint").position;
            Assert.Less(Vector3.Distance(glass.position, eye + new Vector3(0f, 0f, 0.87f)), 0.01f, "the aim glass 0.87 m ahead of the eye");

            Collide("Shell", "Glass", "Wiper");
            Collide("Panels");
            Physics.SyncTransforms();
            Vector3 d = glass.position - eye;
            Assert.IsFalse(Physics.Raycast(eye, d.normalized, out RaycastHit hit, d.magnitude - 0.005f),
                "the eye sees the aim glass's centre" + (hit.collider ? ", not " + hit.collider.name : ""));

            foreach (string n in new[] { "Hud", "AimPanel" })
                foreach (var r in views.Find(n).GetComponentsInChildren<Renderer>(true))
                {
                    if (r is MeshRenderer && r.GetComponent<TMP_Text>() != null) continue;
                    Assert.Greater(r.bounds.min.y, 2.95f, $"{n}/{r.name} stands above the dash top");
                    Assert.LessOrEqual(r.bounds.max.z, 0.62f, $"{n}/{r.name} inside the front wall");
                }
        }
    }
}

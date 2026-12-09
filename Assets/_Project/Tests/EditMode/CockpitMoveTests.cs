using System.Collections.Generic;
using System.Linq;
using IronLiturgy.Core;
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
            Assert.IsNotNull(views.Find("Projection/Hud")?.GetComponent<CockpitHud>(), "Views/Hud with its CockpitHud");
            Assert.IsNotNull(views.Find("Projection/AimPanel")?.GetComponent<AimHud>(), "Views/AimPanel with its AimHud");
            Transform glass = views.Find("Projection/AimGlass");
            Assert.IsNotNull(glass, "Views/AimGlass");
            Vector3 eye = _fitting.Find("EyePoint").position;
            // Task 1b: projected out like a jet HUD: straight ahead of the eye, far out (it was 0.87 m on the glass).
            Vector3 d = glass.position - eye;
            Assert.Less(Vector3.Angle(d, Vector3.forward), 0.1f, "the aim glass straight ahead of the eye");
            Assert.Greater(d.magnitude, 30f, "projected out: 30 m or more ahead");

            Collide("Shell", "Glass", "Wiper");
            Collide("Panels");
            Physics.SyncTransforms();
            Assert.IsFalse(Physics.Raycast(eye, d.normalized, out RaycastHit hit, 2.5f),
                "the eye sees the aim glass's centre" + (hit.collider ? ", not " + hit.collider.name : ""));

        }
    
        WindscreenHud Hud()
        {
            var h = _fitting.Find("Views")?.GetComponentInChildren<WindscreenHud>(true);
            Assert.IsNotNull(h, "a WindscreenHud under Fitting/Views");
            return h;
        }

        [Test]
        public void Hud_NoBackings_TextInTheWindow_MiddleClear()
        {
            // Task 1b (Zone 13): painted on the windscreen; no panels; text inside the front window, the middle clear.
            Transform views = _fitting.Find("Views");
            Hud();
            Vector3 eye = _fitting.Find("EyePoint").position;
            foreach (var r in views.GetComponentsInChildren<Renderer>(true))
            {
                bool text = r.GetComponent<TMP_Text>() != null;
                string shader = r.sharedMaterial != null ? r.sharedMaterial.shader.name : "";
                Assert.IsTrue(text || shader == "IronLiturgy/HudMark" || shader == "IronLiturgy/HudMask",
                    $"{r.name}: only text, marks and the window's mask, no panels");
                if (shader == "IronLiturgy/HudMask") continue;
                Assert.Greater(Vector3.Distance(r.bounds.center, eye), 30f, $"{r.name} projected out, 30 m or more");
                if (!text) continue;
                var t = r.GetComponent<TMP_Text>();
                Assert.AreEqual("VT323 SDF", t.font.name, $"{r.name} in the terminal font");
                t.ForceMeshUpdate();
                Bounds b = r.bounds;
                if (b.size == Vector3.zero) continue;   // empty right now
                // Seen from the eye, as if on the window's plane 0.87 m ahead.
                float k = 0.87f / (b.center.z - eye.z);
                Vector3 lo = eye + (b.min - eye) * k, hi = eye + (b.max - eye) * k;
                Assert.GreaterOrEqual(lo.y, 2.96f, $"{r.name} above the sill");
                Assert.LessOrEqual(hi.y, 3.29f, $"{r.name} under the window's top");
                Assert.LessOrEqual(Mathf.Max(Mathf.Abs(lo.x), Mathf.Abs(hi.x)), 0.41f, $"{r.name} inside the window's sides");
                // the middle clear: no text within 4 deg of straight ahead (the window reaches only 6.6 deg above the eye)
                Vector3 nearest = new Vector3(Mathf.Clamp(0f, lo.x, hi.x), Mathf.Clamp(eye.y, lo.y, hi.y), lo.z) - eye;
                Assert.Greater(Vector3.Angle(nearest, Vector3.forward), 4f, $"{r.name} clear of the middle");
            }
        }

        [Test]
        public void Hud_FollowsAvionicsBrightnessAndColour()
        {
            var hud = Hud();
            var panels = _fitting.Find("Panels");
            var avionics = panels.Find("Panel_Avionics/AVIONICS").GetComponent<PokeSwitch>();
            var colour = panels.Find("Panel_Avionics/HUD_COLOR").GetComponent<PokeSwitch>();
            var brt = panels.Find("Panel_Avionics/HUD_BRT").GetComponent<RotaryKnob>();
            bool wasOn = avionics.IsOn, wasAmber = colour.IsOn;
            try
            {
                avionics.Set(false);
                hud.Refresh(10f);
                Assert.IsFalse(hud.Shown, "AVIONICS off: blank");
                avionics.Set(true);
                hud.Refresh(10f);
                Assert.IsTrue(hud.Shown, "AVIONICS on: shown");
                colour.Set(true);
                hud.Refresh(20f);
                Color amber = hud.Colour;
                colour.Set(false);
                hud.Refresh(20f);
                Assert.Greater(amber.r - amber.g, hud.Colour.r - hud.Colour.g, "HUD COLOR: AMB redder than GRN");
                Assert.AreEqual(HudFace.Brightness(brt.Index, brt.Positions), hud.Colour.g / HudFace.Phosphor(false, 1f).g, 1e-3f,
                    "HUD BRT sets the brightness");
            }
            finally
            {
                avionics.Set(wasOn);
                colour.Set(wasAmber);
            }
        }
    }
}

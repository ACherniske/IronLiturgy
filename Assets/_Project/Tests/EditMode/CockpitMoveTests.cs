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

        // The shell's keep-out boxes (Task 3) stop hands, not sight: sight lines pass them.
        static bool Seen(Collider c) => c.transform.parent == null || c.transform.parent.name != "ShellColliders";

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
            var hit = Physics.RaycastAll(eye, d.normalized, 2.5f).Where(h => Seen(h.collider)).OrderBy(h => h.distance).FirstOrDefault();
            Assert.IsNull(hit.collider, "the eye sees the aim glass's centre" + (hit.collider ? ", not " + hit.collider.name : ""));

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

        // Cockpit move plan Task 2 (design 10): the ammo rack and feed at the right shoulder, finished art.
        static readonly Vector3 Shoulder = new Vector3(0.20f, 2.95f, -0.25f);   // the eye (0, 3.20, -0.25) + (0.20, -0.25, 0)
        const float Wall = 0.48f, ChairEdge = 0.28f;
        static string P(Vector3 v) => v.ToString("F3");

        Transform Ammo(string path)
        {
            var t = _fitting.Find("Ammo/" + path);
            Assert.IsNotNull(t, "Fitting/Ammo/" + path);
            return t;
        }

        [Test]
        public void Ammo_AtTheRightShoulder()
        {
            var mount = Ammo("Feed/BoxMount");
            var box = mount.GetComponent<BoxCollider>();
            Vector3 centre = box != null ? mount.TransformPoint(box.center) : mount.position;
            Assert.Less(Vector3.Distance(centre, Shoulder), 0.30f, "the cradle within 0.30 m of the right shoulder: " + P(centre));
            // Design 10a: a roof chute where the rack stood; Slot_0 is its mouth and the slots run up it.
            var slots = Enumerable.Range(0, 4).Select(i => Ammo("AmmoRack/Slot_" + i)).ToArray();
            Assert.Less(Vector3.Distance(slots[0].position, Shoulder), 0.45f, "the chute's mouth within 0.45 m of the shoulder: " + P(slots[0].position));
            for (int i = 1; i < 4; i++)
                Assert.Greater(slots[i].position.y, slots[i - 1].position.y + 0.2f, "Slot_" + i + " above Slot_" + (i - 1) + " in the chute");
            Assert.IsTrue(new UnityEditor.SerializedObject(Ammo("AmmoRack").GetComponent<AmmoRack>()).FindProperty("stacked").boolValue, "the cans drop down the chute");
            foreach (var r in _fitting.Find("Ammo").GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "OutsideChute") continue;
                Assert.GreaterOrEqual(r.bounds.min.x, ChairEdge + 0.01f, r.name + " clear of the chair's edge");
                Assert.LessOrEqual(r.bounds.max.x, Wall + 0.002f, r.name + " inside the wall");
            }
        }

        static readonly string[] MechSide = { "mover", "haptics", "power", "cockpit", "fingertips", "sfx", "sound", "m_InteractionManager", "m_CustomReticle", "m_ParentInteractableObject" };

        [Test]
        public void Ammo_FeedWired()
        {
            var ammo = _fitting.Find("Ammo");
            Assert.IsNotNull(ammo, "Fitting/Ammo");
            int checkedRefs = 0;
            foreach (var mb in ammo.GetComponentsInChildren<MonoBehaviour>(true).Where(m => m.GetType().Namespace == "IronLiturgy.Mech"))
            {
                var so = new UnityEditor.SerializedObject(mb);
                var it = so.GetIterator();
                while (it.NextVisible(true))
                {
                    if (it.propertyType != UnityEditor.SerializedPropertyType.ObjectReference || it.name == "m_Script") continue;
                    if (MechSide.Any(n => it.propertyPath.StartsWith(n))) continue;
                    var o = it.objectReferenceValue;
                    Assert.IsNotNull(o, mb.GetType().Name + " on " + mb.name + ": " + it.propertyPath);
                    var t = o is Component c ? c.transform : o is GameObject g ? g.transform : null;
                    if (t != null) Assert.IsTrue(t.IsChildOf(ammo), mb.GetType().Name + "." + it.propertyPath + " inside Fitting/Ammo");
                    checkedRefs++;
                }
            }
            Assert.Greater(checkedRefs, 20, "the feed's and rack's references");
            Assert.IsNotNull(ammo.GetComponentInChildren<FeedMechanism>(true), "a FeedMechanism");
            Assert.IsNotNull(ammo.GetComponentInChildren<AmmoRack>(true), "an AmmoRack");
        }

        [Test]
        public void Ammo_SeatedCanFeedsTheBreech()
        {
            var attach = Ammo("Feed/BoxMount/Attach");
            var can = Ammo("AmmoRack/Slot_0").GetComponentInChildren<AmmoBox>(true).transform;
            var canAttach = can.Find("Attach");
            // The socket puts the can's Attach on its own: can pose = socket attach * inverse(can attach, local to the can).
            Matrix4x4 local = can.worldToLocalMatrix * canAttach.localToWorldMatrix;
            Matrix4x4 seated = attach.localToWorldMatrix * local.inverse;
            Vector3 mouth = seated.MultiplyPoint3x4(can.InverseTransformPoint(can.Find("Mouth").position));
            var path = Ammo("Feed/Chain");
            Assert.Less(Vector3.Distance(mouth, path.Find("Path_0").position), 0.03f, "the seated can's mouth at the chain's start: " + P(mouth));
            var last = path.Cast<Transform>().Where(n => n.name.StartsWith("Path_")).OrderBy(n => n.name).Last().position;
            var throat = Ammo("Feed/Throat");
            var tb = throat.GetComponent<BoxCollider>();
            Assert.IsNotNull(tb, "the breech's Throat marks the feed tray's end");
            Assert.IsTrue(new Bounds(throat.TransformPoint(tb.center), Vector3.Scale(tb.size, throat.lossyScale)).Contains(last), "the chain ends in the throat: " + P(last));
            Assert.Greater(Ammo("Feed/ChuteExit").position.x, 0.54f, "the empty can leaves outside the hull");
        }

        [Test]
        public void Ammo_FinishedArt_Mounted()
        {
            var ammo = _fitting.Find("Ammo");
            Assert.IsNotNull(ammo, "Fitting/Ammo");
            var renderers = ammo.GetComponentsInChildren<Renderer>(true);
            Assert.Greater(renderers.Length, 10, "the art");
            foreach (var r in renderers)
                foreach (var m in r.sharedMaterials)
                    Assert.IsTrue(m != null && m.name.StartsWith("Kit_"), r.name + ": a Kit material, not " + (m ? m.name : "none"));
            foreach (var mf in ammo.GetComponentsInChildren<MeshFilter>(true))
                Assert.IsTrue(UnityEditor.AssetDatabase.GetAssetPath(mf.sharedMesh).StartsWith("Assets/_Project/Models/ControlKit/Kit"), mf.name + ": a kit model");
            foreach (var n in new[] { "Feed/FeederBase", "AmmoRack/ChuteFrame" })
            {
                var r = Ammo(n).GetComponent<Renderer>();
                Assert.AreEqual(Wall, r.bounds.max.x, 0.01f, n + " fixed to the wall");
            }
            Assert.GreaterOrEqual(Ammo("AmmoRack/ChuteFrame").GetComponent<Renderer>().bounds.max.y, 3.59f, "the chute reaches the roof");
            Assert.IsNotNull(Ammo("AmmoRack/MouthFloor").GetComponent<BoxCollider>(), "the mouth's floor holds a dropped can");
        }

        [Test]
        public void Ammo_ClearOfTheChair()
        {
            var chair = _fitting.Find("PilotChair").GetComponentsInChildren<Renderer>(true).Select(r => r.bounds).ToArray();
            Assert.IsNotEmpty(chair, "the chair");
            foreach (var r in _fitting.Find("Ammo").GetComponentsInChildren<Renderer>(true))
            {
                var b = r.bounds;
                b.Expand(0.02f);
                foreach (var c in chair)
                    Assert.IsFalse(b.Intersects(c) && b.min.x < c.max.x, r.name + " within 1 cm of the chair");
            }
        }

        [Test]
        public void Hud_StartsBright_DrawnAsAddedLight()
        {
            // Owner headset check, 2026-12-09: "looked dark not glowing". HUD BRT starts at its brightest, and
            // the phosphor text and lines add light over the view (a collimated HUD's look), the knockout doesn't.
            var brt = _fitting.Find("Panels/Panel_Avionics/HUD_BRT").GetComponent<RotaryKnob>();
            var so = new UnityEditor.SerializedObject(brt);
            Assert.AreEqual(so.FindProperty("positions").intValue - 1, so.FindProperty("start").intValue, "HUD BRT starts at its brightest");
            var hud = _fitting.Find("Views").GetComponent<WindscreenHud>();
            var hso = new UnityEditor.SerializedObject(hud);
            var texts = hso.FindProperty("texts");
            var marks = hso.FindProperty("marks");
            Assert.Greater(texts.arraySize, 0);
            for (int i = 0; i < texts.arraySize; i++)
            {
                var m = ((TMP_Text)texts.GetArrayElementAtIndex(i).objectReferenceValue).fontSharedMaterial;
                Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.One, m.GetFloat("_HudDstBlend"), m.name + " adds light");
                Assert.GreaterOrEqual(m.GetFloat("_GlowOuter"), 0.5f, m.name + " glows");
            }
            for (int i = 0; i < marks.arraySize; i++)
            {
                var m = ((Renderer)marks.GetArrayElementAtIndex(i).objectReferenceValue).sharedMaterial;
                Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.One, m.GetFloat("_DstBlend"), m.name + " adds light");
            }
        }

        [Test]
        public void Rig_HandsReachTheAmmo()
        {
            // Owner headset check, 2026-12-09: only the breech lid worked. The hands' near-grab search has to
            // include every layer the ammo's grab colliders are on, as the mech's rig does.
            var casters = _scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.Casters.SphereInteractionCaster>(true)).ToArray();
            Assert.IsNotEmpty(casters, "the rig's near-grab casters");
            var layers = _fitting.Find("Ammo").GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable>(true)
                .SelectMany(i => i.colliders.Count > 0 ? i.colliders.ToArray() : i.GetComponentsInChildren<Collider>(true))   // filled on Awake
                .Where(c => c != null && !c.isTrigger).Select(c => c.gameObject.layer).Distinct().ToArray();
            Assert.IsNotEmpty(layers, "the ammo's grab colliders");
            foreach (var c in casters)
                foreach (int l in layers)
                    Assert.IsTrue((c.physicsLayerMask.value & (1 << l)) != 0, c.name + " finds " + LayerMask.LayerToName(l));
        }

        [Test]
        public void Ammo_ClearOfTheStickFold()
        {
            // The right stick's plate folds up and out through x 0.05-0.43, y 2.67-2.93 (design 10a).
            var fold = Object.FindObjectsByType<ChairFold>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(f => f.gameObject.scene == _scene);
            var so = new UnityEditor.SerializedObject(fold);
            var plate = (Transform)so.FindProperty("plateR").objectReferenceValue;
            Vector3 axis = so.FindProperty("foldAxisR").vector3Value;
            float deg = so.FindProperty("foldDegreesR").floatValue;
            Collide("Ammo");
            var ammo = new HashSet<Collider>(_fitting.Find("Ammo").GetComponentsInChildren<Collider>(true));
            var parts = plate.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToArray();
            Quaternion rest = plate.localRotation;
            var hits = new Collider[32];
            try
            {
                for (int i = 0; i <= 30; i++)
                {
                    plate.localRotation = rest * Quaternion.AngleAxis(deg * i / 30f, axis);
                    Physics.SyncTransforms();
                    foreach (var f in parts)
                    {
                        Bounds b = f.sharedMesh.bounds;
                        Vector3 half = Vector3.Scale(b.extents, f.transform.lossyScale) + Vector3.one * 0.01f;
                        int n = Physics.OverlapBoxNonAlloc(f.transform.TransformPoint(b.center), half, hits, f.transform.rotation, ~0, QueryTriggerInteraction.Collide);
                        for (int h = 0; h < n; h++)
                            Assert.IsFalse(ammo.Contains(hits[h]), $"{f.name} within 1 cm of the ammo's {hits[h].name} at {i * 100 / 30}% folded");
                    }
                }
            }
            finally
            {
                plate.localRotation = rest;
            }
        }

        // Task 3 (owner, 2026-12-09): armoured plates in rails bolted to the shell, rising together into one hood over
        // the front and both sides (look gate 1: "Side glass has no shutters"). The front window's inner pane: z 0.63,
        // x +-0.46 at y 2.95 narrowing to +-0.43 at y 3.30; the side panes: x +-0.485..0.525, y 2.97..3.28,
        // z 0.05..0.68. The shell's faces: front z 0.68, sides x +-0.535.
        const float ShellFront = 0.68f, ShellSide = 0.535f;

        static IEnumerable<Vector3> ThroughTheWindows()
        {
            foreach (float y in new[] { 2.98f, 3.12f, 3.27f })
            {
                float half = Mathf.Lerp(0.46f, 0.43f, (y - 2.95f) / 0.35f) * 0.85f;
                foreach (float f in new[] { -1f, 0f, 1f }) yield return new Vector3(f * half, y, 0.63f);
            }
            foreach (float y in new[] { 3.06f, 3.16f, 3.26f })     // the side panes, seen from the eye above their sills
                foreach (float z in new[] { 0.12f, 0.36f, 0.60f })
                    foreach (float sx in new[] { -1f, 1f }) yield return new Vector3(sx * 0.505f, y, z);
        }

        (Shutter shutter, Transform slabs, float travel) TheShutter()
        {
            var shutter = _fitting.Find("Shutter")?.GetComponent<Shutter>();
            Assert.IsNotNull(shutter, "Fitting/Shutter with its Shutter");
            var so = new UnityEditor.SerializedObject(shutter);
            var slabs = (Transform)so.FindProperty("slabs").objectReferenceValue;
            Assert.IsNotNull(slabs, "the shutter's slabs");
            Assert.IsNotEmpty(slabs.GetComponentsInChildren<Renderer>(true), "the plate's art");
            return (shutter, slabs, so.FindProperty("travel").floatValue);
        }

        [Test]
        public void Shutter_ClosedCoversTheWindows()
        {
            var (shutter, slabs, travel) = TheShutter();
            Collide("Shutter");
            Collide("Shell", "Glass", "Wiper");
            var plate = new HashSet<Collider>(slabs.GetComponentsInChildren<Collider>(true));
            Vector3 eye = _fitting.Find("EyePoint").position;
            Vector3 rest = slabs.localPosition;
            try
            {
                foreach (bool open in new[] { false, true })
                {
                    slabs.localPosition = open ? rest + slabs.parent.InverseTransformDirection(shutter.transform.up) * travel : rest;
                    Physics.SyncTransforms();
                    foreach (Vector3 p in ThroughTheWindows())
                    {
                        Vector3 to = _fitting.TransformPoint(p);
                        var hits = Physics.RaycastAll(eye, (to - eye).normalized, 5f, ~0, QueryTriggerInteraction.Ignore).Where(h => Seen(h.collider)).OrderBy(h => h.distance).ToArray();
                        if (open)
                        {
                            Assert.IsFalse(hits.Any(h => plate.Contains(h.collider)), "open: the plate out of sight through " + P(p));
                            continue;
                        }
                        Assert.IsNotEmpty(hits, "shut: something through " + P(p));
                        Assert.IsTrue(plate.Contains(hits[0].collider), "shut: the plate first through " + P(p) + ", not " + hits[0].collider.name);
                        Vector3 at = _fitting.InverseTransformPoint(hits[0].point);
                        Assert.IsTrue(at.z > ShellFront || Mathf.Abs(at.x) > ShellSide, "the plate outside the shell: " + P(at));
                    }
                }
            }
            finally
            {
                slabs.localPosition = rest;
                Physics.SyncTransforms();
            }
        }

        [Test]
        public void Shutter_RunsInRailsBoltedToTheShell()
        {
            var (shutter, slabs, travel) = TheShutter();
            var frame = shutter.GetComponentsInChildren<Renderer>(true).Where(r => !r.transform.IsChildOf(slabs)).ToArray();
            Assert.IsNotEmpty(frame, "the rails and housing");
            Bounds b = frame[0].bounds;
            foreach (var r in frame) b.Encapsulate(r.bounds);
            Vector3 lo = _fitting.InverseTransformPoint(b.min), hi = _fitting.InverseTransformPoint(b.max);
            Assert.Greater(hi.z, ShellFront, "the frame out in front of the shell");
            Assert.Less(lo.z, 0.05f, "the frame back past the side windows");
            Assert.Greater(hi.x, ShellSide, "the frame out beside the right wall");
            Assert.Less(lo.x, -ShellSide, "the frame out beside the left wall");
            var plates = slabs.GetComponentsInChildren<Renderer>(true);
            Assert.AreEqual(3, plates.Length, "a plate for the front and each side window");
            foreach (var r in plates)
            {
                Vector3 pl = _fitting.InverseTransformPoint(r.bounds.min), ph = _fitting.InverseTransformPoint(r.bounds.max);
                Assert.Less(ph.y + travel, hi.y, r.name + ": open, inside the hood");
                Assert.IsTrue(pl.x > lo.x && ph.x < hi.x && pl.z > lo.z && ph.z < hi.z, r.name + ": inside the rails and hood");
            }
            // Bolted on: the frame's standoffs on both faces of the shell (within a millimetre of each).
            var shellRs = _fitting.Find("Shell").GetComponentsInChildren<Renderer>(true);
            Assert.IsTrue(frame.Any(r => Mathf.Abs(_fitting.InverseTransformPoint(r.bounds.min).z - ShellFront) < 0.001f
                || r.GetComponent<MeshFilter>().sharedMesh.vertices.Any(v => Mathf.Abs(_fitting.InverseTransformPoint(r.transform.TransformPoint(v)).z - ShellFront) < 0.001f)), "on the front face");
            Assert.IsTrue(frame.Any(r => r.GetComponent<MeshFilter>().sharedMesh.vertices.Any(v => Mathf.Abs(Mathf.Abs(_fitting.InverseTransformPoint(r.transform.TransformPoint(v)).x) - ShellSide) < 0.001f)), "on the side faces");
        }

        [Test]
        public void Shell_NoWiper_SwitchRunsTheShutter()
        {
            // Look gate 1 (owner, 2026-12-09): the wiper goes; WIPER becomes SHUTTER (CLOSE / AUTO / OPEN) and its breaker.
            Assert.IsEmpty(_fitting.Find("Shell").GetComponentsInChildren<Transform>(true).Where(t => t.name.Contains("Wiper")).Select(t => t.name), "no wiper on the shell");
            var panels = _fitting.Find("Panels");
            Assert.IsEmpty(panels.GetComponentsInChildren<Transform>(true).Where(t => t.name.Contains("WIPER")).Select(t => t.parent.name + "/" + t.name), "no WIPER left");
            var toggle = panels.Find("Panel_Comms/SHUTTER")?.GetComponent<ThreeWaySwitch>();
            Assert.IsNotNull(toggle, "Panel_Comms/SHUTTER, a three-way toggle");
            Assert.AreEqual("Centre", new UnityEditor.SerializedObject(toggle).FindProperty("start").enumNames[new UnityEditor.SerializedObject(toggle).FindProperty("start").enumValueIndex], "starts at AUTO");
            Assert.IsNotNull(panels.Find("Panel_Breakers/SHUTTER")?.GetComponent<CircuitBreaker>(), "the SHUTTER breaker");
            var names = panels.GetComponentsInChildren<TMP_Text>(true).Select(t => t.text.Trim()).ToArray();
            foreach (string n in new[] { "SHUTTER", "CLOSE", "AUTO", "OPEN" })
                Assert.Contains(n, names, "printed: " + n);
        }

        [Test]
        public void ShellColliders_KeepHandsIn()
        {
            var root = _fitting.Find("ShellColliders");
            Assert.IsNotNull(root, "Fitting/ShellColliders");
            var cols = root.GetComponentsInChildren<BoxCollider>(true);
            Assert.IsNotEmpty(cols, "the shell's boxes");
            Assert.IsEmpty(root.GetComponentsInChildren<Renderer>(true), "colliders only");
            int parts = LayerMask.NameToLayer("MechParts");
            foreach (var c in cols) Assert.IsTrue(c.gameObject.layer == parts && !c.isTrigger, c.name + ": solid, on MechParts");
            var shell = new HashSet<Collider>(cols);
            Bounds bounds = _fitting.Find("Shell").GetComponentsInChildren<Renderer>(true).Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
            Physics.SyncTransforms();
            Vector3 eye = _fitting.Find("EyePoint").position;
            foreach (Vector3 d in new[] { _fitting.right, -_fitting.right, _fitting.up, _fitting.forward })
            {
                var hit = Physics.SphereCastAll(eye, 0.05f, d, 3f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => shell.Contains(h.collider)).OrderBy(h => h.distance).FirstOrDefault();
                Assert.IsNotNull(hit.collider, "a shell box along " + P(d));
                Assert.IsTrue(bounds.Contains(eye + d * hit.distance), "stopped inside the shell along " + P(d) + " at " + hit.distance.ToString("F2"));
            }
            var grabs = new HashSet<Collider>(_scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable>(true))
                .SelectMany(i => i.GetComponentsInChildren<Collider>(true)).Where(c => !shell.Contains(c)));
            Assert.IsNotEmpty(grabs, "the controls' grab colliders");
            var over = new Collider[64];
            foreach (var c in cols)
            {
                int n = Physics.OverlapBoxNonAlloc(c.transform.TransformPoint(c.center), Vector3.Scale(c.size, c.transform.lossyScale) / 2f, over, c.transform.rotation, ~0, QueryTriggerInteraction.Collide);
                for (int h = 0; h < n; h++) Assert.IsFalse(grabs.Contains(over[h]), c.name + " overlaps the grab collider " + over[h].name);
            }
        }
    }
}

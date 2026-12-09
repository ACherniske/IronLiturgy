using System.Collections.Generic;
using System.Linq;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Settings-screen plan Task 18d (overhead design 2026-12-08 section 7): the settings screen in its ceiling
    /// hatch in Cockpit_Fitting's centre slot, its three dangling cables, its power from the chair and the left
    /// menu button's call. Reads the scene as saved (opened additively if it is not the open scene); the shell
    /// gets mesh colliders and the head a box for the checks, all taken away again; the screen is put back stowed
    /// and nothing is saved.
    /// </summary>
    public class FlipScreenFittingTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";
        const float Dt = 1f / 72f;
        static readonly Vector3 Eye = new Vector3(0f, 3.20f, -0.25f);
        static readonly Vector3 Hatch = new Vector3(0f, 3.60f, 0.04f);   // design 7's (0, 3.60, 0.06), 2 cm back to clear the front section
        static readonly Bounds Head = new Bounds(Eye, Vector3.one * 0.24f);   // a 0.24 m head's box
        static readonly string[] Shell = { "Overhead", "WindowFrame", "Body", "FrontPanel", "Glass" };

        Scene _scene;
        bool _opened;
        bool _listed;
        Transform _fitting;
        Transform _unit;
        SwingArm _arm;
        SettingsScreen _screen;
        SettingsCall _call;
        LiveWire[] _cables;
        readonly List<Component> _added = new List<Component>();
        readonly HashSet<Collider> _shell = new HashSet<Collider>();
        Collider _head;

        [SetUp]
        public void SetUp()
        {
            Assert.IsTrue(System.IO.File.Exists(ScenePath), "no " + ScenePath);
            _scene = SceneManager.GetSceneByPath(ScenePath);
            _listed = _scene.IsValid();
            _opened = !_scene.isLoaded;
            if (_opened) _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            _fitting = _scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Fitting")?.transform;
            Assert.IsNotNull(_fitting, "a root Fitting");
            _unit = _fitting.Find("FlipScreen");
            Assert.IsNotNull(_unit, "Fitting/FlipScreen");
            _arm = _unit.GetComponent<SwingArm>();
            _screen = _unit.GetComponent<SettingsScreen>();
            Assert.IsNotNull(_arm, "its SwingArm");
            Assert.IsNotNull(_screen, "its SettingsScreen");
            _call = _unit.GetComponent<SettingsCall>();
            _cables = _unit.GetComponentsInChildren<LiveWire>(true);
        }

        [TearDown]
        public void TearDown()
        {
            if (_cables != null) foreach (var w in _cables) w.Release();
            foreach (var c in _added)
                if (c != null) Object.DestroyImmediate(c is Collider && c.gameObject.name == "HeadBox" ? c.gameObject : (Object)c);
            _added.Clear();
            _shell.Clear();
            if (_arm != null) _arm.Value = 0f;
            if (_opened && _scene.IsValid()) EditorSceneManager.CloseScene(_scene, !_listed);
        }

        void Colliders()
        {
            foreach (string piece in Shell)
            {
                Transform t = _fitting.Find("Shell/" + piece);
                Assert.IsNotNull(t, "Shell/" + piece);
                var mc = t.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = t.GetComponent<MeshFilter>().sharedMesh;
                _added.Add(mc);
                _shell.Add(mc);
            }

            var head = new GameObject("HeadBox") { hideFlags = HideFlags.DontSave };
            SceneManager.MoveGameObjectToScene(head, _scene);
            head.transform.position = Head.center;
            var box = head.AddComponent<BoxCollider>();
            box.size = Head.size;
            _added.Add(box);
            _head = box;
            Physics.SyncTransforms();
        }

        IEnumerable<MeshFilter> Parts() =>
            _unit.GetComponentsInChildren<MeshFilter>(true)
                .Where(f => f.sharedMesh != null && f.GetComponent<LiveWire>() == null && f.GetComponent<TMP_Text>() == null);

        float Lowest()
        {
            float low = float.MaxValue;
            foreach (var f in Parts())
                foreach (var v in f.sharedMesh.vertices)
                    low = Mathf.Min(low, f.transform.TransformPoint(v).y);
            return low;
        }

        float Highest()
        {
            float high = float.MinValue;
            foreach (var f in Parts())
                foreach (var v in f.sharedMesh.vertices)
                    high = Mathf.Max(high, f.transform.TransformPoint(v).y);
            return high;
        }

        Transform Display => _unit.Find("Bracket/Upper/Fore/Yoke/Screen/Display");

        void Settle(float seconds)
        {
            int n = Mathf.RoundToInt(seconds / Dt);
            for (int k = 0; k < n; k++)
                foreach (var w in _cables) w.Tick(Dt);
        }

        static string P(Vector3 v) => v.ToString("F3");

        // The chair's power: POWER's guarded BATT (overhead panels plan Task 8; it was the throttle's AUX 2).
        PokeSwitch Batt()
        {
            var chair = _fitting.Find("PilotChair").GetComponent<ChairFold>();
            var batt = new SerializedObject(chair).FindProperty("battery").objectReferenceValue as GuardedToggle;
            Assert.IsNotNull(batt, "the chair's power: BATT");
            return batt.Toggle;
        }

        Vector3 LabelNormal => -_unit.Find("Bracket/Upper/Fore/Yoke/Screen/HazardLabel").forward;   // a Quad shows its -Z

        [Test]
        public void Fitting_InTheCentreSlot_ChairPowered()
        {
            Assert.AreEqual(0f, Vector3.Distance(_unit.position, Hatch), 0.005f, "the hatch in the centre slot (design 7)");
            Assert.Greater(Vector3.Dot(_unit.up, Vector3.up), Mathf.Cos(Mathf.Deg2Rad), "level");
            Assert.Greater(Vector3.Dot(_unit.forward, Vector3.forward), 0.999f, "square to the cabin, -Z toward the pilot");
            Assert.IsTrue(PrefabUtility.IsAnyPrefabInstanceRoot(_unit.gameObject), "the Kit_FlipScreen prefab");
            Assert.AreEqual(3, _cables.Length, "three dangling cables");
            var chair = _fitting.Find("PilotChair").GetComponent<ChairFold>();
            Assert.AreSame(chair, new SerializedObject(_screen).FindProperty("chairPower").objectReferenceValue, "power from the chair");
            Assert.IsNotNull(_call, "a SettingsCall");
            var so = new SerializedObject(_call);
            Assert.AreSame(_arm, so.FindProperty("arm").objectReferenceValue, "it calls this arm");
            Assert.AreSame(_screen, so.FindProperty("screen").objectReferenceValue, "on this screen's power");
            var action = so.FindProperty("callAction").objectReferenceValue as UnityEngine.InputSystem.InputActionReference;
            Assert.IsNotNull(action, "on an action");
            Assert.AreEqual("Settings", action.action.name, "the left menu button's");
        }

        [Test]
        public void Fitting_Hatch_InsideTheSlot()
        {
            Bounds frame = _unit.Find("Bracket").GetComponent<Renderer>().bounds;
            Assert.LessOrEqual(Mathf.Abs(frame.min.x), 0.20f, "inside the slot (x +-0.20)");
            Assert.LessOrEqual(Mathf.Abs(frame.max.x), 0.20f, "inside the slot (x +-0.20)");
            Assert.Less(frame.max.z, 0.20f, "ends before the front section (z 0.20)");
            Assert.LessOrEqual(frame.max.y, 3.60f + 0.001f, "flush under the ceiling");
        }

        // The overhead panels' pieces as colliders (overhead panels plan Task 12, Review Focus 4): the screen swings
        // between the slot's dome and purge chain and the pods.
        HashSet<Collider> PanelColliders(string under = "Panels")
        {
            var set = new HashSet<Collider>();
            foreach (var mf in _fitting.Find(under).GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.GetComponent<TMP_Text>() != null || mf.GetComponent<Collider>() != null) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                _added.Add(mc);
                set.Add(mc);
            }
            return set;
        }

        [Test]
        public void Purge_ClearOfTheScreensSwing()
        {
            var purge = PanelColliders("Panels/Panel_Slot/PURGE");
            Assert.IsNotEmpty(purge, "the slot's purge chain");
            var parts = Parts().ToArray();
            var hits = new Collider[16];
            for (int i = 0; i < 200; i++)
            {
                float v = i / 199f;
                _arm.Value = v;
                Physics.SyncTransforms();
                foreach (var f in parts)
                {
                    Bounds b = f.sharedMesh.bounds;
                    Vector3 half = Vector3.Scale(b.extents, f.transform.lossyScale) + Vector3.one * 0.01f;   // a 1 cm margin
                    int n = Physics.OverlapBoxNonAlloc(f.transform.TransformPoint(b.center), half, hits, f.transform.rotation, ~0, QueryTriggerInteraction.Collide);
                    for (int h = 0; h < n; h++)
                        Assert.IsFalse(purge.Contains(hits[h]), $"{f.name} within 1 cm of the purge chain's {hits[h].name} at {v:F3}");
                }
            }
        }

        [Test]
        public void Views_ClearOfTheScreensSwing()
        {
            // Cockpit move plan Task 1: the HUD, aim glass and aim panel (Fitting/Views) clear of the screen's swing, 1 cm margin.
            var views = PanelColliders("Views");
            Assert.IsNotEmpty(views, "Fitting/Views");
            var parts = Parts().ToArray();
            var hits = new Collider[16];
            for (int i = 0; i < 200; i++)
            {
                float v = i / 199f;
                _arm.Value = v;
                Physics.SyncTransforms();
                foreach (var f in parts)
                {
                    Bounds b = f.sharedMesh.bounds;
                    Vector3 half = Vector3.Scale(b.extents, f.transform.lossyScale) + Vector3.one * 0.01f;
                    int n = Physics.OverlapBoxNonAlloc(f.transform.TransformPoint(b.center), half, hits, f.transform.rotation, ~0, QueryTriggerInteraction.Collide);
                    for (int h = 0; h < n; h++)
                        Assert.IsFalse(views.Contains(hits[h]), $"{f.name} within 1 cm of the views' {hits[h].name} at {v:F3}");
                }
            }
        }

        [Test]
        public void Ammo_ClearOfTheScreensSwing()
        {
            // Cockpit move plan Task 2: the ammo rack and feed (Fitting/Ammo) clear of the screen's swing, 1 cm margin.
            var views = PanelColliders("Ammo");
            Assert.IsNotEmpty(views, "Fitting/Ammo");
            var parts = Parts().ToArray();
            var hits = new Collider[16];
            for (int i = 0; i < 200; i++)
            {
                float v = i / 199f;
                _arm.Value = v;
                Physics.SyncTransforms();
                foreach (var f in parts)
                {
                    Bounds b = f.sharedMesh.bounds;
                    Vector3 half = Vector3.Scale(b.extents, f.transform.lossyScale) + Vector3.one * 0.01f;
                    int n = Physics.OverlapBoxNonAlloc(f.transform.TransformPoint(b.center), half, hits, f.transform.rotation, ~0, QueryTriggerInteraction.Collide);
                    for (int h = 0; h < n; h++)
                        Assert.IsFalse(views.Contains(hits[h]), $"{f.name} within 1 cm of the ammo's {hits[h].name} at {v:F3}");
                }
            }
        }

        [Test]
        public void Fitting_FlipClears_EverythingAround()
        {
            Colliders();
            var panels = PanelColliders();
            Vector3 light = CabinLamp().position;
            var parts = Parts().ToArray();
            var hits = new Collider[16];
            for (int i = 0; i < 200; i++)
            {
                float v = i / 199f;
                _arm.Value = v;
                Physics.SyncTransforms();
                foreach (var f in parts)
                {
                    Bounds b = f.sharedMesh.bounds;
                    Vector3 half = Vector3.Max(Vector3.Scale(b.extents, f.transform.lossyScale) - Vector3.one * 0.001f, Vector3.one * 0.0005f);
                    Vector3 centre = f.transform.TransformPoint(b.center);
                    int n = Physics.OverlapBoxNonAlloc(centre, half, hits, f.transform.rotation, ~0, QueryTriggerInteraction.Collide);
                    for (int h = 0; h < n; h++)
                    {
                        Assert.AreNotSame(_head, hits[h], f.name + " in the head box at " + v.ToString("F3"));
                        Assert.IsFalse(_shell.Contains(hits[h]), f.name + " into Shell/" + hits[h].name + " at " + v.ToString("F3"));
                        Assert.IsFalse(panels.Contains(hits[h]), f.name + " into the panels' " + hits[h].name + " at " + v.ToString("F3"));
                    }

                    Vector3 local = f.transform.InverseTransformPoint(light);
                    var outer = new Bounds(b.center, b.size + Vector3.one * 0.06f);
                    Assert.IsFalse(outer.Contains(local), f.name + " within 3 cm of the cabin light at " + v.ToString("F3"));
                }

                if (i % 10 == 0 || i == 199)
                {
                    float top = Highest();
                    Assert.LessOrEqual(top, 3.60f + 0.002f, "up through the ceiling at " + v.ToString("F3"));
                }
            }
        }

        [Test]
        public void Fitting_Down_FacesTheEye()
        {
            _arm.Value = 1f;
            Vector3 face = _arm.FaceCentreWorld;
            Vector3 normal = -Display.forward;   // the glass faces the screen's -Z
            float off = Vector3.Angle(normal, Eye - face);
            float far = Vector3.Distance(face, Eye);
            TestContext.WriteLine($"down: face {P(face)}, {far:F3} m, {off:F1} deg off the eye");
            Assert.Less(off, 5f, "square to the eye (design 11)");
            Assert.Less(far, 0.45f, "within 0.45 m of the eye (design 11)");
        }

        static float Elevation(Vector3 p) => Mathf.Atan2(p.y - Eye.y, p.z - Eye.z) * Mathf.Rad2Deg;

        [Test]
        public void Fitting_Down_AboveTheWindscreenLine()
        {
            var glass = _fitting.Find("Shell/Glass").GetComponent<MeshFilter>();
            float glassTop = float.MinValue;
            foreach (var v in glass.sharedMesh.vertices)
            {
                Vector3 w = glass.transform.TransformPoint(v);
                if (w.z > Eye.z) glassTop = Mathf.Max(glassTop, Elevation(w));
            }

            _arm.Value = 1f;
            float low = float.MaxValue;
            foreach (var f in Parts())
                foreach (var v in f.sharedMesh.vertices)
                    low = Mathf.Min(low, Elevation(f.transform.TransformPoint(v)));
            TestContext.WriteLine($"down: the screen's lowest edge {low:F1} deg over the eye line, the glass's top {glassTop:F1} deg");
            Assert.Greater(low, glassTop, "down, it sits above the windscreen line: no part of it hides the glass (design 7)");
        }

        [Test]
        public void Fitting_Stowed_GlassUp_LabelToTheSeat()
        {
            _arm.Value = 0f;
            Assert.Greater(Vector3.Dot(-Display.forward, Vector3.up), 0.99f, "the glass up against the ceiling");
            Transform label = _unit.Find("Bracket/Upper/Fore/Yoke/Screen/HazardLabel");
            Vector3 toEye = (Eye - label.position).normalized;
            TestContext.WriteLine($"stowed: label {P(label.position)}, facing the eye {Vector3.Dot(LabelNormal, toEye):F2}; lowest {Lowest():F3}");
            Assert.Greater(Vector3.Dot(LabelNormal, toEye), 0.3f, "its back's label shows to the seat");
            Assert.Greater(Lowest(), 3.45f, "it hangs no lower than about 8 cm (plus the pull bar and the rods' collars)");
        }

        // The cabin light: the slot dome's since overhead panels plan Task 9 (Fitting/CabinLight before).
        Transform CabinLamp() => _fitting.GetComponentsInChildren<DomeLight>(true).Single().GetComponentInChildren<Light>(true).transform;

        [Test]
        public void Fitting_CabinLight_MovedBack()
        {
            Transform light = CabinLamp();
            Assert.AreEqual(-0.22f, light.position.z, 0.03f, "moved back to about z -0.22 (design zone 12)");
            Assert.AreEqual(0f, light.position.x, 0.01f, "on the centre line");
            var head = Head;
            head.Expand(0.04f);
            Assert.IsFalse(head.Contains(light.position), "clear of the head");
            Assert.Less(light.position.y, 3.60f, "under the ceiling");
        }

        [Test]
        public void Fitting_Cables_StayInTheCabin()
        {
            Colliders();
            var own = new HashSet<Collider>();   // the screen's own parts: a cable never runs through them
            foreach (var f in Parts().ToArray())
            {
                var mc = f.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = f.sharedMesh;
                _added.Add(mc);
                own.Add(mc);
            }

            Bounds cabin = _fitting.Find("Shell/Body").GetComponent<Renderer>().bounds;
            var hits = new Collider[16];
            void Check(string when)
            {
                Physics.SyncTransforms();
                foreach (var w in _cables)
                    for (int j = 0; j < w.Rope.Count; j++)
                    {
                        Vector3 p = w.Rope[j];
                        string at = w.name + " point " + j + " " + P(p) + " " + when;
                        Assert.IsTrue(cabin.Contains(p), at + ": outside the cabin");
                        var head = Head;
                        head.Expand(2f * w.Radius);
                        Assert.IsFalse(head.Contains(p), at + ": in the head box");
                        int n = Physics.OverlapSphereNonAlloc(p, w.Radius * 0.9f, hits, ~0, QueryTriggerInteraction.Collide);
                        for (int h = 0; h < n; h++)
                        {
                            Assert.IsFalse(_shell.Contains(hits[h]), at + ": into Shell/" + hits[h].name);
                            if (w.Rope.InvMass(j) > 0f)   // the ports and their leads sit on the parts
                                Assert.IsFalse(own.Contains(hits[h]), at + ": through the screen's " + hits[h].name);
                        }

                        int above = Physics.RaycastNonAlloc(new Ray(p, Vector3.up), _ups, 1f, ~0, QueryTriggerInteraction.Collide);
                        bool under = false;
                        for (int h = 0; h < above; h++) under |= _shell.Contains(_ups[h].collider);
                        Assert.IsTrue(under, at + ": not under the roof");
                    }
            }

            _arm.Value = 0f;
            foreach (var w in _cables) w.Init();
            Settle(2f);
            Check("stowed, settled");
            for (int k = 1; k <= 72; k++)   // the one-second trip out
            {
                _arm.Value = k / 72f;
                foreach (var w in _cables) w.Tick(Dt);
                Check("going out, " + (k / 72f).ToString("F2"));
            }

            Settle(2f);
            Check("down, settled");
            Vector3 home = _unit.position;
            for (int k = 0; k < 3; k++)   // a jolt: the mech lurches 4 cm out and down for three frames
            {
                _unit.position = home + new Vector3(0.04f, -0.04f, 0f);
                foreach (var w in _cables) w.Tick(Dt);
            }

            _unit.position = home;
            for (int k = 0; k < 144; k++)
            {
                foreach (var w in _cables) w.Tick(Dt);
                Check("after the jolt, frame " + k);
            }

            // A hand at the arm's top speed: shoved home and yanked down again, 0.4 s each way.
            for (int k = 1; k <= 29; k++)
            {
                _arm.Value = 1f - k / 29f;
                foreach (var w in _cables) w.Tick(Dt);
                Check("shoved home, " + _arm.Value.ToString("F2"));
            }

            Settle(1f);
            for (int k = 1; k <= 29; k++)
            {
                _arm.Value = k / 29f;
                foreach (var w in _cables) w.Tick(Dt);
                Check("yanked down, " + _arm.Value.ToString("F2"));
            }

            for (int k = 0; k < 72; k++)
            {
                foreach (var w in _cables) w.Tick(Dt);
                Check("after the yank, frame " + k);
            }
        }

        readonly RaycastHit[] _ups = new RaycastHit[16];

        [Test]
        public void Fitting_Cables_DangleBelowTheScreen()
        {
            _arm.Value = 0f;
            foreach (var w in _cables) w.Init();
            Settle(3f);
            float screen = Lowest();
            foreach (var w in _cables)
            {
                float low = float.MaxValue;
                for (int j = 0; j < w.Rope.Count; j++) low = Mathf.Min(low, w.Rope[j].y);
                TestContext.WriteLine($"{w.name}: lowest {low:F3}, screen {screen:F3}");
                Assert.Less(low, screen - 0.02f, w.name + " dangles at least 2 cm below the stowed screen");
            }
        }

        [Test]
        public void ChairPower_LightsTheScreen()
        {
            var batt = Batt();
            bool was = batt.IsOn;
            try
            {
                batt.Set(true, false);
                _arm.SendOut();
                for (int k = 0; k < 108; k++) _arm.Tick(Dt);
                _screen.Tick(Dt);
                Assert.IsTrue(_screen.Live, "BATT on: down, still and live");
                Assert.IsTrue(_screen.Lit, "the tube on");
                batt.Set(false, false);
                _screen.Tick(Dt);
                Assert.IsFalse(_screen.Live, "BATT off: the keys dead");
                Assert.IsFalse(_screen.Lit, "the tube dark");
                var model = _screen.Menu.Model;
                var row = _screen.Menu.CurrentPage.Rows[0];
                int before = model.Get(row);
                _screen.Press(ScreenKey.Row0);
                _screen.Press(ScreenKey.Up);
                Assert.AreEqual(before, model.Get(row), "a key pressed with the battery off changes nothing");
            }
            finally
            {
                batt.Set(was, false);
                _screen.Tick(Dt);
            }
        }

        // Headset check (owner, 2026-12-08): "I cant push the buttons on the screen". The rig's own fingertip,
        // put on a key's cap and pushed 5 mm in, picks that key's row.
        [Test]
        public void Keys_PushedByTheRigsFingertip()
        {
            var rig = _scene.GetRootGameObjects().Select(g => g.GetComponent<Fingertips>()).FirstOrDefault(t => t != null);
            Assert.IsNotNull(rig, "the rig's Fingertips");
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var tip = (Transform)typeof(Fingertips).GetField("right", flags).GetValue(rig);
            Assert.IsNotNull(tip, "the right poke point");
            Vector3 tipWas = tip.position;
            var batt = Batt();
            bool was = batt.IsOn;
            try
            {
                batt.Set(true, false);
                _arm.SendOut();
                for (int k = 0; k < 108; k++) _arm.Tick(Dt);
                _screen.Tick(Dt);
                Assert.IsTrue(_screen.Live, "down, still and live");
                foreach (var which in new[] { ScreenKey.Row2, ScreenKey.Row4 })
                {
                    var key = _screen.Key(which);
                    var cap = (Transform)typeof(PushButton).GetField("cap", flags).GetValue(key);
                    Vector3 top = cap.position, up = cap.parent.up;
                    tip.position = top + up * 0.01f;   // over the cap
                    for (int k = 0; k < 3; k++) key.Tick(Dt);
                    tip.position = top - up * 0.005f;   // 5 mm in
                    for (int k = 0; k < 3; k++) key.Tick(Dt);
                    tip.position = top + up * 0.02f;   // off again
                    for (int k = 0; k < 3; k++) key.Tick(Dt);
                    Assert.AreEqual((int)which, _screen.Menu.Picked, which + " pushed by the fingertip picks its row");
                }
            }
            finally
            {
                tip.position = tipWas;
                batt.Set(was, false);
                _screen.Tick(Dt);
            }
        }

        [Test]
        public void MenuButton_DropsIt_OnlyWithPower()
        {
            var batt = Batt();
            bool was = batt.IsOn;
            try
            {
                batt.Set(false, false);
                _arm.Value = 0f;
                Assert.IsFalse(_call.Press(), "no power: the release does nothing");
                for (int k = 0; k < 144; k++) _arm.Tick(Dt);
                Assert.IsTrue(_arm.IsStowed, "still stowed after 2 s");
                batt.Set(true, false);
                Assert.IsTrue(_call.Press(), "powered: it goes");
                for (int k = 0; k < 86; k++) _arm.Tick(Dt);
                Assert.IsTrue(_arm.IsLatched, "latched down within 1.2 s");
                Assert.IsTrue(_call.Press(), "and again: home");
                for (int k = 0; k < 86; k++) _arm.Tick(Dt);
                Assert.IsTrue(_arm.IsStowed, "home within 1.2 s");
            }
            finally
            {
                batt.Set(was, false);
            }
        }

        [Test]
        public void HandPull_DropsIt_EvenUnpowered_PageDark()
        {
            var batt = Batt();
            bool was = batt.IsOn;
            try
            {
                batt.Set(false, false);
                _arm.Value = 0f;
                Assert.IsTrue(_arm.BeginGrab(Hand.Right, _arm.GripWorld(0f)), "a hand on the pull bar");
                for (int k = 1; k <= 90; k++)
                {
                    _arm.Drag(Hand.Right, _arm.GripWorld(Mathf.Min(1f, k / 60f)));
                    _arm.Tick(Dt);
                }
                _arm.EndGrab(Hand.Right);
                for (int k = 0; k < 36; k++) _arm.Tick(Dt);
                _screen.Tick(Dt);
                Assert.IsTrue(_arm.IsLatched, "the bar is mechanical: it comes down by hand");
                Assert.IsFalse(_screen.Live, "but with no power the keys are dead");
                Assert.IsFalse(_screen.Lit, "and the tube dark");
            }
            finally
            {
                batt.Set(was, false);
            }
        }

        // Headset check (owner, 2026-12-08): "Pulling straight down causes the screen to not open all the way ...
        // It should follow its set path on a pull straight down." Then pushed straight up, it goes home.
        [Test]
        public void HandPull_StraightDown_Latches_StraightUp_Stows()
        {
            _arm.Value = 0f;
            Vector3 start = _arm.GripWorld(0f);
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, start), "a hand on the pull bar");
            for (int k = 1; k <= 140; k++)   // 0.45 m down over ~1.25 s, then held
            {
                _arm.Drag(Hand.Right, start + Vector3.down * Mathf.Min(0.45f, k * 0.005f));
                _arm.Tick(Dt);
            }
            _arm.EndGrab(Hand.Right);
            for (int k = 0; k < 36; k++) _arm.Tick(Dt);
            Assert.IsTrue(_arm.IsLatched, $"a straight pull down latches it (value {_arm.Value:F3})");

            Vector3 low = _arm.GripWorld(1f);
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, low), "the bar again, down");
            for (int k = 1; k <= 140; k++)
            {
                _arm.Drag(Hand.Right, low + Vector3.up * Mathf.Min(0.45f, k * 0.005f));
                _arm.Tick(Dt);
            }
            _arm.EndGrab(Hand.Right);
            for (int k = 0; k < 72; k++) _arm.Tick(Dt);
            Assert.IsTrue(_arm.IsStowed, $"a straight push up stows it (value {_arm.Value:F3})");
        }

        [Test]
        public void Flip_Tick_NoGarbage()
        {
            var batt = Batt();
            bool was = batt.IsOn;
            try
            {
                batt.Set(true, false);
                _arm.Value = 1f;
                foreach (var w in _cables) w.Init();
                void Frame()
                {
                    _arm.Tick(Dt);
                    _screen.Tick(Dt);
                    foreach (var w in _cables) w.Tick(Dt);
                }

                for (int k = 0; k < 72; k++) Frame();
                // As ThrottleLampsTests: the profiler's "GC Allocated In Frame", a 1 KB positive control, the
                // least of three windows.
                using (var gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame"))
                {
                    long start = gc.CurrentValue;
                    var control = new byte[1024];
                    Assert.GreaterOrEqual(gc.CurrentValue - start, 1024, "the counter must see a known 1 KB allocation");
                    System.GC.KeepAlive(control);
                    long least = long.MaxValue;
                    for (int window = 0; window < 3; window++)
                    {
                        long before = gc.CurrentValue;
                        for (int i = 0; i < 300; i++) Frame();
                        least = System.Math.Min(least, gc.CurrentValue - before);
                    }

                    Assert.AreEqual(0, least, "bytes allocated by 300 ticks of the screen and its cables (least of 3 windows)");

                    // The menu button's trips: the call, the arm and the cables allocate nothing on the way. The
                    // screen is left out here: its page swap (standby / menu) rewrites the text once a trip.
                    least = long.MaxValue;
                    for (int window = 0; window < 3; window++)
                    {
                        long before = gc.CurrentValue;
                        _call.Press();
                        for (int i = 0; i < 108; i++)
                        {
                            _arm.Tick(Dt);
                            foreach (var w in _cables) w.Tick(Dt);
                        }

                        least = System.Math.Min(least, gc.CurrentValue - before);
                    }

                    Assert.AreEqual(0, least, "bytes allocated by a menu-button trip (least of 3)");
                }
            }
            finally
            {
                batt.Set(was, false);
            }
        }
    }
}

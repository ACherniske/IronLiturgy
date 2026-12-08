using System;
using System.Collections.Generic;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Grip bindings (pilot chair plan Task 4g): the grips' modelled controls move with the real controller
    /// in the hand that holds them. Sticks: trigger pulls 12 degrees about the grip's X, A/X presses the top
    /// button 0.3 mm, B/Y the side button 1 mm, the thumbstick tilts the hat up to 10 degrees, its click
    /// presses the castle 1 mm. Throttle: X presses the grip button 1.2 mm, each Y press flips the grip
    /// toggle between -20 and +20 (it stays), the thumbstick's left/right turns the thumb knob 180 degrees a
    /// second (it keeps its angle). A press moves along -out (out: origin to the mesh's bounds centre).
    /// Deadzone 0.15. Not held: everything that springs is at rest.
    /// </summary>
    public class GripBindingsTests
    {
        const string Dir = "Assets/_Project/Prefabs/ControlKit/";
        const float Dt = 1f / 72f;

        readonly List<GameObject> _made = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) Object.DestroyImmediate(go);
            _made.Clear();
        }

        GripBindings Make(string prefab)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + prefab + ".prefab");
            Assert.IsNotNull(asset, prefab + " exists");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            _made.Add(go);
            var gb = go.GetComponent<GripBindings>();
            Assert.IsNotNull(gb, "GripBindings on " + prefab);
            return gb;
        }

        // The control as built (the prefab asset, never posed).
        static Transform Rest(string prefab, string path) =>
            AssetDatabase.LoadAssetAtPath<GameObject>(Dir + prefab + ".prefab").transform.Find(path);

        static Vector3 Centre(Transform t) => t.GetComponent<MeshFilter>().sharedMesh.bounds.center;

        // The out axis in the control's parent frame: origin to the mesh's bounds centre.
        static Vector3 OutParent(Transform rest) => (rest.localRotation * Centre(rest)).normalized;

        // The mesh's bounds centre in the control's parent frame.
        static Vector3 CentreInParent(Transform t) => t.localPosition + t.localRotation * Centre(t);

        static void Run(GripBindings gb, GripInputs input, int frames = 1, bool held = true, float dt = Dt)
        {
            for (int i = 0; i < frames; i++) gb.Pose(input, held, dt);
        }

        static void AssertAtRest(Transform t, Transform rest, string what)
        {
            Assert.Less(Vector3.Distance(t.localPosition, rest.localPosition), 1e-5f, what + " position at rest");
            Assert.Less(Quaternion.Angle(t.localRotation, rest.localRotation), 0.01f, what + " rotation at rest");
        }

        static void AssertPressed(Transform t, Transform rest, float travel, string what)
        {
            Vector3 want = rest.localPosition - OutParent(rest) * travel;
            Assert.Less(Vector3.Distance(t.localPosition, want), 1e-6f,
                what + " pressed " + travel + " along -out: got " + (t.localPosition - rest.localPosition).ToString("F5"));
            Assert.Less(Quaternion.Angle(t.localRotation, rest.localRotation), 0.01f, what + " does not turn");
        }

        static GripInputs Full() => new GripInputs
            { Trigger = 1f, Primary = true, Secondary = true, StickClick = true, Stick = new Vector2(1f, 1f) };

        [Test]
        public void Stick_TriggerPull_SwingsTheTriggerBackByItsTravel()
        {
            foreach (var side in new[] { "Kit_Stick_R", "Kit_Stick_L" })
            {
                var gb = Make(side);
                Transform t = gb.transform.Find("Model/Grip/Trigger");
                Transform rest = Rest(side, "Model/Grip/Trigger");

                Run(gb, new GripInputs { Trigger = 1f });
                Quaternion turn = t.localRotation * Quaternion.Inverse(rest.localRotation);
                turn.ToAngleAxis(out float deg, out Vector3 axis);
                Assert.AreEqual(12f, deg, 0.05f, side + " trigger at full pull");
                Assert.Greater(Mathf.Abs(Vector3.Dot(axis, Vector3.right)), 0.999f, side + " about the grip's X");
                Assert.Less(Vector3.Distance(t.localPosition, rest.localPosition), 1e-6f, side + " turns about its origin");
                Assert.Less(CentreInParent(t).z, CentreInParent(rest).z - 1e-4f, side + " swings back toward the grip");

                Run(gb, new GripInputs { Trigger = 0.5f });
                Assert.AreEqual(6f, Quaternion.Angle(t.localRotation, rest.localRotation), 0.05f, side + " half pull");
            }
        }

        [Test]
        public void Stick_Primary_PressesTheButton()
        {
            foreach (var side in new[] { "Kit_Stick_R", "Kit_Stick_L" })
            {
                var gb = Make(side);
                Run(gb, new GripInputs { Primary = true });
                AssertPressed(gb.transform.Find("Model/Grip/Button"), Rest(side, "Model/Grip/Button"), 0.0003f, side + " Button");
                AssertAtRest(gb.transform.Find("Model/Grip/Side"), Rest(side, "Model/Grip/Side"), side + " Side (A/X only)");

                Run(gb, new GripInputs { Secondary = true });
                AssertPressed(gb.transform.Find("Model/Grip/Side"), Rest(side, "Model/Grip/Side"), 0.0010f, side + " Side");
                AssertAtRest(gb.transform.Find("Model/Grip/Button"), Rest(side, "Model/Grip/Button"), side + " Button let up");

                Run(gb, new GripInputs { StickClick = true });
                AssertPressed(gb.transform.Find("Model/Grip/Castle"), Rest(side, "Model/Grip/Castle"), 0.0010f, side + " Castle");
            }
        }

        [Test]
        public void Stick_Thumbstick_TiltsTheHat()
        {
            foreach (var side in new[] { "Kit_Stick_R", "Kit_Stick_L" })
            {
                var gb = Make(side);
                Transform t = gb.transform.Find("Model/Grip/Hat");
                Transform rest = Rest(side, "Model/Grip/Hat");
                Vector3 c0 = CentreInParent(rest);

                Run(gb, new GripInputs { Stick = new Vector2(0f, 1f) });
                Assert.AreEqual(10f, Quaternion.Angle(t.localRotation, rest.localRotation), 0.05f, side + " forward: 10 degrees");
                Vector3 d = CentreInParent(t) - c0;
                Assert.Greater(d.z, 0f, side + " forward tilts toward +Z");
                Assert.Less(Mathf.Abs(d.x), Mathf.Abs(d.z) * 0.2f, side + " forward: hardly sideways");
                Assert.Less(Vector3.Distance(t.localPosition, rest.localPosition), 1e-6f, side + " tilts about its origin");

                Run(gb, new GripInputs { Stick = new Vector2(1f, 0f) });
                d = CentreInParent(t) - c0;
                Assert.Greater(d.x, 0f, side + " right tilts toward +X");
                Assert.Less(Mathf.Abs(d.z), Mathf.Abs(d.x) * 0.2f, side + " right: hardly forward");

                Run(gb, new GripInputs { Stick = new Vector2(1f, 1f) });
                Assert.AreEqual(10f, Quaternion.Angle(t.localRotation, rest.localRotation), 0.05f,
                    side + " a corner: 10 degrees in all, the stick clamped to its circle");
            }
        }

        [Test]
        public void Throttle_X_PressesGripButton()
        {
            var gb = Make("Kit_Throttle");
            Run(gb, new GripInputs { Primary = true });
            AssertPressed(gb.transform.Find("Model/Lever/GripButton"), Rest("Kit_Throttle", "Model/Lever/GripButton"), 0.0012f, "GripButton");
        }

        [Test]
        public void GripToggle_FlipsOncePerPress()
        {
            var gb = Make("Kit_Throttle");
            Transform t = gb.transform.Find("Model/Lever/GripToggle");
            Quaternion rest = Rest("Kit_Throttle", "Model/Lever/GripToggle").localRotation;
            Quaternion down = rest * Quaternion.AngleAxis(-20f, Vector3.right);
            Quaternion up = rest * Quaternion.AngleAxis(20f, Vector3.right);

            Run(gb, new GripInputs());
            Assert.Less(Quaternion.Angle(t.localRotation, down), 0.01f, "starts at -20 about its X");
            Assert.IsFalse(gb.ToggleOn, "starts off");

            Run(gb, new GripInputs { Secondary = true }, 10);
            Assert.Less(Quaternion.Angle(t.localRotation, up), 0.01f, "one press held 10 frames: +20, once");
            Assert.IsTrue(gb.ToggleOn, "on");

            Run(gb, new GripInputs());
            Run(gb, new GripInputs { Secondary = true });
            Assert.Less(Quaternion.Angle(t.localRotation, down), 0.01f, "the next press: back to -20");
            Assert.IsFalse(gb.ToggleOn, "off");
        }

        [Test]
        public void ThumbKnob_TurnsWithTheStick_AndKeepsItsAngle()
        {
            var gb = Make("Kit_Throttle");
            Transform t = gb.transform.Find("Model/Lever/ThumbKnob");
            Transform rest = Rest("Kit_Throttle", "Model/Lever/ThumbKnob");
            Quaternion want = Quaternion.AngleAxis(90f, OutParent(rest)) * rest.localRotation;

            Run(gb, new GripInputs { Stick = new Vector2(1f, 0f) }, 36, dt: 0.5f / 36f);
            Assert.Less(Quaternion.Angle(t.localRotation, want), 1f, "full right for 0.5 s: 90 degrees about out");
            Assert.Less(Vector3.Distance(t.localPosition, rest.localPosition), 1e-6f, "spins about its origin");

            Run(gb, new GripInputs(), 10);
            Assert.Less(Quaternion.Angle(t.localRotation, want), 1f, "centred: keeps its angle");

            Run(gb, new GripInputs { Stick = new Vector2(0f, 1f) }, 36, dt: 0.5f / 36f);
            Assert.Less(Quaternion.Angle(t.localRotation, want), 1f, "forward/back does not turn it");
        }

        [Test]
        public void Deadzone_MovesNothing()
        {
            var stick = Make("Kit_Stick_R");
            Run(stick, new GripInputs { Stick = new Vector2(0.1f, 0.1f) }, 10);
            AssertAtRest(stick.transform.Find("Model/Grip/Hat"), Rest("Kit_Stick_R", "Model/Grip/Hat"), "Hat inside the deadzone");

            var throttle = Make("Kit_Throttle");
            Run(throttle, new GripInputs { Stick = new Vector2(0.1f, 0.1f) }, 72);
            AssertAtRest(throttle.transform.Find("Model/Lever/ThumbKnob"), Rest("Kit_Throttle", "Model/Lever/ThumbKnob"), "knob inside the deadzone");
        }

        [Test]
        public void LetGo_RestsEverything_SameFrame()
        {
            var stick = Make("Kit_Stick_R");
            Run(stick, Full(), 10);
            Run(stick, Full(), 1, held: false);
            foreach (var n in new[] { "Trigger", "Button", "Side", "Hat", "Castle" })
                AssertAtRest(stick.transform.Find("Model/Grip/" + n), Rest("Kit_Stick_R", "Model/Grip/" + n), "let go: " + n);

            var throttle = Make("Kit_Throttle");
            Run(throttle, Full(), 10);
            Run(throttle, Full(), 1, held: false);
            AssertAtRest(throttle.transform.Find("Model/Lever/GripButton"), Rest("Kit_Throttle", "Model/Lever/GripButton"), "let go: GripButton");
            Quaternion up = Rest("Kit_Throttle", "Model/Lever/GripToggle").localRotation * Quaternion.AngleAxis(20f, Vector3.right);
            Assert.Less(Quaternion.Angle(throttle.transform.Find("Model/Lever/GripToggle").localRotation, up), 0.01f,
                "let go: the toggle stays where flipped");
            Assert.IsTrue(throttle.ToggleOn, "still on");
        }

        [Test]
        public void NotHeld_InputsDoNothing()
        {
            var stick = Make("Kit_Stick_L");
            Run(stick, Full(), 10, held: false);
            foreach (var n in new[] { "Trigger", "Button", "Side", "Hat", "Castle" })
                AssertAtRest(stick.transform.Find("Model/Grip/" + n), Rest("Kit_Stick_L", "Model/Grip/" + n), "not held: " + n);

            var throttle = Make("Kit_Throttle");
            Run(throttle, Full(), 72, held: false);
            AssertAtRest(throttle.transform.Find("Model/Lever/GripButton"), Rest("Kit_Throttle", "Model/Lever/GripButton"), "not held: GripButton");
            AssertAtRest(throttle.transform.Find("Model/Lever/ThumbKnob"), Rest("Kit_Throttle", "Model/Lever/ThumbKnob"), "not held: ThumbKnob");
            Assert.IsFalse(throttle.ToggleOn, "not held: the toggle never flips");

            // Grabbed with Y already down: no press seen, no flip.
            Run(throttle, new GripInputs { Secondary = true }, 3);
            Assert.IsFalse(throttle.ToggleOn, "grabbed with Y down: no flip until Y is pressed again");
        }

        [Test]
        public void Bindings_ReadTheGripsMap_OnTheirOwnHand()
        {
            var stickRows = new (string, GripMotion, GripInput, float)[]
            {
                ("Model/Grip/Trigger", GripMotion.Pull, GripInput.Trigger, 12f),
                ("Model/Grip/Button", GripMotion.Press, GripInput.Primary, 0.0003f),
                ("Model/Grip/Side", GripMotion.Press, GripInput.Secondary, 0.0010f),
                ("Model/Grip/Hat", GripMotion.Tilt, GripInput.Stick, 10f),
                ("Model/Grip/Castle", GripMotion.Press, GripInput.StickClick, 0.0010f),
            };
            var throttleRows = new (string, GripMotion, GripInput, float)[]
            {
                ("Model/Lever/GripButton", GripMotion.Press, GripInput.Primary, 0.0012f),
                ("Model/Lever/GripToggle", GripMotion.Flip, GripInput.Secondary, 20f),
                ("Model/Lever/ThumbKnob", GripMotion.Spin, GripInput.StickX, 180f),
            };

            foreach (var (prefab, hand, suffix, rows) in new[]
                     {
                         ("Kit_Stick_R", "{RightHand}", "R", stickRows),
                         ("Kit_Stick_L", "{LeftHand}", "L", stickRows),
                         ("Kit_Throttle", "{LeftHand}", "L", throttleRows),
                     })
            {
                var gb = Make(prefab);
                var so = new SerializedObject(gb);
                foreach (var (field, action) in new[]
                         {
                             ("trigger", "Trigger"), ("primary", "Primary"), ("secondary", "Secondary"),
                             ("stick", "Stick"), ("stickClick", "StickClick"),
                         })
                {
                    var r = so.FindProperty(field).objectReferenceValue as InputActionReference;
                    Assert.IsNotNull(r, prefab + "." + field + " set");
                    Assert.AreEqual("Grips", r.action.actionMap.name, prefab + "." + field + " in the Grips map");
                    Assert.AreEqual(action + suffix, r.action.name, prefab + "." + field);
                    Assert.AreEqual(1, r.action.bindings.Count, prefab + "." + field + " one binding");
                    StringAssert.Contains(hand, r.action.bindings[0].path, prefab + "." + field + " reads its own hand");
                }

                var holder = so.FindProperty("holder").objectReferenceValue;
                if (prefab == "Kit_Throttle") Assert.AreSame(gb.GetComponent<KitLever>(), holder, prefab + " holder");
                else Assert.AreSame(gb.GetComponent<AimStick>(), holder, prefab + " holder");

                var list = so.FindProperty("bindings");
                Assert.AreEqual(rows.Length, list.arraySize, prefab + " binding count");
                for (int i = 0; i < rows.Length; i++)
                {
                    var (path, motion, input, amount) = rows[i];
                    var b = list.GetArrayElementAtIndex(i);
                    Assert.AreSame(gb.transform.Find(path), b.FindPropertyRelative("control").objectReferenceValue, prefab + " row " + i + " control");
                    Assert.AreEqual((int)motion, b.FindPropertyRelative("motion").enumValueIndex, prefab + " " + path + " motion");
                    Assert.AreEqual((int)input, b.FindPropertyRelative("input").enumValueIndex, prefab + " " + path + " input");
                    Assert.AreEqual(amount, b.FindPropertyRelative("amount").floatValue, 1e-6f, prefab + " " + path + " amount");
                }
            }
        }

        [Test]
        public void Pose_AllocatesNothing()
        {
            var stick = Make("Kit_Stick_R");
            var throttle = Make("Kit_Throttle");
            var full = Full();
            var none = new GripInputs();
            for (int i = 0; i < 10; i++)
            {
                stick.Pose(full, true, Dt);
                throttle.Pose(full, true, Dt);
                throttle.Pose(none, false, Dt);
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 500; i++)
            {
                var input = (i & 1) == 0 ? full : none;
                stick.Pose(input, i % 3 != 0, Dt);
                throttle.Pose(input, i % 3 != 0, Dt);
            }

            Assert.AreEqual(before, GC.GetAllocatedBytesForCurrentThread(), "Pose allocates nothing");
        }
    }
}

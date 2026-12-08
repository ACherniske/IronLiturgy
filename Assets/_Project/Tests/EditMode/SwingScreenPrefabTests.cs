using System.Collections.Generic;
using System.Reflection;
using IronLiturgy.Mech;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The settings screen in the cockpit (settings screen, Tasks 8 and 10): the swing-arm unit hangs off the torso
    /// on the left wall below the sill, never under Cabin; only its handles grab; wherever a hand puts it, it clears the
    /// move stick, the gear lever, the knees and the wall-side parts it sits among; pulled out to spot A it is in reach
    /// and faces the seated eye; the mech's CockpitSettings drives every target and feeds the screen.
    /// </summary>
    public class SwingScreenPrefabTests
    {
        const string PrefabPath = "Assets/_Project/Prefabs/Mech.prefab";
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const float Slack = 0.002f;   // bounds may touch (the bracket sits on the wall and the console)

        GameObject _root;
        Transform _cockpit;
        Transform _cabin;
        Transform _unit;
        SwingArm _arm;

        [SetUp]
        public void SetUp()
        {
            _root = PrefabUtility.LoadPrefabContents(PrefabPath);
            _cockpit = _root.transform.Find("Body/Hips/Torso/Cockpit");
            _cabin = _cockpit.Find("Cabin");
            _unit = _cockpit.Find("SwingScreen");
            _arm = _unit != null ? _unit.GetComponent<SwingArm>() : null;
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) PrefabUtility.UnloadPrefabContents(_root);
        }

        static Bounds Union(Transform t)
        {
            Bounds b = default;
            bool any = false;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponent<TMP_Text>() != null) continue;
                if (!any) b = r.bounds;
                else b.Encapsulate(r.bounds);
                any = true;
            }
            Assert.IsTrue(any, t.name + " has renderers");
            return b;
        }

        static bool Overlap(Bounds a, Bounds b) =>
            a.min.x < b.max.x - Slack && a.max.x > b.min.x + Slack &&
            a.min.y < b.max.y - Slack && a.max.y > b.min.y + Slack &&
            a.min.z < b.max.z - Slack && a.max.z > b.min.z + Slack;

        [Test]
        public void SwingScreen_NotUnderCabin()
        {
            Assert.IsNotNull(_unit, "Cockpit/SwingScreen");
            Assert.IsNotNull(_arm, "SwingArm on the unit");
            Assert.IsNotNull(_unit.GetComponent<SettingsScreen>(), "SettingsScreen on the unit");
            Assert.IsTrue(_unit.IsChildOf(_root.transform.Find("Body/Hips/Torso")), "rides the torso");
            Assert.IsFalse(_unit.IsChildOf(_cabin), "must not ride the cabin jolt");
            Assert.AreEqual("Assets/_Project/Prefabs/ControlKit/Kit_SwingScreen.prefab",
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(_unit.gameObject), "an instance of the kit unit");
        }

        [Test]
        public void SwingScreen_NoMeshColliders_HandleOnly()
        {
            Assert.IsEmpty(_unit.GetComponentsInChildren<MeshCollider>(true));
            Assert.AreEqual(2, _arm.colliders.Count, "two grab volumes (Task 9: a handle on each edge)");
            Assert.AreEqual("Grip", _arm.colliders[0].name, "the right handle");
            Assert.AreEqual("GripL", _arm.colliders[1].name, "the left handle");
            foreach (var c in _unit.GetComponentsInChildren<Collider>(true))
                Assert.IsTrue(_arm.colliders.Contains(c), "no other collider: " + c.name);
        }

        // The move stick, the gear lever, the knees and the wall-side parts the unit sits among (Task 8's sweep).
        List<(string, Bounds)> Obstacles()
        {
            var seat = _cabin.Find("Seat");
            float seatTop = Union(seat).max.y;
            var size = new Vector3(0.35f, 0.25f, 0.35f);
            return new List<(string, Bounds)>
            {
                ("move stick", Union(_cockpit.Find("MoveStick"))),
                ("gear lever", Union(_cockpit.Find("Throttle"))),
                ("left knee", new Bounds(new Vector3(seat.position.x - 0.15f, seatTop - 0.1f, seat.position.z + 0.45f), size)),
                ("right knee", new Bounds(new Vector3(seat.position.x + 0.15f, seatTop - 0.1f, seat.position.z + 0.45f), size)),
                ("left wall", Union(_cabin.Find("Wall_L"))),
                ("left console", Union(_cabin.Find("Console_L"))),
                ("front panel", Union(_cabin.Find("FrontPanel"))),
                ("cell bracket", Union(_cockpit.Find("CellBracket"))),
                ("start-up panel", Union(_cockpit.Find("StartupPanel"))),
            };
        }

        List<MeshRenderer> Parts()
        {
            var parts = new List<MeshRenderer>();
            foreach (var r in _unit.GetComponentsInChildren<MeshRenderer>(true))
                if (r.GetComponent<TMP_Text>() == null) parts.Add(r);
            Assert.Greater(parts.Count, 5);
            return parts;
        }

        [Test]
        public void FreeArm_KeepOutWired()
        {
            // The re-layout re-points these to open spot B (owner, Task 9): they must be scene references.
            var keepOut = (Transform[])typeof(SwingArm).GetField("keepOut", F).GetValue(_arm);
            foreach (var t in new[] { _cockpit.Find("MoveStick"), _cockpit.Find("Throttle"), _cabin.Find("Wall_L"), _cabin.Find("Console_L"),
                         _cabin.Find("FrontPanel"), _cockpit.Find("CellBracket"), _cockpit.Find("StartupPanel") })
                CollectionAssert.Contains(keepOut, t, t.name + " kept out");
            Assert.AreSame(_cabin.Find("Seat"), typeof(SwingArm).GetField("seat", F).GetValue(_arm), "the knees, from the seat");
            Assert.AreSame(_cockpit.Find("PilotEyePoint"), typeof(SwingArm).GetField("eyePoint", F).GetValue(_arm), "the eye point");
            var head = (Transform)typeof(SwingArm).GetField("head", F).GetValue(_arm);
            Assert.IsNotNull(head != null ? head.GetComponent<Camera>() : null, "the head: the XR camera");

            // The stick and the lever keep out their handles' whole travel: the volume holds the handle tilted
            // to each end of its own maxAngle about upright (a coarser check than the builder's 5-deg sweep).
            foreach (var (name, roll) in new[] { ("MoveStick", true), ("Throttle", false) })
            {
                var ctl = _cockpit.Find(name);
                float max = float.NaN;
                foreach (var mb in ctl.GetComponents<MonoBehaviour>())
                {
                    var prop = new SerializedObject(mb).FindProperty("maxAngle");
                    if (prop != null) max = prop.floatValue;
                }
                Assert.IsFalse(float.IsNaN(max), name + ": its travel (maxAngle)");
                var vol = ctl.GetComponent<KeepOutVolume>();
                Assert.IsNotNull(vol, name + ": a keep-out volume");
                var h = ctl.Find("Handle");
                var rest = h.localRotation;
                try
                {
                    foreach (float p in new[] { -max, 0f, max })
                    foreach (float r in roll ? new[] { -max, 0f, max } : new[] { 0f })
                    {
                        h.localRotation = Quaternion.Euler(p, 0f, r);
                        foreach (var mr in ctl.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            if (mr.GetComponent<TMPro.TMP_Text>() != null) continue;
                            var c = ctl.InverseTransformPoint(mr.bounds.center);
                            Assert.IsTrue(vol.Box.Contains(c), $"{name} at ({p}, {r}): {mr.name} inside the volume");
                        }
                    }
                }
                finally
                {
                    h.localRotation = rest;
                }
            }
        }

        [Test]
        public void FreeArm_DenseGrid_ClearsSticksAndKnees()
        {
            // A hand sweeps the arm's whole reach every 3 cm (and the lift with it): at no frame does any part of
            // the unit overlap the sticks, the knees or the wall-side parts.
            var obstacles = Obstacles();
            var parts = Parts();
            var bracket = _unit.Find("Bracket");
            var screen = _unit.Find("Bracket/Upper/Lift/ForeMount/Fore/Yoke/Screen");
            var grip = (Vector3)typeof(SwingArm).GetField("handle", F).GetValue(_arm);
            _arm.Value = 1f;
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, screen.TransformPoint(grip)));

            int ticks = 0;
            float travelled = 0f;
            Vector3 last = screen.TransformPoint(grip);
            bool flipY = false, flipZ = false;
            for (float x = -0.05f; x <= 0.56f; x += 0.03f)
            {
                flipY = !flipY;
                for (int iy = 0; iy <= 16; iy++)
                {
                    float y = flipY ? -0.10f + iy * 0.03f : 0.38f - iy * 0.03f;
                    flipZ = !flipZ;
                    for (int iz = 0; iz <= 32; iz++)
                    {
                        float z = flipZ ? -0.46f + iz * 0.03f : 0.50f - iz * 0.03f;
                        var was = _arm.Joints;
                        _arm.Drag(Hand.Right, bracket.TransformPoint(new Vector3(x, y, z)));
                        _arm.Tick(1f / 60f);
                        ticks++;
                        var now = _arm.Joints;
                        float turn = Mathf.Max(Mathf.Max(Mathf.Abs(Mathf.DeltaAngle(was.Shoulder, now.Shoulder)), Mathf.Abs(was.Lift - now.Lift)),
                            Mathf.Max(Mathf.Max(Mathf.Abs(Mathf.DeltaAngle(was.Elbow, now.Elbow)), Mathf.Abs(Mathf.DeltaAngle(was.ScreenYaw, now.ScreenYaw))),
                                Mathf.Abs(was.Tilt - now.Tilt)));
                        if (turn > _arm.MaxJointSpeed / 60f + 0.01f)
                            Assert.Fail($"tick {ticks}, hand ({x:F2}, {y:F2}, {z:F2}): a joint jumped {turn:F1} deg ({was} -> {now})");
                        foreach (var r in parts)
                        foreach (var (name, box) in obstacles)
                            if (Overlap(r.bounds, box))
                                Assert.Fail($"tick {ticks}, hand ({x:F2}, {y:F2}, {z:F2}): {r.name} runs into the {name}");
                        Vector3 g = screen.TransformPoint(grip);
                        travelled += Vector3.Distance(last, g);
                        last = g;
                    }
                }
            }

            Assert.Greater(ticks, 10000, "a dense sweep");
            // Most of the swept space is out of reach or blocked in this cabin (the grip can't move ~83% of the
            // ticks), and the joints' cap holds it back near the fold: ~13 m (76 m uncapped, mostly whipping).
            Assert.Greater(travelled, 10f, "the arm went all over");
        }

        [Test]
        public void SpotA_PulledOutByHand_FacesTheEye_AndBackHome()
        {
            // The owner's spot A (Task 9 ruling): a hand takes the stowed handle and pulls it to where the out
            // pose has it. It gets there, in reach, facing the seated eye.
            var screen = _unit.Find("Bracket/Upper/Lift/ForeMount/Fore/Yoke/Screen");
            var grip = (Vector3)typeof(SwingArm).GetField("handle", F).GetValue(_arm);
            _arm.Value = 1f;
            Vector3 spotA = screen.TransformPoint(grip);
            _arm.Value = 0f;
            Vector3 home = screen.TransformPoint(grip);
            Assert.IsTrue(_arm.IsStowed);

            var obstacles = Obstacles();
            var parts = Parts();
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, home));
            // Out from the wall first, then up and over to the spot (as a hand would).
            Vector3 outward = home + (spotA - home).x * Vector3.right;
            for (int k = 1; k <= 180; k++)
            {
                Vector3 hand = k <= 60 ? Vector3.Lerp(home, outward, k / 60f) : Vector3.Lerp(outward, spotA, Mathf.Min(1f, (k - 60) / 60f));
                _arm.Drag(Hand.Right, hand);
                _arm.Tick(1f / 60f);
                foreach (var r in parts)
                foreach (var (name, box) in obstacles)
                    Assert.IsFalse(Overlap(r.bounds, box), $"frame {k}: {r.name} runs into the {name}");
            }

            _arm.EndGrab(Hand.Right);
            for (int k = 0; k < 30; k++) _arm.Tick(1f / 60f);
            Assert.LessOrEqual(Vector3.Distance(spotA, screen.TransformPoint(grip)), 0.01f, "the handle where the hand left it");
            Assert.IsTrue(_arm.IsOut && _arm.IsStill, "out and still");

            var eye = _cockpit.Find("PilotEyePoint").position;
            var chest = eye - new Vector3(0f, 0.35f, 0f);
            var display = screen.Find("Display");
            Vector3 centre = display.GetComponent<Renderer>().bounds.center;
            Assert.LessOrEqual(Vector3.Distance(centre, chest), 0.70f, "in reach of the seated pilot");
            Vector3 face = -display.Find("Line0").forward;   // the text reads from its -Z side
            Assert.LessOrEqual(Vector3.Angle(face, eye - centre), 6f, "faces the seated eye");

            // And back: the hand takes it straight home and lets go near it. (Lowering from A puts the screen's
            // back edge over the wall top: the yoke must give, or it sticks up there.)
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, spotA));
            for (int k = 1; k <= 90; k++)
            {
                _arm.Drag(Hand.Right, Vector3.Lerp(spotA, home, Mathf.Min(1f, k / 60f)));
                _arm.Tick(1f / 60f);
                foreach (var r in parts)
                foreach (var (name, box) in obstacles)
                    Assert.IsFalse(Overlap(r.bounds, box), $"on the way home, frame {k}: {r.name} runs into the {name}");
            }

            Assert.LessOrEqual(Vector3.Distance(home, screen.TransformPoint(grip)), _arm.HomeRadius, "near home");
            _arm.EndGrab(Hand.Right);
            for (int k = 0; k < 40; k++) _arm.Tick(1f / 60f);
            Assert.IsTrue(_arm.IsStowed, "and home it goes");
        }

        [TestCase(72, "up")]
        [TestCase(72, "near")]
        [TestCase(120, "up")]
        [TestCase(600, "up")]
        [TestCase(600, "near")]
        [TestCase(1000, "up")]
        [TestCase(1000, "near")]
        public void SpotA_AwayAndBack_ThenHome_AtAnyFrameRate(int hz, string away)
        {
            // Task 13 (owner rulings 2026-12-06): the same hand, the same seconds, at any frame rate. Above 240 Hz the
            // arm saves the time up and steps 240 times a second: at the exact stowed fold the solver answers 6 deg
            // off the pose, and at 700 Hz and up (a cap under 0.5 deg a frame) the arm never left it.
            AwayAndBack(hz, away);
        }

        [TestCase("up")]
        [TestCase("near")]
        public void SpotA_AwayAndBack_ThenHome_EveryFrameAt600Hz(string away)
        {
            // Task 13: with the arm stepping every frame at 600 Hz (0.6 deg a frame), two things stalled it. A refused
            // step was cut by a fixed 1/8, still over the cap near the fold, every frame (the "up" route's way home);
            // and the yoke's big give ran 30 frames, 18 deg, before it cleared, then planned again, for good (the
            // "near" route's way home). Now the cut is by the overshoot and the give runs 0.4 s.
            _arm.MinStepSeconds = 0f;
            AwayAndBack(600, away);
        }

        // Out to A, away (up toward the lift's top, or 12 cm toward the chest) and back to A: the yoke is left turned
        // well round (yaw about -78, tilt 14), and the way home needs a big give (the screen's back edge over the
        // wall top).
        void AwayAndBack(int hz, string away)
        {
            float dt = 1f / hz;
            var screen = _unit.Find("Bracket/Upper/Lift/ForeMount/Fore/Yoke/Screen");
            var grip = (Vector3)typeof(SwingArm).GetField("handle", F).GetValue(_arm);
            Vector3 Grip() => screen.TransformPoint(grip);
            Vector3 home = Grip();
            Vector3 spotA = _arm.GripWorld(1f);
            Vector3 outward = home + _cockpit.right * Vector3.Dot(spotA - home, _cockpit.right);
            var chest = _cockpit.Find("PilotEyePoint").position - new Vector3(0f, 0.35f, 0f);
            Vector3 there = away == "up" ? spotA + _cockpit.up * 0.10f : spotA + (chest - spotA).normalized * 0.12f;

            // A hand along the points over 1.2 s, held till 1.7 s, let go, 0.5 s to settle.
            void Carry(params Vector3[] pts)
            {
                Assert.IsTrue(_arm.BeginGrab(Hand.Right, Grip()));
                for (float t = 0f; t < 1.7f; t += dt)
                {
                    float u = Mathf.Clamp01(t / 1.2f) * (pts.Length - 1);
                    int i = Mathf.Min((int)u, pts.Length - 2);
                    _arm.Drag(Hand.Right, Vector3.Lerp(pts[i], pts[i + 1], u - i));
                    _arm.Tick(dt);
                }

                _arm.EndGrab(Hand.Right);
                for (float t = 0f; t < 0.5f; t += dt) _arm.Tick(dt);
            }

            Carry(home, outward, spotA);
            Assert.LessOrEqual(Vector3.Distance(spotA, Grip()), 0.01f, $"out at A at {hz} Hz");
            Carry(Grip(), there);
            Carry(Grip(), spotA);
            Assert.LessOrEqual(Vector3.Distance(spotA, Grip()), 0.01f, $"back at A at {hz} Hz");
            Carry(Grip(), home);
            Assert.IsTrue(_arm.IsStowed, $"home at {hz} Hz ({Vector3.Distance(home, Grip()):F3} m from it)");
        }

        [Test]
        public void ReachZone_CoversChestHeight()
        {
            // Task 13 (plan; owner ruling 2026-12-06): a hand can bring the face nearer than spot A (0.66 m). A hand
            // sweeps the reach every 4 cm: somewhere the arm gets to, with every part clear, the face is within
            // 0.55 m of the chest point (eye - 0.35 m) and turned to the eye within 20 deg.
            var obstacles = Obstacles();
            var parts = Parts();
            var bracket = _unit.Find("Bracket");
            var screen = _unit.Find("Bracket/Upper/Lift/ForeMount/Fore/Yoke/Screen");
            var display = screen.Find("Display");
            var grip = (Vector3)typeof(SwingArm).GetField("handle", F).GetValue(_arm);
            var eye = _cockpit.Find("PilotEyePoint").position;
            var chest = eye - new Vector3(0f, 0.35f, 0f);
            _arm.Value = 1f;
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, screen.TransformPoint(grip)));

            float nearest = float.PositiveInfinity;
            bool flipY = false, flipZ = false;
            for (float x = -0.05f; x <= 0.56f; x += 0.04f)
            {
                flipY = !flipY;
                for (int iy = 0; iy <= 12; iy++)
                {
                    float y = flipY ? -0.10f + iy * 0.04f : 0.38f - iy * 0.04f;
                    flipZ = !flipZ;
                    for (int iz = 0; iz <= 24; iz++)
                    {
                        float z = flipZ ? -0.46f + iz * 0.04f : 0.50f - iz * 0.04f;
                        _arm.Drag(Hand.Right, bracket.TransformPoint(new Vector3(x, y, z)));
                        _arm.Tick(1f / 60f);
                        Vector3 centre = display.GetComponent<Renderer>().bounds.center;
                        if (Vector3.Angle(-display.Find("Line0").forward, eye - centre) > 20f) continue;
                        bool clear = true;
                        foreach (var r in parts)
                        foreach (var (_, box) in obstacles)
                            clear &= !Overlap(r.bounds, box);
                        if (clear) nearest = Mathf.Min(nearest, Vector3.Distance(centre, chest));
                    }
                }
            }

            Assert.LessOrEqual(nearest, 0.55f, "the nearest clear face turned to the eye, from the chest (m)");
        }

        [Test]
        public void Keys_HaveTheRigsFingertips_ArmHasTheHaptics()
        {
            // The kit's keys don't look for fingertips themselves: unwired, no poke ever reaches them.
            var tips = _root.GetComponentInChildren<Fingertips>(true);
            Assert.IsNotNull(tips, "the rig's Fingertips");
            var keys = _unit.GetComponentsInChildren<PushButton>(true);
            Assert.AreEqual(10, keys.Length);
            foreach (var k in keys)
            {
                Assert.AreSame(tips, typeof(PushButton).GetField("fingertips", F).GetValue(k), k.name + " fingertips");
                Assert.AreSame(_root.GetComponent<MechHaptics>(), typeof(PushButton).GetField("haptics", F).GetValue(k), k.name + " haptics");
            }
            Assert.AreSame(_root.GetComponent<MechHaptics>(), typeof(SwingArm).GetField("haptics", F).GetValue(_arm), "the home kick");
        }

        [Test]
        public void Mech_HasCockpitSettings_AllTargetsWired()
        {
            var settings = _root.GetComponent<CockpitSettings>();
            Assert.IsNotNull(settings, "CockpitSettings on the mech root");
            foreach (string field in new[] { "mover", "aim", "gait", "vignette", "seat", "screen" })
            {
                var value = typeof(CockpitSettings).GetField(field, F).GetValue(settings) as Object;
                Assert.IsTrue(value != null, field + " wired");
            }
            Assert.AreSame(_root.GetComponent<MechMover>(), typeof(CockpitSettings).GetField("mover", F).GetValue(settings));
            Assert.AreSame(_root.GetComponent<AimController>(), typeof(CockpitSettings).GetField("aim", F).GetValue(settings));
            Assert.AreSame(_unit.GetComponent<SettingsScreen>(), typeof(CockpitSettings).GetField("screen", F).GetValue(settings));
            Assert.IsFalse((bool)typeof(CockpitSettings).GetField("showcase", F).GetValue(settings), "the pilot's own file");
        }
    }
}

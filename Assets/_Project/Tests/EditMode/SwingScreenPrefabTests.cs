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
    /// on the left wall below the sill, never under Cabin; only its handles grab; along its one path (Task 16) it clears the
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
        public void Controls_KeepOutVolumesHoldTheirTravel()
        {
            // The stick and the lever keep out their handles' whole travel (the arm's placement sweeps check
            // against these): the volume holds the handle tilted to each end of its own maxAngle about upright.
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
        public void ArmPath_ClearsSticksAndKnees()
        {
            // Task 16 (design 13: one fixed path): the whole path, stowed to spot A in 200 steps, keeps every part of
            // the unit clear of the sticks, the knees and the wall-side parts it sits among.
            var obstacles = Obstacles();
            var parts = Parts();
            for (int i = 0; i <= 200; i++)
            {
                _arm.Value = i / 200f;
                foreach (var r in parts)
                foreach (var (name, box) in obstacles)
                    if (Overlap(r.bounds, box))
                        Assert.Fail($"at {i / 200f:F3}: {r.name} runs into the {name}");
            }
        }

        [Test]
        public void SpotA_PulledOutByHand_FacesTheEye_AndBackHome()
        {
            // The owner's spot A (Task 9 ruling) at the path's end: a hand takes the stowed handle and pulls it to
            // where the out pose has it. It latches there, in reach, facing the seated eye; taken back near home and
            // let go, it stows.
            var screen = _unit.Find("Bracket/Upper/Lift/ForeMount/Fore/Yoke/Screen");
            var grip = (Vector3)typeof(SwingArm).GetField("handle", F).GetValue(_arm);
            _arm.Value = 0f;
            Vector3 home = screen.TransformPoint(grip);
            Vector3 spotA = _arm.GripWorld(1f);
            Assert.IsTrue(_arm.IsStowed);

            Assert.IsTrue(_arm.BeginGrab(Hand.Right, home));
            for (int k = 1; k <= 90; k++)
            {
                _arm.Drag(Hand.Right, _arm.GripWorld(Mathf.Min(1f, k / 60f)));
                _arm.Tick(1f / 60f);
            }

            _arm.EndGrab(Hand.Right);
            for (int k = 0; k < 30; k++) _arm.Tick(1f / 60f);
            Assert.IsTrue(_arm.IsLatched, "latched at spot A");
            Assert.LessOrEqual(Vector3.Distance(spotA, screen.TransformPoint(grip)), 0.001f, "the handle at spot A");
            Assert.IsTrue(_arm.IsOut && _arm.IsStill, "out and still");

            var eye = _cockpit.Find("PilotEyePoint").position;
            var chest = eye - new Vector3(0f, 0.35f, 0f);
            var display = screen.Find("Display");
            Vector3 centre = display.GetComponent<Renderer>().bounds.center;
            Assert.LessOrEqual(Vector3.Distance(centre, chest), 0.70f, "in reach of the seated pilot");
            Vector3 face = -display.Find("Line0").forward;   // the text reads from its -Z side
            Assert.LessOrEqual(Vector3.Angle(face, eye - centre), 6f, "faces the seated eye");

            Assert.IsTrue(_arm.BeginGrab(Hand.Right, spotA));
            for (int k = 1; k <= 90; k++)
            {
                _arm.Drag(Hand.Right, _arm.GripWorld(Mathf.Max(0.1f, 1f - k / 60f)));
                _arm.Tick(1f / 60f);
            }

            Assert.AreEqual(0.1f, _arm.Value, 0.01f, "near home");
            _arm.EndGrab(Hand.Right);
            for (int k = 0; k < 40; k++) _arm.Tick(1f / 60f);
            Assert.IsTrue(_arm.IsStowed, "and home it goes");
        }

        [TestCase(72)]
        [TestCase(120)]
        [TestCase(600)]
        [TestCase(1000)]
        public void SpotA_OutAndHome_AtAnyFrameRate(int hz)
        {
            // Task 13 (owner rulings 2026-12-06): the same hand, the same seconds, at any frame rate. Out to A over
            // 1.2 s it latches; back near home and let go, it stows.
            float dt = 1f / hz;
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, _arm.GripWorld(0f)));
            for (float t = 0f; t < 1.7f; t += dt)
            {
                _arm.Drag(Hand.Right, _arm.GripWorld(Mathf.Clamp01(t / 1.2f)));
                _arm.Tick(dt);
            }

            _arm.EndGrab(Hand.Right);
            Assert.IsTrue(_arm.IsLatched, $"out at A at {hz} Hz");
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, _arm.GripWorld(1f)));
            for (float t = 0f; t < 1.7f; t += dt)
            {
                _arm.Drag(Hand.Right, _arm.GripWorld(Mathf.Max(0.05f, 1f - t / 1.2f)));
                _arm.Tick(dt);
            }

            _arm.EndGrab(Hand.Right);
            for (float t = 0f; t < 0.5f; t += dt) _arm.Tick(dt);
            Assert.IsTrue(_arm.IsStowed, $"home at {hz} Hz");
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

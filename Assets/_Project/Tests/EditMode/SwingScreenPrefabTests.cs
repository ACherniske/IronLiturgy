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
    /// The settings screen in the cockpit (settings screen, Task 8): the swing-arm unit hangs off the torso
    /// on the left wall below the sill, never under Cabin; only its handle grabs; its whole path clears the
    /// move stick, the gear lever, the knees and the wall-side parts it sits among; pulled out it is in reach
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

        [Test]
        public void ArmPath_ClearsSticksAndKnees()
        {
            var seat = _cabin.Find("Seat");
            float seatTop = Union(seat).max.y;
            var size = new Vector3(0.35f, 0.25f, 0.35f);
            var obstacles = new List<(string, Bounds)>
            {
                ("move stick", Union(_cockpit.Find("MoveStick"))),
                ("gear lever", Union(_cockpit.Find("Throttle"))),
                ("left knee", new Bounds(new Vector3(seat.position.x - 0.15f, seatTop - 0.1f, seat.position.z + 0.45f), size)),
                ("right knee", new Bounds(new Vector3(seat.position.x + 0.15f, seatTop - 0.1f, seat.position.z + 0.45f), size)),
                // The left-wall parts the unit sits among (Claude's addition: the plan's three plus what it touches).
                ("left wall", Union(_cabin.Find("Wall_L"))),
                ("left console", Union(_cabin.Find("Console_L"))),
                ("front panel", Union(_cabin.Find("FrontPanel"))),
                ("cell bracket", Union(_cockpit.Find("CellBracket"))),
                ("start-up panel", Union(_cockpit.Find("StartupPanel"))),
            };

            var parts = new List<MeshRenderer>();
            foreach (var r in _unit.GetComponentsInChildren<MeshRenderer>(true))
                if (r.GetComponent<TMP_Text>() == null) parts.Add(r);
            Assert.Greater(parts.Count, 5);

            for (int i = 0; i <= 50; i++)
            {
                float t = i / 50f;
                _arm.Value = t;
                foreach (var r in parts)
                foreach (var (name, box) in obstacles)
                    Assert.IsFalse(Overlap(r.bounds, box), $"t = {t:F2}: {r.name} runs into the {name}");
            }
        }

        [Test]
        public void Deployed_InReach()
        {
            _arm.Value = 1f;
            Assert.IsTrue(_arm.IsLatched, "latched at the end");
            var eye = _cockpit.Find("PilotEyePoint").position;
            var chest = eye - new Vector3(0f, 0.35f, 0f);
            var display = _unit.GetComponentInChildren<SettingsScreen>().transform.Find("Bracket/Upper/Lift/ForeMount/Fore/Yoke/Screen/Display");
            Assert.IsNotNull(display, "the tube's face");
            Vector3 centre = display.GetComponent<Renderer>().bounds.center;
            Assert.LessOrEqual(Vector3.Distance(centre, chest), 0.55f, "within easy reach of the chest");

            // The text reads from its -Z side: that is the way the face looks.
            var line = display.Find("Line0");
            Assert.IsNotNull(line, "Display/Line0");
            Vector3 face = -line.forward;
            float off = Vector3.Angle(face, eye - centre);
            Assert.LessOrEqual(off, 20f, "faces the seated eye");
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
            Assert.AreSame(_root.GetComponent<MechHaptics>(), typeof(SwingArm).GetField("haptics", F).GetValue(_arm), "the latch's kick");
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

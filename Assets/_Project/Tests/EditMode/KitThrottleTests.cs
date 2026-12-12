using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// K15, the chair throttle (chair plan Task 4f): Kit_Throttle.prefab, the gear lever as a desk-style
    /// throttle. A KitLever on the root swings Model/Lever 33 degrees each way through four gears, Reverse
    /// [0, 0.20), Stop [0.20, 0.45), Walk [0.45, 0.75), Fast [0.75, 1], starting in Stop, with the gate at
    /// 0.185 turned round: coming back from Stop into Reverse needs a lift. Four lamps, Reverse to Fast,
    /// back to front along the lever's forward; two kit toggles on the panel that nothing listens to yet.
    /// White painted lettering (owner, 2026-12-08): the gears R P 1 2 beside the slot, the friction wheel's
    /// legend, and the toggles named on their plates; the lamps unlettered (the owner: redundant).
    /// </summary>
    public class KitThrottleTests
    {
        const string PrefabPath = "Assets/_Project/Prefabs/ControlKit/Kit_Throttle.prefab";
        static readonly float[] Edges = { 0f, 0.20f, 0.45f, 0.75f };

        GameObject _part;
        KitLever _kit;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath + " exists");
            _part = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            _kit = _part.GetComponent<KitLever>();
            Assert.IsNotNull(_kit, "a KitLever on the root");
        }

        [TearDown]
        public void TearDown()
        {
            if (_part != null) Object.DestroyImmediate(_part);
        }

        Transform Lever() => (Transform)new SerializedObject(_kit).FindProperty("lever").objectReferenceValue;

        // The grip's top, in the root's space, with the lever driven to n (lifted, so the gate never holds it).
        Vector3 GripTopAt(float n)
        {
            _kit.Drive(n, true);
            Transform lever = Lever();
            Vector3 p = _part.transform.InverseTransformPoint(lever.TransformPoint(new Vector3(0f, 0.15f, 0f)));
            _kit.EndDrive();
            return p;
        }

        [Test]
        public void Prefab_IsAGearLever_WithFourGearsAndABackGate()
        {
            var so = new SerializedObject(_kit);
            Assert.AreSame(_part.transform.Find("Model/Lever"), Lever(), "lever is Model/Lever");
            Assert.AreEqual(33f, so.FindProperty("maxAngle").floatValue, 1e-4f, "maxAngle");
            Assert.AreEqual(0.325f, so.FindProperty("start").floatValue, 1e-4f, "start: mid Stop");
            var edges = so.FindProperty("bandEdges");
            Assert.AreEqual(Edges.Length, edges.arraySize, "four gears");
            for (int i = 0; i < Edges.Length; i++)
                Assert.AreEqual(Edges[i], edges.GetArrayElementAtIndex(i).floatValue, 1e-4f, "edge " + i);
            Assert.AreEqual(0.185f, so.FindProperty("gateEdge").floatValue, 1e-4f, "gateEdge");
            Assert.IsTrue(so.FindProperty("gateBack").boolValue, "gateBack: the gate stops the way back into Reverse");
            Assert.AreEqual(1, _kit.Band, "starts in Stop");

            var cockpit = _part.GetComponent<CockpitGrabFilter>();
            Assert.IsNotNull(cockpit, "CockpitGrabFilter on the root");
            CollectionAssert.Contains(_kit.startingSelectFilters, cockpit, "hand-only grabs");
            Assert.AreEqual(1, _kit.colliders.Count, "one grab volume");
            Assert.IsTrue(_kit.colliders[0].transform.IsChildOf(Lever()), "the grab volume swings with the lever");
            Assert.IsNotNull(_part.GetComponent<KitPart>(), "KitPart");
        }

        [Test]
        public void Prefab_HasFourLamps_BackToFront()
        {
            Vector3 forward = GripTopAt(1f) - GripTopAt(0f);
            Assert.Greater(forward.magnitude, 0.05f, "the grip swings");
            forward.Normalize();
            float last = float.NegativeInfinity;
            for (int i = 0; i < 4; i++)
            {
                Transform lamp = _part.transform.Find("Model/Lamp" + i);
                Assert.IsNotNull(lamp, "Model/Lamp" + i);
                var kitLamp = lamp.GetComponent<KitLamp>();
                Assert.IsNotNull(kitLamp, "Lamp" + i + " KitLamp");
                Assert.AreEqual(LampMode.Off, kitLamp.Mode, "Lamp" + i + " starts dark");
                float along = Vector3.Dot(_part.transform.InverseTransformPoint(lamp.position), forward);
                Assert.Greater(along, last + 0.01f, "Lamp" + i + " forward of Lamp" + (i - 1) + " (Reverse at the back)");
                last = along;
            }
        }

        [Test]
        public void Prefab_HasTwoInertToggles()
        {
            Transform toggles = _part.transform.Find("Toggles");
            Assert.IsNotNull(toggles, "Toggles");
            Assert.AreEqual(2, toggles.childCount, "two toggles");
            for (int i = 0; i < 2; i++)
            {
                Transform t = toggles.Find("Toggle" + i);
                Assert.IsNotNull(t, "Toggle" + i);
                Assert.AreEqual("Kit_Toggle", PrefabUtility.GetCorrespondingObjectFromOriginalSource(t.gameObject)?.name, "Toggle" + i + " source (nested: the original)");
                var poke = t.GetComponentInChildren<PokeSwitch>();
                Assert.IsNotNull(poke, "Toggle" + i + " PokeSwitch");
                Assert.AreEqual(0, poke.onChanged.GetPersistentEventCount(), "Toggle" + i + ": nothing listens yet");
                Vector3 p = _part.transform.InverseTransformPoint(t.position);
                Assert.That(p.y, Is.InRange(0.045f, 0.056f), "Toggle" + i + " stands on the panel");
            }
        }

        static TMPro.TextMeshPro Lettering(Transform root, string path)
        {
            Transform t = root.Find(path);
            Assert.IsNotNull(t, path);
            var text = t.GetComponent<TMPro.TextMeshPro>();
            Assert.IsNotNull(text, path + " TextMeshPro");
            Assert.AreEqual(Color.white, text.color, path + " white");
            Vector3 up = root.InverseTransformDirection(t.forward);
            Assert.Less(Vector3.Angle(up, Vector3.down), 1f, path + " lies flat, face up");
            return text;
        }

        [Test]
        public void Prefab_LettersTheGears_BackToFront_BesideTheSlot()
        {
            Vector3 forward = (GripTopAt(1f) - GripTopAt(0f)).normalized;
            string[] words = { "R", "P", "1", "2" };
            float last = float.NegativeInfinity;
            for (int i = 0; i < words.Length; i++)
            {
                var text = Lettering(_part.transform, "Lettering/Gear" + i);
                Assert.AreEqual(words[i], text.text, "Gear" + i);
                Vector3 p = text.transform.localPosition;
                Assert.That(p.y, Is.InRange(0.048f, 0.0495f), "Gear" + i + " on the deck");
                Assert.That(p.x, Is.InRange(-0.034f, 0f), "Gear" + i + " outboard of the slot, inboard of the panel");
                float along = Vector3.Dot(p, forward);
                Assert.Greater(along, last + 0.008f, "Gear" + i + " ahead of Gear" + (i - 1));
                last = along;
            }
        }

        [Test]
        public void Prefab_LettersTheFrictionWheel_NotTheLamps()
        {
            for (int i = 0; i < 4; i++)
                Assert.IsNull(_part.transform.Find("Lettering/Lamp" + i), "Lamp" + i + " unlettered");
            Assert.AreEqual("FRICTION", Lettering(_part.transform, "Lettering/Friction").text);
            Assert.AreEqual("HI", Lettering(_part.transform, "Lettering/FrictionHi").text);
            Assert.AreEqual("LO", Lettering(_part.transform, "Lettering/FrictionLo").text);
        }

        [Test]
        public void Prefab_NamesTheTogglesOnTheirPlates()
        {
            for (int i = 0; i < 2; i++)
            {
                var label = _part.transform.Find("Toggles/Toggle" + i).GetComponentInChildren<TMPro.TextMeshPro>();
                Assert.IsNotNull(label, "Toggle" + i + "'s label");
                Assert.AreEqual(i == 1 ? "FLOODS" : "AUX " + (i + 1), label.text, "Toggle" + i);   // the second: FLOODS (overhead panels plan Task 8)
            }
        }

        // Review finding 1 (2026-12-08): the lever's rest must be the FBX's (leaning TILT back, pivot at its
        // height), not one left from an earlier model.
        [Test]
        public void Prefab_LeverRest_IsTheFbxs()
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/ControlKit/KitThrottle.fbx").transform.Find("Lever");
            var so = new SerializedObject(_kit);
            Quaternion rest = so.FindProperty("leverRest").quaternionValue;
            Vector3 restAt = so.FindProperty("leverRestPosition").vector3Value;
            Assert.Less(Quaternion.Angle(fbx.localRotation, rest), 0.01f, "rest rotation (FBX " + fbx.localEulerAngles + ", rest " + rest.eulerAngles + ")");
            Assert.Less(Vector3.Distance(fbx.localPosition, restAt), 1e-5f, "rest position (FBX " + fbx.localPosition.ToString("F4") + ", rest " + restAt.ToString("F4") + ")");
            _kit.Drive(0.5f, true);
            Assert.Less(Quaternion.Angle(fbx.localRotation, Lever().localRotation), 0.01f, "mid travel is the rest");
            _kit.EndDrive();
        }

        [Test]
        public void EndDrive_InsideAWindow_NoGearChange()
        {
            _kit.Drive(0.6f, false);
            _kit.Drive(0.44f, false);
            Assert.AreEqual(2, _kit.Band, "set-up: Walk");
            int changes = 0;
            System.Action<int> count = _ => changes++;
            _kit.BandChanged += count;
            _kit.EndDrive();
            _kit.BandChanged -= count;
            Assert.AreEqual(2, _kit.Band, "still Walk");
            Assert.AreEqual(0, changes, "no click on the let-go");
        }

        // Headset check (owner, 2026-12-08): "The hitbox for grabbing the throttle is massive, I cant
        // interact with aux 1 or 2". The hand's own near grab reaches 10 cm; the throttle takes a hand only
        // within 3 cm of its grip, so a hand at the AUX toggles doesn't take the lever.
        [Test]
        public void GrabReach_IsTheGripsOwn_NotTheHandsTenCentimetres()
        {
            var filter = _part.GetComponent<CockpitGrabFilter>();
            Assert.AreEqual(0.03f, filter.ReachFor(0.10f), 1e-5f, "a 10 cm hand reaches 3 cm");
            Assert.AreEqual(0.02f, filter.ReachFor(0.02f), 1e-5f, "a smaller hand keeps its own");
            Transform toggle = _part.transform.Find("Toggles/Toggle0");
            var box = (BoxCollider)_kit.colliders[0];
            float gap = Vector3.Distance(toggle.position, box.ClosestPoint(toggle.position));
            Assert.Greater(gap, filter.ReachFor(0.10f) + 0.02f, "a finger on AUX 1 is well out of the throttle's reach (" + gap + " m)");
        }

        // Headset check (owner, 2026-12-08): "The aux switches have a really big hitbox too". The kit
        // toggle's 6 cm touch box spans past its neighbour 44 mm away; on the throttle each box is
        // finger-sized: a fingertip at a bat's tip flicks it, one halfway between the two flicks neither.
        [Test]
        public void AuxToggles_TouchZones_AreFingerSized()
        {
            var pokes = new PokeSwitch[2];
            var tips = new Vector3[2];
            for (int i = 0; i < 2; i++)
            {
                Transform t = _part.transform.Find("Toggles/Toggle" + i);
                pokes[i] = t.GetComponentInChildren<PokeSwitch>();
                Vector3 size = new SerializedObject(pokes[i]).FindProperty("zoneSize").vector3Value;
                Assert.LessOrEqual(Mathf.Max(size.x, Mathf.Max(size.y, size.z)), 0.025f, "Toggle" + i + " zone " + size);
                tips[i] = t.position + _part.transform.up * 0.019f;
            }

            Vector3 between = (tips[0] + tips[1]) / 2f;
            foreach (bool on in new[] { false, true })
                for (int i = 0; i < 2; i++)
                {
                    pokes[i].Set(on, false);
                    Assert.IsTrue(pokes[i].InZone(tips[i]), "Toggle" + i + " (on " + on + "): its own tip");
                    Assert.IsFalse(pokes[i].InZone(between), "Toggle" + i + " (on " + on + "): halfway to its neighbour");
                    Assert.IsFalse(pokes[i].InZone(tips[1 - i]), "Toggle" + i + " (on " + on + "): its neighbour's tip");
                }
        }

        [Test]
        public void Drive_GateLocked_ALiftStillHoldsInStop()
        {
            _kit.GateLocked = true;
            _kit.Drive(0.1f, true);
            Assert.AreEqual(1, _kit.Band, "locked: the lift doesn't open the gate");
            Assert.AreEqual(0.185f, _kit.Normalized, 1e-4f, "held at the gate");
            _kit.EndDrive();
            _kit.GateLocked = false;
            _kit.Drive(0.1f, true);
            Assert.AreEqual(0, _kit.Band, "unlocked: lifted into Reverse");
        }

        [Test]
        public void Drive_BackWithoutLift_HoldsInStop_LiftedEntersReverse()
        {
            _kit.Drive(0.1f, false);
            Assert.AreEqual(1, _kit.Band, "held at the gate: still Stop");
            Assert.AreEqual(0.185f, _kit.Normalized, 1e-4f, "stopped at the gate");
            _kit.Drive(0.1f, true);
            Assert.AreEqual(0, _kit.Band, "lifted: Reverse");
            _kit.Drive(0.9f, false);
            Assert.AreEqual(3, _kit.Band, "forward out of Reverse is free: Fast");
        }
    }
}

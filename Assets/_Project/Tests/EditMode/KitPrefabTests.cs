using IronLiturgy.Mech;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The first kit part as a working control (plan 2026-11-29 control kit, Task 3): the toggle prefab
    /// is the cockpit's flick switch on the Blender bat, with a stamped label; copies of a part wear
    /// differently (per-placement noise seed); and the showcase's in-headset look panel drives the
    /// global Wear and Grime from a fingertip (owner addition 2026-11-29).
    /// </summary>
    public class KitPrefabTests
    {
        const string TogglePath = "Assets/_Project/Prefabs/ControlKit/Kit_Toggle.prefab";
        float _wear, _grime;

        // Shader globals outlive a test: put back what the editor had.
        [SetUp]
        public void SaveGlobals()
        {
            _wear = Shader.GetGlobalFloat("_KitWear");
            _grime = Shader.GetGlobalFloat("_KitGrime");
        }

        [TearDown]
        public void RestoreGlobals()
        {
            Shader.SetGlobalFloat("_KitWear", _wear);
            Shader.SetGlobalFloat("_KitGrime", _grime);
        }

        static GameObject LoadToggle()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TogglePath);
            Assert.IsNotNull(prefab, "Kit_Toggle.prefab exists");
            return prefab;
        }

        [Test]
        public void Kit_Toggle_IsAFlickSwitch_OnItsBat()
        {
            GameObject prefab = LoadToggle();
            var poke = prefab.GetComponent<PokeSwitch>();
            Assert.IsNotNull(poke, "a PokeSwitch on the root");
            var so = new SerializedObject(poke);
            var lever = (Transform)so.FindProperty("lever").objectReferenceValue;
            Assert.IsNotNull(lever, "lever set");
            Assert.AreEqual("Bat", lever.name, "the lever is the Bat");
            Assert.IsTrue(lever.IsChildOf(prefab.transform), "the Bat inside this prefab");

            Mesh bat = lever.GetComponent<MeshFilter>().sharedMesh;
            var tip = new Vector3(0f, bat.bounds.max.y, 0f);
            Vector3 zone = so.FindProperty("zoneCentre").vector3Value;
            Assert.That(Vector3.Distance(zone, tip), Is.LessThan(0.003f), "zone centre at the bat's tip");
            Assert.AreEqual(0.4f, so.FindProperty("followFraction").floatValue, 1e-4f, "the cockpit's 40 % follow");
            float off = so.FindProperty("offAngle").floatValue, on = so.FindProperty("onAngle").floatValue;
            Assert.AreEqual(25f, off, 1e-3f, "off tilts 25 degrees toward the label (+Z)");
            Assert.AreEqual(-25f, on, 1e-3f, "up = on: 25 degrees away from the label");
            // PokeSwitch takes the authored pose as the start state (off): the bat is authored there.
            Assert.That(Quaternion.Angle(lever.localRotation, Quaternion.Euler(off, 0f, 0f)), Is.LessThan(0.01f), "bat authored at the off angle");
            Assert.That((lever.localRotation * Vector3.up).z, Is.GreaterThan(0.3f), "at off the bat leans toward the label");
            Assert.IsEmpty(prefab.GetComponentsInChildren<Collider>(true), "no colliders anywhere");
        }

        [Test]
        public void Kit_Toggle_HasAStampedLabel_OnTheLabelPlate()
        {
            GameObject prefab = LoadToggle();
            var label = prefab.GetComponentInChildren<TextMeshPro>(true);
            Assert.IsNotNull(label, "a TextMeshPro label");
            Assert.AreEqual("TOGGLE", label.text);
            Assert.AreEqual(Color.white, label.color, "stamped white");
            Assert.That(Vector3.Dot(label.transform.forward, prefab.transform.up), Is.LessThan(-0.99f), "lies on the plate, readable from above");
            // The label plate: 20 x 7 mm, centred 12 mm below the bushing (+Z), its top 3.6 mm up.
            Vector3 p = prefab.transform.InverseTransformPoint(label.transform.position);
            Assert.That(p.z, Is.InRange(0.009f, 0.015f), "on the label plate");
            Assert.That(Mathf.Abs(p.x), Is.LessThan(0.002f), "centred");
            Assert.That(p.y, Is.InRange(0.0036f, 0.0040f), "just above the plate's face");
        }

        [Test]
        public void KitPart_CopiesInDifferentPlaces_WearDifferently()
        {
            GameObject prefab = LoadToggle();
            var rig = new GameObject("KitPartTestRig");
            try
            {
                var a = (GameObject)PrefabUtility.InstantiatePrefab(prefab, rig.transform);
                var b = (GameObject)PrefabUtility.InstantiatePrefab(prefab, rig.transform);
                a.transform.localPosition = new Vector3(0.1f, 1f, 0.4f);
                b.transform.localPosition = new Vector3(0.2f, 1f, 0.4f);
                a.GetComponent<KitPart>().Apply();
                b.GetComponent<KitPart>().Apply();
                uint seedA = a.GetComponentInChildren<MeshRenderer>().GetShaderUserValue();
                uint seedB = b.GetComponentInChildren<MeshRenderer>().GetShaderUserValue();
                Assert.AreNotEqual(0u, seedA, "seeded");
                Assert.AreNotEqual(seedA, seedB, "two placements, two wear patterns");
                foreach (MeshRenderer r in a.GetComponentsInChildren<MeshRenderer>())
                    if (r.GetComponent<TextMeshPro>() == null)
                        Assert.AreEqual(seedA, r.GetShaderUserValue(), r.name + " shares its part's seed");

                // A builder-written seed wins over the placement (review 6: stable across sessions).
                var fixedSeed = new SerializedObject(b.GetComponent<KitPart>());
                fixedSeed.FindProperty("seed").uintValue = 12345u;
                fixedSeed.ApplyModifiedPropertiesWithoutUndo();
                b.GetComponent<KitPart>().Apply();
                Assert.AreEqual(12345u, b.GetComponentInChildren<MeshRenderer>().GetShaderUserValue(), "the written seed");

                // The seed follows the part's place in its rig, not the world: moving the rig keeps it.
                rig.transform.position = new Vector3(40f, -3f, 7f);
                a.GetComponent<KitPart>().Apply();
                Assert.AreEqual(seedA, a.GetComponentInChildren<MeshRenderer>().GetShaderUserValue(), "stable as the mech walks");
            }
            finally
            {
                Object.DestroyImmediate(rig);
            }
        }

        [Test]
        public void KitLookPanel_Drag_SetsGlobals()
        {
            const float Length = 0.12f;
            var root = new GameObject("KitLookPanelTest");
            try
            {
                var look = root.AddComponent<KitLook>();
                look.Set(0.5f, 0.4f);
                var wear = new GameObject("WearTrack").transform;
                var grime = new GameObject("GrimeTrack").transform;
                wear.SetParent(root.transform, false);
                grime.SetParent(root.transform, false);
                grime.localPosition = new Vector3(0f, -0.06f, 0f);
                var knob = new GameObject("WearKnob").transform;
                knob.SetParent(wear, false);
                var tip = new GameObject("Tip").transform;
                var away = new GameObject("Away").transform;
                tip.SetParent(root.transform, false);
                away.SetParent(root.transform, false);
                away.localPosition = new Vector3(0f, 5f, 0f);
                var tips = root.AddComponent<Fingertips>();
                tips.Bind(away, tip, _ => false);

                var panel = root.AddComponent<KitLookPanel>();
                var so = new SerializedObject(panel);
                so.FindProperty("look").objectReferenceValue = look;
                so.FindProperty("fingertips").objectReferenceValue = tips;
                so.FindProperty("wearTrack").objectReferenceValue = wear;
                so.FindProperty("grimeTrack").objectReferenceValue = grime;
                so.FindProperty("wearKnob").objectReferenceValue = knob;
                so.FindProperty("length").floatValue = Length;
                so.ApplyModifiedPropertiesWithoutUndo();

                tip.position = away.position;
                panel.Tick(0.016f);
                Assert.AreEqual(0.5f, Shader.GetGlobalFloat("_KitWear"), 1e-5f, "no touch, no change");

                tip.position = wear.TransformPoint(new Vector3(0.3f * Length, 0.004f, -0.01f));
                panel.Tick(0.016f);
                Assert.AreEqual(0.8f, Shader.GetGlobalFloat("_KitWear"), 1e-4f, "wear follows the fingertip along its track");
                Assert.AreEqual(0.4f, Shader.GetGlobalFloat("_KitGrime"), 1e-5f, "grime untouched");

                tip.position = wear.TransformPoint(new Vector3(0.5f * Length + 0.008f, 0f, 0f));
                panel.Tick(0.016f);
                Assert.AreEqual(1f, Shader.GetGlobalFloat("_KitWear"), 1e-5f, "clamps at the top end");
                Assert.AreEqual(0.5f * Length, knob.localPosition.x, 1e-5f, "the knob stops at the end of its track");
                tip.position = wear.TransformPoint(new Vector3(-0.5f * Length - 0.008f, 0f, 0f));
                panel.Tick(0.016f);
                Assert.AreEqual(0f, Shader.GetGlobalFloat("_KitWear"), 1e-5f, "clamps at the bottom end");
                Assert.AreEqual(-0.5f * Length, knob.localPosition.x, 1e-5f, "and at the other end");

                tip.position = away.position;
                panel.Tick(0.016f);
                tip.position = grime.TransformPoint(new Vector3(-0.2f * Length, 0f, 0f));
                panel.Tick(0.016f);
                Assert.AreEqual(0.3f, Shader.GetGlobalFloat("_KitGrime"), 1e-4f, "grime follows its own track");
                Assert.AreEqual(0f, Shader.GetGlobalFloat("_KitWear"), 1e-5f, "wear stays where it was left");
                Assert.AreEqual(0f, look.Wear, 1e-5f, "KitLook holds the panel's values");
                Assert.AreEqual(0.3f, look.Grime, 1e-4f);

                // Review 5: an Inspector edit of one slider survives a drag of the other.
                tip.position = wear.TransformPoint(new Vector3(0f, 0f, 0f));
                panel.Tick(0.016f);
                look.Set(look.Wear, 0.9f);                       // the Inspector moves Grime
                tip.position = wear.TransformPoint(new Vector3(0.1f * Length, 0f, 0f));
                panel.Tick(0.016f);                              // still dragging Wear
                Assert.AreEqual(0.6f, look.Wear, 1e-4f, "wear follows the drag");
                Assert.AreEqual(0.9f, look.Grime, 1e-5f, "the Inspector's grime is kept");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}

using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// A kit part placed on a framed panel (overhead panels plan, Task 2): its own base plate hidden (the panel is the
    /// plate now), a gauge's bezel kept (it is the gauge's face ring, not a plate), and the part's own printed labels
    /// off because the panel prints them.
    /// </summary>
    public class PanelMountTests
    {
        static GameObject Place(string prefab)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/ControlKit/{prefab}.prefab");
            Assert.IsNotNull(p, prefab);
            return (GameObject)PrefabUtility.InstantiatePrefab(p);
        }

        static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        [Test]
        public void Mount_HidesTheBase_KeepsTheBezel()
        {
            GameObject toggle = Place("Kit_Toggle"), gauge = Place("Kit_Gauge");
            try
            {
                toggle.AddComponent<PanelMount>().Mount(true);
                gauge.AddComponent<PanelMount>().Mount(true);

                Assert.IsFalse(Find(toggle.transform, "Base").GetComponent<Renderer>().enabled, "the toggle's base plate hidden");
                Assert.IsTrue(Find(toggle.transform, "Bat").GetComponent<Renderer>().enabled, "the bat still shows");
                Assert.IsTrue(Find(gauge.transform, "Bezel").GetComponent<Renderer>().enabled, "the gauge keeps its bezel");
                Assert.IsTrue(Find(gauge.transform, "Face").GetComponent<Renderer>().enabled, "and its face");
            }
            finally
            {
                Object.DestroyImmediate(toggle);
                Object.DestroyImmediate(gauge);
            }
        }

        [Test]
        public void Mount_TurnsOffThePartsOwnLabels()
        {
            GameObject toggle = Place("Kit_Toggle"), rotary = Place("Kit_Rotary");
            try
            {
                toggle.AddComponent<PanelMount>().Mount(false);
                rotary.AddComponent<PanelMount>().Mount(false);

                Assert.IsTrue(Find(toggle.transform, "Base").GetComponent<Renderer>().enabled, "Mount(false) keeps the base");
                Assert.IsFalse(Find(toggle.transform, "Label").gameObject.activeSelf, "the toggle's Label off");
                Assert.IsFalse(Find(rotary.transform, "Title").gameObject.activeSelf, "the rotary's Title off");
                for (int i = 0; i < 5; i++)
                    Assert.IsFalse(Find(rotary.transform, "Pos" + i).gameObject.activeSelf, "the rotary's Pos" + i + " off");
                Assert.IsTrue(Find(rotary.transform, "Knob").gameObject.activeInHierarchy, "the knob stays");
            }
            finally
            {
                Object.DestroyImmediate(toggle);
                Object.DestroyImmediate(rotary);
            }
        }
    }
}

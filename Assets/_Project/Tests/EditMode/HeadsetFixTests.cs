using System;
using System.Collections.Generic;
using System.Reflection;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The Plan 3 headset run (Task 8 step 1): the hands could not grab the boxes or the cell (the
    /// near caster did not see the CockpitLoose layer), the breech lid sat a quarter turn off the
    /// cradle (the switch tilt wiped its authored yaw), and the empty cell slot gave no hint where the
    /// cell goes (its lamp was dark).
    /// </summary>
    public class HeadsetFixTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        GameObject _mech;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Mech.prefab");
            _mech = Object.Instantiate(prefab, new Vector3(0f, 5000f, 0f), Quaternion.identity);
        }

        [TearDown]
        public void TearDown()
        {
            if (_mech != null) Object.DestroyImmediate(_mech);
        }

        Transform Cockpit => _mech.transform.Find("Body/Hips/Torso/Cockpit");

        static Type XriType(string name) =>
            Type.GetType($"UnityEngine.XR.Interaction.Toolkit.{name}, Unity.XR.Interaction.Toolkit");

        [Test]
        public void EveryCockpitGrabbable_IsOnALayerTheHandsNearCasterSees()
        {
            var masks = new List<int>();
            foreach (var mb in _mech.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb.GetType().Name != "SphereInteractionCaster") continue;
                masks.Add(new SerializedObject(mb).FindProperty("m_PhysicsLayerMask").intValue);
            }

            Assert.AreEqual(2, masks.Count, "a near caster on each hand");

            Type baseInteractable = XriType("Interactables.XRBaseInteractable");
            Type simple = XriType("Interactables.XRSimpleInteractable");
            Assert.IsNotNull(baseInteractable);
            int checkedColliders = 0;
            foreach (var c in Cockpit.GetComponentsInChildren(baseInteractable, true))
            {
                if (simple.IsInstanceOfType(c)) continue;   // pokes: the poke interactor, not the near caster
                foreach (var col in c.GetComponentsInChildren<Collider>(true))
                {
                    if (col.GetComponentInParent(baseInteractable, true) != c) continue;
                    foreach (int mask in masks)
                    {
                        Assert.AreNotEqual(0, mask & (1 << col.gameObject.layer),
                            $"{c.name}/{col.name} is on {LayerMask.LayerToName(col.gameObject.layer)}, which the hands' near caster cannot see");
                    }

                    checkedColliders++;
                }
            }

            Assert.Greater(checkedColliders, 5, "the boxes, the cell, the chain tab and the levers");
        }

        [Test]
        public void TiltedSwitches_KeepTheirAuthoredAngles()
        {
            foreach (var ps in Cockpit.GetComponentsInChildren<PokeSwitch>(true))
            {
                var lever = (Transform)typeof(PokeSwitch).GetField("lever", F).GetValue(ps);
                bool startOn = (bool)typeof(PokeSwitch).GetField("startOn", F).GetValue(ps);
                Quaternion authored = lever.localRotation;
                ps.Set(startOn, false);
                Assert.Less(Quaternion.Angle(authored, lever.localRotation), 0.01f, $"{ps.name}: the start state is the authored pose");
            }
        }
    }
}

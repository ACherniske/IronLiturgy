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
        public void BreechLid_ShutOverTheCradle_StaysThereAfterOpeningAndShutting()
        {
            Transform feed = Cockpit.Find("Feed");
            var lid = feed.Find("BreechLid").GetComponent<PokeSwitch>();
            Transform plate = lid.transform.Find("Lid");
            Vector3 cradle = feed.InverseTransformPoint(feed.Find("Cradle/Base").position);

            lid.Set(true, false);
            Vector3 shut = feed.InverseTransformPoint(plate.position);
            Assert.AreEqual(cradle.x, shut.x, 0.02f, "shut: over the cradle (across)");
            Assert.AreEqual(cradle.z, shut.z, 0.02f, "shut: over the cradle (along)");

            lid.Set(false, false);
            Vector3 open = feed.InverseTransformPoint(plate.position);
            Assert.Greater(open.y, shut.y + 0.05f, "open: swung up off the cradle");
            Assert.AreEqual(shut.z, open.z, 0.02f, "it swings about the rail, not across it");

            lid.Set(true, false);
            Vector3 again = feed.InverseTransformPoint(plate.position);
            Assert.AreEqual(shut.x, again.x, 1e-4f);
            Assert.AreEqual(shut.z, again.z, 1e-4f);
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

        static Color Emission(Renderer r)
        {
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            return block.GetColor(EmissionId);
        }

        [Test]
        public void EmptyCellSlot_LampBreathes_SeatedLampIsSteady()
        {
            var slot = Cockpit.GetComponentInChildren<CellSlot>(true);
            slot.Init();
            var lamp = (Renderer)typeof(CellSlot).GetField("lamp", F).GetValue(slot);
            Assert.IsNotNull(lamp);

            slot.Tick(0f);
            Color low = Emission(lamp);
            slot.Tick(0.6f);
            Color high = Emission(lamp);
            Assert.Greater(high.maxColorComponent, low.maxColorComponent + 0.3f, "empty: the lamp breathes so the pilot finds the slot");
            Assert.Greater(low.maxColorComponent, 0f, "never fully dark while empty");

            var cell = Cockpit.GetComponentInChildren<PowerCell>(true);
            typeof(CellSlot).GetField("_seated", F).SetValue(slot, cell);
            typeof(CellSlot).GetMethod("ShowLamp", F).Invoke(slot, new object[] { true });
            Color seated = Emission(lamp);
            slot.Tick(0f);
            slot.Tick(0.6f);
            Assert.AreEqual(seated, Emission(lamp), "seated: steady");
        }
    }
}

using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The gaze take-over box on the HUD (owner, headset 2026-11-27: outline the area "with a box
    /// that can get incorporated in the final ui"). A world mark like the reticle, centred on the
    /// stick's aim and kept at a constant apparent size: four thin bars whose edges sit at the box's
    /// half width and height in degrees. The Mech prefab carries it, wired to the HUD, in a faint
    /// colour of its own, and the aim takes the ruled box (+-10 deg yaw, +-5 deg pitch, 2 deg margin).
    /// </summary>
    public class GazeZoneHudTests
    {
        const string MechPath = "Assets/_Project/Prefabs/Mech.prefab";

        [Test]
        public void HalfADegree_IsHalfAMarkUnit()
        {
            // A mark placed at 1 degree across is one unit wide, so its edge is half a unit out.
            Vector2 e = HudBox.Edge(new Vector2(0.5f, 0.5f));
            Assert.AreEqual(0.5f, e.x, 1e-5);
            Assert.AreEqual(0.5f, e.y, 1e-5);
        }

        [Test]
        public void TheEdge_SitsAtTheTangentOfTheAngle()
        {
            float unit = 2f * Mathf.Tan(0.5f * Mathf.Deg2Rad);
            Vector2 e = HudBox.Edge(new Vector2(10f, 5f));
            Assert.AreEqual(Mathf.Tan(10f * Mathf.Deg2Rad) / unit, e.x, 1e-4);   // ~10.10, not 10
            Assert.AreEqual(Mathf.Tan(5f * Mathf.Deg2Rad) / unit, e.y, 1e-4);
        }

        [Test]
        public void TheMech_CarriesTheBox_WiredAndFaint()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MechPath);
            var hud = prefab.GetComponentInChildren<AimHud>(true);
            var zone = (Transform)new SerializedObject(hud).FindProperty("gazeZone").objectReferenceValue;
            Assert.IsNotNull(zone, "the HUD's gaze zone mark");
            Assert.AreEqual(4, zone.childCount, "four bars");
            foreach (Transform bar in zone)
            {
                var r = bar.GetComponent<MeshRenderer>();
                Assert.IsNotNull(r, bar.name);
                Assert.AreEqual("Quad", bar.GetComponent<MeshFilter>().sharedMesh.name, bar.name);
                Assert.AreEqual("HudMark_Zone", r.sharedMaterial.name, bar.name);
                Assert.IsNull(bar.GetComponent<Collider>(), bar.name + ": no collider, the gaze ray must not stop on it");
            }

            var zm = zone.GetChild(0).GetComponent<MeshRenderer>().sharedMaterial;
            // Faint by _Fade (2026-12-11): the windscreen HUD paints one phosphor colour, alpha 1, on every mark.
            Assert.Less(zm.GetColor("_Color").a * zm.GetFloat("_Fade"), 0.5f, "faint");
        }

        [Test]
        public void TheAim_TakesTheRuledBox()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MechPath);
            var so = new SerializedObject(prefab.GetComponentInChildren<AimController>(true));
            Assert.AreEqual(10f, so.FindProperty("zoneHalfYaw").floatValue);
            Assert.AreEqual(5f, so.FindProperty("zoneHalfPitch").floatValue);
            Assert.AreEqual(2f, so.FindProperty("zoneMargin").floatValue);
        }
    }
}

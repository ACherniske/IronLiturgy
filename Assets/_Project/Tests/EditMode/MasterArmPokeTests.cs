using System.Reflection;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Master Arm poke fix (owner, headset 2026-11-27: "takes like 20 clicks", "I have to click
    /// slower"). XRI hands a poke to the pokable whose attach point is nearest the fingertip; the
    /// arm switch's sits just under the closed lid, so it stole the poke from the cover about where
    /// the cover would flip, and only a slow press landed a frame in the gap. Now the switch cannot
    /// be poked at all while the cover is shut, and the cover's poke zone reaches 4 cm out from
    /// both faces of the lid, so a quick press starts its poke well before it reaches the lid, while
    /// the cover still flips at the lid's visible face. On a copy of the Mech prefab.
    /// </summary>
    public class MasterArmPokeTests
    {
        const string MechPath = "Assets/_Project/Prefabs/Mech.prefab";
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        GameObject _mech;
        MasterArmPanel _panel;
        PokeSwitch _cover, _armSwitch;

        static void Call(object o, string method) => o.GetType().GetMethod(method, F)?.Invoke(o, null);

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MechPath);
            _mech = Object.Instantiate(prefab, new Vector3(0f, 5000f, 0f), Quaternion.identity);
            _panel = _mech.GetComponentInChildren<MasterArmPanel>(true);
            var so = new SerializedObject(_panel);
            _cover = (PokeSwitch)so.FindProperty("cover").objectReferenceValue;
            _armSwitch = (PokeSwitch)so.FindProperty("armSwitch").objectReferenceValue;
            Call(_panel, "Awake");
            Call(_panel, "OnEnable");
            Call(_panel, "Start");
        }

        [TearDown]
        public void TearDown()
        {
            if (_panel != null) Call(_panel, "OnDisable");
            if (_mech != null) Object.DestroyImmediate(_mech);
        }

        bool SwitchTakesPokes => ((Behaviour)_armSwitch.GetComponent("XRSimpleInteractable")).enabled;

        [Test]
        public void WhileTheCoverIsShut_TheSwitchCannotBePoked()
        {
            Assert.IsFalse(_panel.CoverOpen);
            Assert.IsFalse(_armSwitch.Pokeable);
            Assert.IsFalse(SwitchTakesPokes, "its interactable is off, so XRI never hands it a poke");
        }

        [Test]
        public void OpeningTheCover_LetsTheSwitchBePoked_AndClosingItStopsThat()
        {
            _cover.Set(true);
            Assert.IsTrue(_armSwitch.Pokeable, "open");
            Assert.IsTrue(SwitchTakesPokes, "open");
            Assert.IsTrue(_armSwitch.Locked, "still locked for the first half second (a poke buzzes)");
            _cover.Set(false);
            Assert.IsFalse(_armSwitch.Pokeable, "shut again");
            Assert.IsFalse(SwitchTakesPokes, "shut again");
        }

        [Test]
        public void TheCover_IsAlwaysPokeable()
        {
            Assert.IsTrue(_cover.Pokeable, "shut");
            _cover.Set(true);
            Assert.IsTrue(_cover.Pokeable, "open");
        }

        // The lid's poke collider and its visible slab, in the cover hinge's space (metres, along its up).
        void Lid(out float zoneTop, out float zoneBottom, out float faceTop, out float faceBottom)
        {
            var lid = _cover.transform.Find("Lid");
            Assert.Less(Quaternion.Angle(lid.localRotation, Quaternion.identity), 0.01f, "lid square to the hinge");
            var box = lid.GetComponent<BoxCollider>();
            var mesh = lid.GetComponent<MeshFilter>().sharedMesh.bounds;
            float y = lid.localPosition.y, s = lid.localScale.y;
            zoneTop = y + (box.center.y + box.size.y / 2f) * s;
            zoneBottom = y + (box.center.y - box.size.y / 2f) * s;
            faceTop = y + mesh.max.y * s;
            faceBottom = y + mesh.min.y * s;
        }

        [Test]
        public void TheCoverPokeZone_ReachesFourCentimetresOut_FromBothFaces()
        {
            Lid(out float zoneTop, out float zoneBottom, out float faceTop, out float faceBottom);
            Assert.GreaterOrEqual(zoneTop - faceTop, 0.0399f, "above the shut lid, toward the pilot");
            Assert.GreaterOrEqual(faceBottom - zoneBottom, 0.0399f, "under it, the side the pilot pokes once it is up");
            var lidBox = _cover.transform.Find("Lid").GetComponent<BoxCollider>();
            Assert.IsFalse(lidBox.isTrigger, "the poke interactors ignore triggers");
            var interactable = _cover.GetComponent("XRSimpleInteractable");
            var colliders = (System.Collections.IList)interactable.GetType().GetProperty("colliders").GetValue(interactable);
            Assert.IsTrue(colliders.Count == 0 || colliders.Contains(lidBox),
                "the cover's interactable uses the lid's collider (an empty list gathers its child colliders on Awake)");
        }

        [Test]
        public void TheShutCover_FlipsAtItsVisibleFace()
        {
            // XRI selects once the poke point, less the interactor's poke offset, is within 2.5 % of
            // the poke axis of the attach point (the hinge); the axis runs to the far side of the collider.
            Lid(out float zoneTop, out _, out float faceTop, out _);
            float offset = -1f;
            foreach (var b in _mech.GetComponentsInChildren<Behaviour>(true))
                if (b.GetType().Name == "XRPokeInteractor") offset = (float)b.GetType().GetProperty("pokeInteractionOffset").GetValue(b);
            Assert.Greater(offset, 0f, "a poke interactor");
            float flipsAt = offset + 0.025f * zoneTop;
            Assert.That(flipsAt, Is.InRange(faceTop - 0.002f, faceTop + 0.002f),
                $"the fingertip flips it {flipsAt * 1000f:F1} mm above the hinge; the lid's face is at {faceTop * 1000f:F1} mm");
        }
    }
}

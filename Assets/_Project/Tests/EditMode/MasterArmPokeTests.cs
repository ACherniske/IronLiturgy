using System.Reflection;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Master Arm poke fix (owner, headset 2026-11-27: "takes like 20 clicks"): the arm switch cannot
    /// be flicked at all while the cover is shut, and the cover always can. The cover's flick zones
    /// (lift at its front edge, push its raised edge shut) are in FlickSwitchPrefabTests since the
    /// switches became flick switches (2026-11-28). On a copy of the Mech prefab.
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

        [Test]
        public void WhileTheCoverIsShut_TheSwitchCannotBePoked()
        {
            Assert.IsFalse(_panel.CoverOpen);
            Assert.IsFalse(_armSwitch.Pokeable);
        }

        [Test]
        public void OpeningTheCover_LetsTheSwitchBePoked_AndClosingItStopsThat()
        {
            _cover.Set(true);
            Assert.IsTrue(_armSwitch.Pokeable, "open");
            Assert.IsTrue(_armSwitch.Locked, "still locked for the first half second (a poke buzzes)");
            _cover.Set(false);
            Assert.IsFalse(_armSwitch.Pokeable, "shut again");
        }

        [Test]
        public void TheCover_IsAlwaysPokeable()
        {
            Assert.IsTrue(_cover.Pokeable, "shut");
            _cover.Set(true);
            Assert.IsTrue(_cover.Pokeable, "open");
        }
    }
}

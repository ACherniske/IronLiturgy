using System.Reflection;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The six cockpit switches on a copy of the Mech prefab, flicked by fake fingertips bound to the
    /// rig's <see cref="Fingertips"/>: the start-up switches one at a time, the master arm cover and
    /// switch through the panel, the breech lid through the feed. No XRI poke is left on any of them.
    /// </summary>
    public class FlickSwitchPrefabTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const float Dt = 1f / 72f;
        static readonly Vector3 Away = new Vector3(0f, -50f, 0f);

        GameObject _mech;
        Transform _tip, _otherTip;
        PokeSwitch[] _all;
        Transform _cockpit;

        static void Call(object o, string method) => o.GetType().GetMethod(method, F)?.Invoke(o, null);

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Mech.prefab");
            _mech = Object.Instantiate(prefab, new Vector3(0f, 5000f, 0f), Quaternion.identity);
            _cockpit = _mech.transform.Find("Body/Hips/Torso/Cockpit");
            _tip = new GameObject("RightTip").transform;
            _otherTip = new GameObject("LeftTip").transform;
            _tip.SetParent(_mech.transform, false);
            _otherTip.SetParent(_mech.transform, false);
            _tip.localPosition = Away;
            _otherTip.localPosition = Away;
            var tips = _mech.GetComponentInChildren<Fingertips>(true);
            Assert.IsNotNull(tips, "a Fingertips on the rig");
            tips.Bind(_otherTip, _tip);
            _all = _cockpit.GetComponentsInChildren<PokeSwitch>(true);
            foreach (var s in _all) s.Set((bool)typeof(PokeSwitch).GetField("startOn", F).GetValue(s), false);
        }

        [TearDown]
        public void TearDown()
        {
            if (_mech != null) Object.DestroyImmediate(_mech);
        }

        PokeSwitch Switch(string path) => _cockpit.Find(path).GetComponent<PokeSwitch>();

        static Transform Lever(PokeSwitch s) => (Transform)typeof(PokeSwitch).GetField("lever", F).GetValue(s);

        static Vector3 Centre(PokeSwitch s) => (Vector3)typeof(PokeSwitch).GetField("zoneCentre", F).GetValue(s);

        void TickAll(int frames = 1)
        {
            for (int i = 0; i < frames; i++) foreach (var s in _all) s.Tick(Dt);
        }

        [Test]
        public void Fingertips_KnowWhenAHandIsHolding()
        {
            var tips = _mech.GetComponentInChildren<Fingertips>(true);
            foreach (var (field, hand) in new[] { ("leftHand", "Left"), ("rightHand", "Right") })
            {
                var grab = (Component)typeof(Fingertips).GetField(field, F).GetValue(tips);
                Assert.IsNotNull(grab, field);
                Assert.AreEqual("NearFarInteractor", grab.GetType().Name, field);
                Assert.AreEqual(hand + " Controller", grab.transform.parent.name, field);
            }
        }
    }
}

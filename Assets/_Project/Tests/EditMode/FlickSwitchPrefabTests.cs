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

        // In 1 cm short of the zone centre, 2 cm along a direction of the lever's frame (to 1 cm past
        // it), then away. Settled (no give) the lever's own transform is its state frame.
        void Flick(PokeSwitch s, Vector3 localDir)
        {
            Transform lever = Lever(s);
            Vector3 dir = lever.TransformDirection(localDir);
            Vector3 start = lever.TransformPoint(Centre(s)) - dir * 0.01f;
            _tip.position = start;
            TickAll();
            _tip.position = start + dir * 0.02f;
            TickAll();
            _tip.localPosition = Away;
            TickAll();
        }

        [Test]
        public void NoSwitch_HasAnXriPoke()
        {
            Assert.AreEqual(6, _all.Length, "three start-up switches, the arm cover and switch, the breech lid");
            foreach (var s in _all)
            {
                Assert.IsNull(s.GetComponent("XRSimpleInteractable"), s.name);
                Assert.IsNull(s.GetComponent("XRPokeFilter"), s.name);
                Assert.Greater(((Vector3)typeof(PokeSwitch).GetField("zoneSize", F).GetValue(s)).sqrMagnitude, 0f, s.name + " zone");
                Assert.IsNotNull(typeof(PokeSwitch).GetField("fingertips", F).GetValue(s), s.name + " fingertips");
                Assert.IsNotNull(typeof(PokeSwitch).GetField("haptics", F).GetValue(s), s.name + " haptics");
            }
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

        [Test]
        public void EachStartupSwitch_FlicksOn_AndItsNeighboursDoNot()
        {
            for (int i = 1; i <= 3; i++)
            {
                foreach (var s in _all) s.Set((bool)typeof(PokeSwitch).GetField("startOn", F).GetValue(s), false);
                var sw = Switch($"StartupPanel/Switch_{i}");
                Flick(sw, Vector3.forward);
                Assert.IsTrue(sw.IsOn, $"switch {i} flicked on");
                for (int j = 1; j <= 3; j++)
                {
                    if (j != i) Assert.IsFalse(Switch($"StartupPanel/Switch_{j}").IsOn, $"switch {j} untouched by the flick on {i}");
                }

                Flick(sw, Vector3.back);
                Assert.IsFalse(sw.IsOn, $"switch {i} flicked off");
            }
        }

        [Test]
        public void StartupZones_DoNotOverlap()
        {
            for (int i = 1; i <= 3; i++)
            {
                var a = Switch($"StartupPanel/Switch_{i}");
                Vector3 c = Centre(a);
                Vector3 half = (Vector3)typeof(PokeSwitch).GetField("zoneSize", F).GetValue(a) * 0.5f;
                for (int k = 0; k < 8; k++)
                {
                    // 90 % out: at y 5000 a float step is about 0.5 mm.
                    Vector3 corner = Lever(a).TransformPoint(c + Vector3.Scale(half * 0.9f,
                        new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
                    Assert.IsTrue(a.InZone(corner));
                    for (int j = 1; j <= 3; j++)
                    {
                        if (j != i) Assert.IsFalse(Switch($"StartupPanel/Switch_{j}").InZone(corner), $"a corner of {i}'s zone is in {j}'s");
                    }
                }
            }
        }

        MasterArmPanel ArmPanel(out PokeSwitch cover, out PokeSwitch armSwitch)
        {
            var panel = _mech.GetComponentInChildren<MasterArmPanel>(true);
            var so = new SerializedObject(panel);
            cover = (PokeSwitch)so.FindProperty("cover").objectReferenceValue;
            armSwitch = (PokeSwitch)so.FindProperty("armSwitch").objectReferenceValue;
            var power = _mech.GetComponent<MechPower>();
            power.Init();
            Call(panel, "Awake");
            Call(panel, "OnEnable");
            Call(panel, "Start");
            power.Sequence.SeatCell();
            for (int i = 0; i < 3; i++) power.Sequence.Flip(i);
            power.Refresh();
            return panel;
        }

        [Test]
        public void ShutCover_KeepsTheArmSwitchDead()
        {
            var panel = ArmPanel(out PokeSwitch cover, out PokeSwitch armSwitch);
            Assert.IsFalse(panel.CoverOpen);
            Flick(armSwitch, Vector3.forward);
            Assert.IsFalse(armSwitch.IsOn, "the shut cover keeps the switch from the finger");
            Call(panel, "OnDisable");
        }

        [Test]
        public void Cover_LiftsOpenAtItsFrontEdge_AndShutsFromItsRaisedEdge()
        {
            var panel = ArmPanel(out PokeSwitch cover, out PokeSwitch armSwitch);
            Assert.IsFalse(cover.Locked, "powered: the cover is free");
            Flick(cover, Vector3.up);
            Assert.IsTrue(panel.CoverOpen, "lifted open");
            Assert.IsTrue(armSwitch.Pokeable);
            Flick(cover, Vector3.down);
            Assert.IsFalse(panel.CoverOpen, "pushed shut");
            Call(panel, "OnDisable");
        }

        [Test]
        public void ArmSwitchFlick_UnderTheOpenCover_LeavesTheCoverOpen()
        {
            var panel = ArmPanel(out PokeSwitch cover, out PokeSwitch armSwitch);
            Flick(cover, Vector3.up);
            panel.Tick(1e9f);   // long past the half-second unlock (it counts from Time.time)
            Assert.IsFalse(armSwitch.Locked);
            Flick(armSwitch, Vector3.forward);
            Assert.IsTrue(armSwitch.IsOn, "armed");
            Assert.IsTrue(panel.CoverOpen, "the flick on the switch did not catch the cover");
            Call(panel, "OnDisable");
        }

        [Test]
        public void BreechLid_LiftOpens_PushDownShuts()
        {
            var feed = _cockpit.GetComponentInChildren<FeedMechanism>(true);
            feed.Init();
            Call(feed, "OnEnable");
            var lid = Switch("Feed/BreechLid");
            Assert.IsTrue(lid.IsOn, "starts shut");
            Flick(lid, Vector3.up);
            Assert.IsTrue(feed.Feed.LidOpen, "lifted open");
            Flick(lid, Vector3.down);
            Assert.IsFalse(feed.Feed.LidOpen, "pushed shut");
            Call(feed, "OnDisable");
        }
    }
}

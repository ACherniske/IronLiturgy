using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The left controller's menu button calls the settings screen (settings screen plan Task 18c; overhead design
    /// 2026-12-08 section 7): out if stowed or going home, home if out. It is an electric release, so it does
    /// nothing without power, and nothing while a hand holds the screen.
    /// </summary>
    public class SettingsCallTests
    {
        const float Dt = 1f / 60f;
        static readonly Vector3 Grip = new Vector3(0f, -0.12f, -0.03f);

        GameObject _root, _powerGo;
        SwingArm _arm;
        MechPower _power;
        SettingsScreen _screen;
        SettingsCall _call;
        Transform _screenJoint;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("SettingsCallTest");
            var bracket = Child("Bracket", _root.transform, Vector3.zero);
            var upper = Child("Upper", bracket, new Vector3(0f, -0.045f, 0f));
            var fore = Child("Fore", upper, Vector3.zero);
            var yoke = Child("Yoke", fore, Vector3.zero);
            _screenJoint = Child("Screen", yoke, Vector3.zero);
            _arm = _root.AddComponent<SwingArm>();
            _arm.Bind(upper, fore, yoke, _screenJoint, Grip);
            _arm.SetPath(new Vector4(0f, 0f, 0f, 90f), new Vector4(0f, 0f, 0f, -37f), 0f, null, null, null, null, 0.125f);
            _arm.Value = 0f;

            _powerGo = new GameObject("Power");
            _power = _powerGo.AddComponent<MechPower>();
            _power.Init();
            _screen = _root.AddComponent<SettingsScreen>();
            _screen.Bind(new SettingsModel(), _arm, _power);
            _call = _root.AddComponent<SettingsCall>();
            _call.Bind(_arm, _screen);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_powerGo);
        }

        static Transform Child(string name, Transform parent, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        void PowerUp()
        {
            _power.Sequence.SeatCell();
            for (int i = 0; i < StartupSequence.SwitchCount; i++) _power.Sequence.Flip(i);
            _power.Refresh();
            Assert.IsTrue(_screen.IsPowered, "the rig: powered");
        }

        void Run(float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) _arm.Tick(Dt);
        }

        [Test]
        public void Press_Powered_Stowed_SendsOut()
        {
            PowerUp();
            Assert.IsTrue(_call.Press());
            Run(1.1f);
            Assert.IsTrue(_arm.IsLatched, "out and latched in about a second");
        }

        [Test]
        public void Press_Powered_Out_SendsHome()
        {
            PowerUp();
            _arm.Value = 1f;
            Assert.IsTrue(_call.Press());
            Run(1.1f);
            Assert.IsTrue(_arm.IsStowed, "home in about a second");
        }

        [Test]
        public void Press_Unpowered_DoesNothing()
        {
            Assert.IsFalse(_screen.IsPowered, "the rig: cold");
            Assert.IsFalse(_call.Press());
            Run(2f);
            Assert.IsTrue(_arm.IsStowed, "no power, no release");
            _arm.Value = 1f;
            Assert.IsFalse(_call.Press());
            Run(2f);
            Assert.IsTrue(_arm.IsLatched, "and out it stays out");
        }

        [Test]
        public void Press_WhileHandHeld_DoesNothing()
        {
            PowerUp();
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, _arm.GripWorld(0f)));
            Assert.IsFalse(_call.Press());
            for (int k = 0; k < 60; k++)
            {
                _arm.Drag(Hand.Left, _arm.GripWorld(0f));
                _arm.Tick(Dt);
            }
            Assert.IsTrue(_arm.IsStowed, "the hand keeps it");
        }

        [Test]
        public void Action_SettingsBoundToTheLeftMenu()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Project/Input/Mech.inputactions");
            Assert.IsNotNull(asset);
            InputAction action = asset.FindAction("Mech/Settings");
            Assert.IsNotNull(action, "a Settings action in the Mech map");
            Assert.AreEqual(InputActionType.Button, action.type);
            Assert.AreEqual(1, action.bindings.Count, "one binding");
            Assert.AreEqual("<XRController>{LeftHand}/{MenuButton}", action.bindings[0].path, "the left controller's menu button");
        }
    }
}

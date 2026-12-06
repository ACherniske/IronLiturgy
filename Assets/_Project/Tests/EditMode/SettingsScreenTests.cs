using System;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using TMPro;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The settings screen unit (plan 2026-12-05 settings screen, Task 6): the keys run the menu only
    /// while the screen is latched open and powered; the text follows every change at once; an end of
    /// a list flashes with a dull click; an action shows DONE; no power, a dark screen. A rig with the
    /// arm's joints (as SwingArmTests), five line texts, a title, a phosphor face and ten keys.
    /// </summary>
    public class SettingsScreenTests
    {
        const float Dt = 1f / 60f;
        const string PrefabPath = "Assets/_Project/Prefabs/ControlKit/Kit_SwingScreen.prefab";
        static readonly Vector3 Grip = new Vector3(0.152f, 0.113f, -0.019f);

        GameObject _root, _powerGo;
        Transform _screenJoint;
        SwingArm _arm;
        MechPower _power;
        SettingsModel _model;
        SettingsScreen _unit;
        TextMeshPro _title;
        TextMeshPro[] _lines;
        MeshRenderer _phosphor;
        PushButton[] _keys;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("SettingsScreenTest");
            var upper = Child("Upper", _root.transform, Vector3.zero);
            var fore = Child("Fore", upper, new Vector3(0f, 0f, 0.22f));
            var yoke = Child("Yoke", fore, new Vector3(0f, 0f, 0.20f));
            _screenJoint = Child("Screen", yoke, new Vector3(0f, 0.05f, 0f));
            _arm = _root.AddComponent<SwingArm>();
            _arm.Bind(upper, fore, yoke, _screenJoint, Grip);

            _title = Child("Title", _screenJoint, Vector3.zero).gameObject.AddComponent<TextMeshPro>();
            _lines = new TextMeshPro[5];
            for (int i = 0; i < 5; i++) _lines[i] = Child("Line" + i, _screenJoint, Vector3.zero).gameObject.AddComponent<TextMeshPro>();
            var display = Child("Display", _screenJoint, Vector3.zero).gameObject;
            display.AddComponent<MeshFilter>();
            _phosphor = display.AddComponent<MeshRenderer>();
            _keys = new PushButton[10];
            for (int i = 0; i < 10; i++) _keys[i] = Child("Key" + (ScreenKey)i, _screenJoint, Vector3.zero).gameObject.AddComponent<PushButton>();

            _powerGo = new GameObject("Power");
            _power = _powerGo.AddComponent<MechPower>();
            _power.Init();

            _model = new SettingsModel();
            _unit = _root.AddComponent<SettingsScreen>();
            _unit.BindView(_title, _lines, _phosphor);
            _unit.BindKeys(_keys);
            _unit.Bind(_model, _arm, _power);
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

        static void PowerUp(MechPower power)
        {
            power.Sequence.SeatCell();
            for (int i = 0; i < StartupSequence.SwitchCount; i++) power.Sequence.Flip(i);
            power.Refresh();
        }

        // Powered, out and still: the keys are live.
        void MakeLive()
        {
            PowerUp(_power);
            _arm.Value = 1f;
            Settle(_arm);
            _unit.Tick(Dt);
            Assert.IsTrue(_unit.Live, "powered, out and still: live");
        }

        // Put somewhere (a move): still once 0.2 s have passed.
        static void Settle(SwingArm arm)
        {
            for (int k = 0; k < 15; k++) arm.Tick(Dt);
        }

        void Ticks(float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) _unit.Tick(Dt);
        }

        // Row0 (DRIVE) then UP: on a live screen that changes DRIVE to CLASSIC.
        void AssertPressesChangeNothing(string state)
        {
            _unit.Press(ScreenKey.Row0);
            _unit.Press(ScreenKey.Up);
            _unit.Tick(Dt);
            Assert.IsFalse(_unit.Live, state + ": not live");
            Assert.AreEqual(0, _model.Get(SettingId.Drive), state + ": DRIVE unchanged");
            Assert.AreEqual(-1, _unit.Menu.Picked, state + ": nothing picked");
            Assert.AreEqual(0, _unit.DullClicks, state + ": no screen sound (the key's own click only)");
        }

        void ArmTicks(float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) _arm.Tick(Dt);
        }

        [Test]
        public void Keys_DeadWhileMovingHeldOrStowed()
        {
            // Stowed and powered.
            PowerUp(_power);
            _arm.Value = 0f;
            _unit.Tick(Dt);
            AssertPressesChangeNothing("stowed + powered");

            // Out and held still: a hand on the handle (it may be about to push it home over the keys).
            _arm.Value = 1f;
            Vector3 grip = _screenJoint.TransformPoint(Grip);
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, grip));
            for (int k = 0; k < 30; k++) { _arm.Drag(Hand.Left, grip); _arm.Tick(Dt); }
            AssertPressesChangeNothing("held + powered");

            // Just let go after moving it: not still yet.
            Vector3 moved = grip + _root.transform.TransformDirection(0.06f, 0.03f, 0f);
            for (int k = 0; k < 2; k++) { _arm.Drag(Hand.Left, moved); _arm.Tick(Dt); }
            Assert.IsTrue(_arm.IsMoving, "the rig: let go mid-move");
            _arm.EndGrab(Hand.Left);
            AssertPressesChangeNothing("moving + powered");

            // Still for 0.2 s: live (the screen is fine where it was left).
            ArmTicks(0.25f);
            _unit.Tick(Dt);
            Assert.IsTrue(_unit.Live, "out, let go, still, powered: live");

            // Going home: let go near home.
            _arm.Value = 0f;
            grip = _screenJoint.TransformPoint(Grip);
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, grip));
            Vector3 out8 = grip + _root.transform.TransformDirection(0.08f, 0.02f, 0f);
            for (int k = 0; k < 40; k++) { _arm.Drag(Hand.Left, out8); _arm.Tick(Dt); }
            _arm.EndGrab(Hand.Left);
            ArmTicks(0.25f);
            Assert.IsTrue(_arm.IsHomeBound, "the rig: on its way home");
            AssertPressesChangeNothing("going home + powered");

            // Out, still and unpowered.
            _arm.Value = 1f;
            Settle(_arm);
            _power.ColdStart();
            _unit.Tick(Dt);
            AssertPressesChangeNothing("out + unpowered");
        }

        [Test]
        public void Live_PickAndUp_ChangesModel()
        {
            MakeLive();
            Assert.AreEqual(MenuResult.Picked, _unit.Press(ScreenKey.Row1));
            Assert.AreEqual(MenuResult.Changed, _unit.Press(ScreenKey.Up));
            Assert.AreEqual(1, _model.Get(SettingId.Twist), "TWIST: SNAP 30");
            Assert.AreEqual(MenuResult.Changed, _unit.Press(ScreenKey.Down));
            Assert.AreEqual(0, _model.Get(SettingId.Twist), "and back");
        }

        [Test]
        public void Keys_EachButtonPressesItsKey()
        {
            MakeLive();
            _keys[(int)ScreenKey.Row1].onPressed.Invoke();
            _keys[(int)ScreenKey.Up].onPressed.Invoke();
            Assert.AreEqual(1, _model.Get(SettingId.Twist), "Row1 then Up through the buttons");
            _keys[(int)ScreenKey.Page].onPressed.Invoke();
            Assert.AreEqual(1, _unit.Menu.Page, "PAGE");
            _keys[(int)ScreenKey.Row1].onPressed.Invoke();   // SWAY
            _keys[(int)ScreenKey.Down].onPressed.Invoke();
            Assert.AreEqual(9, _model.Get(SettingId.Sway), "Down");
            _keys[(int)ScreenKey.Reset].onPressed.Invoke();
            Assert.AreEqual(10, _model.Get(SettingId.Sway), "RESET");
            _keys[(int)ScreenKey.Spare].onPressed.Invoke();
            Assert.AreEqual(10, _model.Get(SettingId.Sway), "the spare does nothing");
            Assert.AreEqual(1, _unit.Menu.Picked, "the spare picks nothing");
        }

        [Test]
        public void Text_ShowsPageAndValues()
        {
            MakeLive();
            Assert.AreEqual("== SETTINGS ==  PG 1/3", _title.text);
            Assert.AreEqual("  DRIVE ......... [MODERN]", _lines[0].text);

            _unit.Press(ScreenKey.Row0);
            _unit.Press(ScreenKey.Up);   // no Tick: the same frame
            StringAssert.StartsWith("> DRIVE", _lines[0].text);
            StringAssert.EndsWith("[CLASSIC]", _lines[0].text);
            Assert.AreEqual(ScreenText.Width, _lines[0].text.Length);

            _unit.Press(ScreenKey.Page);
            Assert.AreEqual("== SETTINGS ==  PG 2/3", _title.text);
            StringAssert.StartsWith("> INVERT PITCH", _lines[0].text);
            StringAssert.EndsWith("[100 %]", _lines[1].text);
            _unit.Press(ScreenKey.Page);
            Assert.AreEqual("== SETTINGS ==  PG 3/3", _title.text);
            Assert.AreEqual("", _lines[2].text, "page 3 has two rows");
            Assert.AreEqual("", _lines[4].text);
        }

        [Test]
        public void Text_FollowsAChangeFromOutside()
        {
            // A step from outside the keys raises Changed (a load's Set is silent: it comes first, Task 7).
            MakeLive();
            _model.Step(SettingId.Drive, +1);
            _unit.Tick(Dt);
            StringAssert.EndsWith("[CLASSIC]", _lines[0].text);
        }

        [Test]
        public void Text_RewrittenOnlyOnChange()
        {
            MakeLive();
            int before = _unit.Redraws;
            Ticks(2f);
            Assert.AreEqual(before, _unit.Redraws, "idle: no rewrites");
            _unit.Press(ScreenKey.Spare);
            Assert.AreEqual(before, _unit.Redraws, "the spare changes nothing on the screen");
            _unit.Press(ScreenKey.Row2);
            Assert.Greater(_unit.Redraws, before, "a pick moves the marker");
        }

        [Test]
        public void AtEnd_Flashes()
        {
            MakeLive();
            _unit.Press(ScreenKey.Row0);
            Assert.AreEqual(MenuResult.AtEnd, _unit.Press(ScreenKey.Down), "MODERN is the first choice");
            Assert.AreEqual(1, _unit.DullClicks, "a dull click");
            StringAssert.DoesNotContain("MODERN", _lines[0].text, "the value goes dark at once");
            StringAssert.StartsWith("> DRIVE", _lines[0].text, "the label stays");
            _unit.Tick(0.05f);
            StringAssert.DoesNotContain("MODERN", _lines[0].text, "dark for 0.1 s");
            _unit.Tick(0.1f);
            StringAssert.EndsWith("[MODERN]", _lines[0].text, "then lit");
            Ticks(0.3f);
            StringAssert.EndsWith("[MODERN]", _lines[0].text, "steady after 0.3 s");
            Assert.AreEqual(0, _model.Get(SettingId.Drive));
        }

        [Test]
        public void ResetWithNothingToDo_DullClick_NoFlash()
        {
            MakeLive();
            _unit.Press(ScreenKey.Row0);
            Assert.AreEqual(MenuResult.AtEnd, _unit.Press(ScreenKey.Reset), "DRIVE is at its default");
            Assert.AreEqual(1, _unit.DullClicks, "a dull click");
            StringAssert.EndsWith("[MODERN]", _lines[0].text, "no flash (owner, 2026-12-05)");
        }

        [Test]
        public void Action_ShowsDone_ThenValue()
        {
            MakeLive();
            _unit.Press(ScreenKey.Page);
            _unit.Press(ScreenKey.Page);
            _unit.Press(ScreenKey.Row1);
            Assert.AreEqual(MenuResult.Ran, _unit.Press(ScreenKey.Up), "RECENTER SEAT runs");
            StringAssert.StartsWith("> RECENTER SEAT", _lines[1].text);
            StringAssert.EndsWith("[DONE]", _lines[1].text);
            Assert.AreEqual(ScreenText.Width, _lines[1].text.Length);
            Ticks(0.9f);
            StringAssert.EndsWith("[DONE]", _lines[1].text, "still DONE at 0.9 s");
            Ticks(0.2f);
            Assert.AreEqual("> RECENTER SEAT", _lines[1].text.TrimEnd(), "the label alone after 1 s");
        }

        [Test]
        public void PowerOff_DarkensTextAndPhosphor()
        {
            MakeLive();
            Assert.IsTrue(_unit.Lit);
            Assert.IsFalse(_phosphor.HasPropertyBlock(), "lit: the phosphor's own material");
            _power.ColdStart();
            _unit.Tick(Dt);
            Assert.IsFalse(_unit.Lit);
            Assert.AreEqual("", _title.text, "title dark");
            for (int i = 0; i < 5; i++) Assert.AreEqual("", _lines[i].text, "line " + i + " dark");
            Assert.IsTrue(_phosphor.HasPropertyBlock(), "the tube's glow turned down");

            PowerUp(_power);
            _unit.Tick(Dt);
            Assert.IsTrue(_unit.Lit);
            Assert.AreEqual("== SETTINGS ==  PG 1/3", _title.text, "back on");
            StringAssert.EndsWith("[MODERN]", _lines[0].text);
            Assert.IsFalse(_phosphor.HasPropertyBlock(), "the glow back");
        }

        // The standby page (design 12.2): the unit's name, PULL TO OPEN on the middle row, the rest blank, dimmed.
        void AssertStandby(string state, Color bright)
        {
            Assert.IsTrue(_unit.Lit, state + ": lit (powered)");
            Assert.IsTrue(_unit.Standby, state + ": standby");
            Assert.AreEqual("== SETTINGS ==", _title.text, state + ": the unit's name");
            for (int i = 0; i < 5; i++)
                Assert.AreEqual(i == 2 ? "       PULL TO OPEN       " : "", _lines[i].text, state + ": line " + i);
            AssertColour(Dimmed(bright), _lines[2].color, state + ": the line dimmed");
            AssertColour(Dimmed(bright), _title.color, state + ": the title dimmed");
        }

        void AssertMenu(string state, Color bright)
        {
            Assert.IsTrue(_unit.Lit, state + ": lit");
            Assert.IsFalse(_unit.Standby, state + ": not standby");
            Assert.AreEqual("== SETTINGS ==  PG 1/3", _title.text, state + ": the menu's title");
            StringAssert.EndsWith("[MODERN]", _lines[0].text, state + ": the menu's first row");
            AssertColour(bright, _lines[0].color, state + ": full brightness");
            AssertColour(bright, _title.color, state + ": the title at full brightness");
        }

        static Color Dimmed(Color c) => new Color(c.r * SettingsScreen.StandbyDim, c.g * SettingsScreen.StandbyDim, c.b * SettingsScreen.StandbyDim, c.a);

        static void AssertColour(Color want, Color got, string what)
        {
            Assert.AreEqual(want.r, got.r, 0.01f, what + " (r)");
            Assert.AreEqual(want.g, got.g, 0.01f, what + " (g)");
            Assert.AreEqual(want.b, got.b, 0.01f, what + " (b)");
            Assert.AreEqual(want.a, got.a, 0.01f, what + " (a)");
        }

        [Test]
        public void Stowed_Powered_ShowsStandby_KeysDead()
        {
            // Design 12.2 (replaces 6.3's "stowed stays lit with the menu"): stowed and powered, a dim
            // standby page; the keys dead; the tube's glow on.
            Color bright = _lines[0].color;
            PowerUp(_power);
            _arm.Value = 0f;
            _unit.Tick(Dt);
            Assert.IsTrue(_arm.IsStowed, "the rig: stowed");
            AssertStandby("stowed", bright);
            Assert.IsFalse(_phosphor.HasPropertyBlock(), "the glow on");
            AssertPressesChangeNothing("stowed");
            AssertStandby("stowed, after the presses", bright);

            // On its way home (let go near home): standby too, from the menu.
            MakeLive();
            AssertMenu("out", bright);
            _arm.Value = 0f;
            Vector3 grip = _screenJoint.TransformPoint(Grip);
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, grip));
            Vector3 out8 = grip + _root.transform.TransformDirection(0.08f, 0.02f, 0f);
            for (int k = 0; k < 40; k++) { _arm.Drag(Hand.Left, out8); _arm.Tick(Dt); }
            _arm.EndGrab(Hand.Left);
            _arm.Tick(Dt);
            Assert.IsTrue(_arm.IsHomeBound, "the rig: on its way home");
            _unit.Tick(Dt);
            AssertStandby("going home", bright);
        }

        [Test]
        public void Out_ShowsMenu()
        {
            // Owner, 2026-12-06: the menu as soon as the screen leaves the cradle (held or not); the keys
            // stay dead until it is let go and still.
            Color bright = _lines[0].color;
            PowerUp(_power);
            _arm.Value = 0f;
            _unit.Tick(Dt);
            AssertStandby("stowed", bright);

            Vector3 grip = _screenJoint.TransformPoint(Grip);
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, grip));
            Vector3 far = grip + _root.transform.TransformDirection(0.10f, 0.12f, 0.08f);
            for (int k = 0; k < 60; k++) { _arm.Drag(Hand.Left, far); _arm.Tick(Dt); }
            Assert.IsTrue(_arm.IsOut && _arm.IsHeld, "the rig: pulled out, still held");
            _unit.Tick(Dt);
            AssertMenu("pulled out, held", bright);
            Assert.IsFalse(_unit.Live, "held: keys dead");

            _arm.EndGrab(Hand.Left);
            Settle(_arm);
            _unit.Tick(Dt);
            AssertMenu("let go, still", bright);
            Assert.IsTrue(_unit.Live);

            // Back in the cradle, then out again.
            _arm.Value = 0f;
            _unit.Tick(Dt);
            AssertStandby("stowed again", bright);
            _arm.Value = 1f;
            _unit.Tick(Dt);
            AssertMenu("out again", bright);
        }

        [Test]
        public void Unpowered_Dark()
        {
            // No power: dark, stowed or out, standby or not.
            _power.ColdStart();
            _arm.Value = 0f;
            _unit.Tick(Dt);
            Assert.IsFalse(_unit.Lit, "stowed, unpowered");
            Assert.IsFalse(_unit.Standby, "dark is not standby");
            Assert.AreEqual("", _title.text, "stowed: title dark");
            for (int i = 0; i < 5; i++) Assert.AreEqual("", _lines[i].text, "stowed: line " + i + " dark");
            Assert.IsTrue(_phosphor.HasPropertyBlock(), "stowed: the glow down");

            _arm.Value = 1f;
            Settle(_arm);
            _unit.Tick(Dt);
            Assert.IsFalse(_unit.Lit, "out, unpowered");
            Assert.AreEqual("", _title.text, "out: title dark");
            for (int i = 0; i < 5; i++) Assert.AreEqual("", _lines[i].text, "out: line " + i + " dark");

            // Powered up while stowed: the standby page, dimmed.
            Color bright = _lines[0].color;
            _arm.Value = 0f;
            PowerUp(_power);
            _unit.Tick(Dt);
            AssertStandby("powered up stowed", bright);
        }

        [Test]
        public void Tick_NoGarbage()
        {
            MakeLive();
            _unit.Press(ScreenKey.Row0);
            _unit.Press(ScreenKey.Down);   // warm up: a flash
            Ticks(0.5f);

            // The profiler's "GC Allocated In Frame" (as ScreenTextTests), a 1 KB positive control, the
            // least of three runs. Each run: 1,000 ticks with a key press every 100 (UP, UP, DOWN, DOWN on
            // DRIVE: a step, then an end of list that flashes inside Tick) and a step from outside the keys
            // every 100 (the whole screen redrawn inside Tick). Only ticks that write no text are counted:
            // in the Editor TMP's SetText mirrors the text into a string for the Inspector (#if UNITY_EDITOR,
            // ~150 B a call; 0 B in a player build, Plan 2 Task 13). The writes are counted instead: the
            // change frames only, never an idle one.
            using (var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
            {
                long start = gc.CurrentValue;
                var control = new byte[1024];
                Assert.GreaterOrEqual(gc.CurrentValue - start, 1024, "the counter must see a known 1 KB allocation");
                GC.KeepAlive(control);

                long least = long.MaxValue;
                int writeTicks = 0;
                for (int run = 0; run < 3; run++)
                {
                    long bytes = 0;
                    writeTicks = 0;
                    for (int n = 0; n < 1000; n++)
                    {
                        if (n % 100 == 0) _unit.Press((n / 100) % 4 < 2 ? ScreenKey.Up : ScreenKey.Down);
                        if (n % 100 == 50) _model.Step(SettingId.Twist, (n / 100) % 2 == 0 ? +1 : -1);
                        int redraws = _unit.Redraws;
                        long before = gc.CurrentValue;
                        _unit.Tick(Dt);
                        long after = gc.CurrentValue;
                        if (_unit.Redraws != redraws) writeTicks++;
                        else bytes += after - before;
                    }
                    least = Math.Min(least, bytes);
                }
                Assert.AreEqual(0, least, "bytes allocated by the ticks that write no text (least of 3 runs)");
                // 10 outside steps, and five or six flashes of 3 changes each inside Tick (lit, dark, lit).
                Assert.LessOrEqual(writeTicks, 28, "text written only on the change frames");
                Assert.GreaterOrEqual(writeTicks, 10, "the outside steps redraw in Tick");
            }
        }

        [Test]
        public void NoPower_IsPowered()
        {
            // The showcase stand has no mech: a unit with no MechPower runs as powered.
            _unit.Bind(_model, _arm, null);
            _arm.Value = 1f;
            Settle(_arm);
            _unit.Tick(Dt);
            Assert.IsTrue(_unit.Live && _unit.Lit);
        }

        [Test]
        public void Prefab_HasNamePlate()
        {
            // Design 12.2: a stamped plate on the housing's top edge names the unit, in the kit's lettering
            // (bold, the cockpit's label face; owner 2026-12-06), riding with the screen.
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Transform screen = null;
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == "Screen") screen = t;
                Assert.IsNotNull(screen, "the Screen joint");
                Transform plate = screen.Find("NamePlate");
                Assert.IsNotNull(plate, "Screen/NamePlate: it swings with the screen");
                Transform box = plate.Find("Plate");
                Assert.IsNotNull(box, "NamePlate/Plate: the stamped metal");
                Assert.IsNotNull(box.GetComponent<MeshRenderer>(), "the plate is a part you can see");
                Assert.IsNull(box.GetComponent<Collider>(), "no collider: nothing to catch a hand or the arm");

                var text = plate.GetComponentInChildren<TextMeshPro>(true);
                Assert.IsNotNull(text, "the plate's lettering");
                Assert.AreEqual("SETTINGS", text.text);
                Assert.IsTrue((text.fontStyle & FontStyles.Bold) != 0, "stamped bold");
                Assert.AreNotEqual("VT323 SDF", text.font != null ? text.font.name : "", "kit lettering, not the screen's terminal face");

                // On the housing's front, in the strip over the tube's frame (housing top 0.218, frame top
                // 0.204, front -0.032), inside the housing's width, and facing the pilot as the glass does.
                Vector3 p = screen.InverseTransformPoint(plate.position);
                Assert.Greater(p.y, 0.204f, "above the tube's frame");
                Assert.Less(p.y, 0.218f, "below the housing's top");
                Assert.Less(Mathf.Abs(p.x), 0.10f, "clear of the corner rivets and the grips");
                Assert.Less(p.z, -0.032f, "proud of the housing's front");
                Assert.Greater(p.z, -0.036f, "but only just");
                Vector3 facing = screen.InverseTransformDirection(text.transform.forward);
                Assert.Greater(facing.z, 0.99f, "the lettering reads from the glass side (TMP reads from its -Z, where the pilot is)");
                text.ForceMeshUpdate();
                Vector3 size = text.textBounds.size;
                Assert.Greater(size.y, 0.004f, "letters big enough to read at arm's length");
                Assert.Less(size.x * text.transform.lossyScale.x, 0.11f, "and the word fits the strip");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [Test]
        public void Prefab_KeysAndTextWired()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var unit = root.GetComponent<SettingsScreen>();
                Assert.IsNotNull(unit, "SettingsScreen on the unit's root");
                var arm = root.GetComponent<SwingArm>();
                PowerUp(_power);
                var model = new SettingsModel();
                unit.Bind(model, arm, _power);
                arm.Value = 1f;
                Settle(arm);
                unit.Tick(Dt);
                Assert.IsTrue(unit.Live);

                PushButton Key(string name)
                {
                    foreach (var b in root.GetComponentsInChildren<PushButton>(true))
                        if (b.name == "Key_" + name) return b;
                    Assert.Fail("no Key_" + name);
                    return null;
                }

                Key("KeyRow1").onPressed.Invoke();
                Key("KeyUp").onPressed.Invoke();
                Assert.AreEqual(1, model.Get(SettingId.Twist), "KeyRow1 + KeyUp");
                Key("KeyDown").onPressed.Invoke();
                Assert.AreEqual(0, model.Get(SettingId.Twist), "KeyDown");
                Key("KeyRow4").onPressed.Invoke();
                Key("KeyUp").onPressed.Invoke();
                Assert.AreEqual(1, model.Get(SettingId.Range), "KeyRow4");
                Key("KeyReset").onPressed.Invoke();
                Assert.AreEqual(0, model.Get(SettingId.Range), "KeyReset");
                Key("KeyPage").onPressed.Invoke();
                Assert.AreEqual(1, unit.Menu.Page, "KeyPage");

                Transform Text(string name)
                {
                    foreach (var t in root.GetComponentsInChildren<TextMeshPro>(true)) if (t.name == name) return t.transform;
                    return null;
                }

                Assert.AreEqual("== SETTINGS ==  PG 2/3", Text("Title").GetComponent<TextMeshPro>().text);
                StringAssert.StartsWith("> INVERT PITCH", Text("Line0").GetComponent<TextMeshPro>().text);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}

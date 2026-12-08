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
        MeshRenderer _cursor;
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
            for (int i = 0; i < 5; i++) _lines[i] = Child("Line" + i, _screenJoint, new Vector3(0f, -0.02f * i, 0f)).gameObject.AddComponent<TextMeshPro>();
            var display = Child("Display", _screenJoint, Vector3.zero).gameObject;
            display.AddComponent<MeshFilter>();
            _phosphor = display.AddComponent<MeshRenderer>();
            // The cursor: a quad one cell wide, placed by the builder on Line0's first cell.
            var cursor = Child("Cursor", _screenJoint, CursorAtLine0);
            cursor.localScale = new Vector3(CursorCell, 0.006f, 1f);
            cursor.gameObject.AddComponent<MeshFilter>();
            _cursor = cursor.gameObject.AddComponent<MeshRenderer>();
            _keys = new PushButton[10];
            for (int i = 0; i < 10; i++) _keys[i] = Child("Key" + (ScreenKey)i, _screenJoint, Vector3.zero).gameObject.AddComponent<PushButton>();

            _powerGo = new GameObject("Power");
            _power = _powerGo.AddComponent<MechPower>();
            _power.Init();

            _model = new SettingsModel();
            _unit = _root.AddComponent<SettingsScreen>();
            _unit.BindView(_title, _lines, _phosphor);
            _unit.BindKeys(_keys);
            _unit.BindCursor(_cursor);
            _unit.Bind(_model, _arm, _power);
        }

        const float CursorCell = 0.004f;
        static readonly Vector3 CursorAtLine0 = new Vector3(-0.05f, 0.001f, 0.0002f);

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
            Vector3 moved = _arm.GripWorld(0.6f);   // off the latch, along the path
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
            Vector3 out8 = _arm.GripWorld(0.12f);   // out of the cradle, under HomeAt
            for (int k = 0; k < 40; k++) { _arm.Drag(Hand.Left, out8); _arm.Tick(Dt); }
            _arm.EndGrab(Hand.Left);
            _arm.Tick(Dt);   // the return assist is home in a few frames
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
            _unit.Press(ScreenKey.Row0);   // page 3: RECENTER SEAT alone (design 13)
            Assert.AreEqual(MenuResult.Ran, _unit.Press(ScreenKey.Up), "RECENTER SEAT runs");
            StringAssert.StartsWith("> RECENTER SEAT", _lines[0].text);
            StringAssert.EndsWith("[DONE]", _lines[0].text);
            Assert.AreEqual(ScreenText.Width, _lines[0].text.Length);
            Ticks(0.9f);
            StringAssert.EndsWith("[DONE]", _lines[0].text, "still DONE at 0.9 s");
            Ticks(0.2f);
            Assert.AreEqual("> RECENTER SEAT", _lines[0].text.TrimEnd(), "the label alone after 1 s");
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
                Assert.AreEqual(i == 2 ? "      PULL TO OPEN        " : "", _lines[i].text, state + ": line " + i);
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
            Vector3 out8 = _arm.GripWorld(0.12f);   // out of the cradle, under HomeAt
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
            var off = new MaterialPropertyBlock();
            _phosphor.GetPropertyBlock(off);
            // HasFloat: an unset property also reads 0 (a mutant that never set the grain passed).
            Assert.IsTrue(off.HasFloat("_Grain") && off.GetFloat("_Grain") == 0f, "a dead tube is still: grain set to 0");
            Assert.IsTrue(off.HasFloat("_RollStrength") && off.GetFloat("_RollStrength") == 0f, "no band");
            AssertCursor(false, "no cursor");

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

        static Color Inactive(Color c) => new Color(c.r * SettingsScreen.InactiveDim, c.g * SettingsScreen.InactiveDim, c.b * SettingsScreen.InactiveDim, c.a);

        [Test]
        public void Line_InactiveRow_Dim_AndBrightAgain()
        {
            // Design 13.2 (owner, 2026-12-08): with AIM on STICK the LOCK CONE row is dim and won't pick.
            MakeLive();
            Color bright = _lines[3].color;
            _unit.Press(ScreenKey.Row2);
            Assert.AreEqual(MenuResult.Changed, _unit.Press(ScreenKey.Up), "AIM to STICK");
            _unit.Tick(Dt);
            AssertColour(Inactive(bright), _lines[3].color, "LOCK CONE dim");
            AssertColour(bright, _lines[2].color, "AIM itself bright");
            StringAssert.EndsWith("[MEDIUM]", _lines[3].text, "its value still shown");

            int dull = _unit.DullClicks;
            Assert.AreEqual(MenuResult.Unavailable, _unit.Press(ScreenKey.Row3));
            Assert.AreEqual(dull + 1, _unit.DullClicks, "the dull click");
            StringAssert.StartsWith("> AIM", _lines[2].text, "the pick stays on AIM");

            _unit.Press(ScreenKey.Page);   // page 2's fourth row (VIGNETTE) counts: the dim follows the row, not the slot
            _unit.Tick(Dt);
            AssertColour(bright, _lines[3].color, "page 2, row 4 bright");
            _unit.Press(ScreenKey.Page);
            _unit.Press(ScreenKey.Page);   // back to page 1
            _unit.Tick(Dt);
            AssertColour(Inactive(bright), _lines[3].color, "page 1 again: LOCK CONE still dim");

            _unit.Press(ScreenKey.Row2);
            Assert.AreEqual(MenuResult.Changed, _unit.Press(ScreenKey.Down), "AIM back to STICK+LOCK");
            _unit.Tick(Dt);
            AssertColour(bright, _lines[3].color, "LOCK CONE bright again");
            Assert.AreEqual(MenuResult.Picked, _unit.Press(ScreenKey.Row3), "and it picks");
        }

        [Test]
        public void Tick_NoGarbage_OutsideRewrites()
        {
            MakeLive();
            _unit.Press(ScreenKey.Row0);
            _unit.Press(ScreenKey.Down);   // warm up: a flash
            _unit.Press(ScreenKey.Page);   // and a type-on
            Ticks(0.5f);

            // The profiler's "GC Allocated In Frame" (as ScreenTextTests), a 1 KB positive control, the
            // least of three runs. Each run: 1,000 ticks with a key press every 100 (UP, UP, DOWN, DOWN on
            // row 0: a step, then an end of list that flashes inside Tick), a step from outside the keys
            // every 100 (the whole screen redrawn inside Tick), and (Task 12) a page change every 100 (a
            // type-on run inside Tick); the cursor blinks on row 0 throughout. The type-on and blink ticks
            // write no text (TMP's visible count, the quad's enabled), so they are counted. Only ticks that write no text are counted:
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
                int writeTicks = 0, typeTicks = 0, blinkEdges = 0;
                for (int run = 0; run < 3; run++)
                {
                    long bytes = 0;
                    writeTicks = typeTicks = blinkEdges = 0;
                    for (int n = 0; n < 1000; n++)
                    {
                        if (n % 100 == 0) _unit.Press((n / 100) % 4 < 2 ? ScreenKey.Up : ScreenKey.Down);
                        if (n % 100 == 50) _model.Step(SettingId.Twist, (n / 100) % 2 == 0 ? +1 : -1);
                        if (n % 100 == 75) _unit.Press(ScreenKey.Page);
                        if (n % 100 == 25) _model.Step(SettingId.Aim, (n / 100) % 2 == 0 ? +1 : -1);   // LOCK CONE dims and lights (design 13.2)
                        int redraws = _unit.Redraws;
                        bool typing = _unit.TypingOn, shown = _unit.CursorShown;
                        long before = gc.CurrentValue;
                        _unit.Tick(Dt);
                        long after = gc.CurrentValue;
                        if (_unit.Redraws != redraws) writeTicks++;
                        else
                        {
                            bytes += after - before;
                            if (typing) typeTicks++;
                            if (_unit.CursorShown != shown) blinkEdges++;
                        }
                    }
                    least = Math.Min(least, bytes);
                }
                Assert.GreaterOrEqual(typeTicks, 100, "type-on ticks measured (10 page changes, ~15 ticks each)");
                Assert.GreaterOrEqual(blinkEdges, 40, "blink edges measured");
                Assert.AreEqual(0, least, "bytes allocated by the ticks that write no text (least of 3 runs)");
                // 10 + 10 outside steps (TWIST, AIM), and five or six flashes of 3 changes each inside Tick (lit, dark, lit).
                Assert.LessOrEqual(writeTicks, 50, "text written only on the change frames");
                Assert.GreaterOrEqual(writeTicks, 10, "the outside steps redraw in Tick");
            }
        }

        // Task 12 (design 12.3; owner 2026-12-06 'A, A, A, A'): a live tube.

        // Where the cursor's quad should be for a cell: the builder's place on Line0, moved to the row's
        // line and along it a cell per column.
        void AssertCursorAt(int row, int col, string what)
        {
            Assert.AreEqual(row, _unit.CursorRow, what + ": row");
            Assert.AreEqual(col, _unit.CursorCol, what + ": column");
            Vector3 want = _lines[row].transform.localPosition + CursorAtLine0 + new Vector3(col * CursorCell, 0f, 0f);
            Assert.Less(Vector3.Distance(want, _cursor.transform.localPosition), 1e-5f, what + ": the quad on the cell");
        }

        void AssertCursor(bool shown, string what)
        {
            Assert.AreEqual(shown, _unit.CursorShown, what);
            Assert.AreEqual(shown, _cursor.enabled, what + " (the quad)");
        }

        Color CursorColour()
        {
            var block = new MaterialPropertyBlock();
            _cursor.GetPropertyBlock(block);
            return block.GetColor("_BaseColor");
        }

        [Test]
        public void Cursor_BlinksOnPickedRow()
        {
            // The pick marker is the cursor: a solid block over the '>' cell, then the '>', at 2 Hz (on
            // 0.25 s, off 0.25 s). A pick shows it at once. Blinking rewrites no text.
            Color bright = _lines[0].color;
            MakeLive();
            Ticks(0.3f);   // the power-up's type-on done
            AssertCursor(false, "nothing picked: no cursor");

            _unit.Press(ScreenKey.Row1);
            int written = _unit.Redraws;
            AssertCursor(true, "a pick: on at once");
            AssertCursorAt(1, 0, "the picked row's marker");
            AssertColour(bright, CursorColour(), "the text's own colour");
            _unit.Tick(0.2f);
            AssertCursor(true, "0.2 s: on");
            _unit.Tick(0.1f);
            AssertCursor(false, "0.3 s: off");
            _unit.Tick(0.1f);
            AssertCursor(false, "0.4 s: off");
            _unit.Tick(0.15f);
            AssertCursor(true, "0.55 s: on again");
            _unit.Tick(0.25f);
            AssertCursor(false, "0.8 s: off");
            Assert.AreEqual(written, _unit.Redraws, "blinking rewrites no text");

            _unit.Press(ScreenKey.Row3);
            AssertCursor(true, "a new pick: on at once");
            AssertCursorAt(3, 0, "moved to the new row");
            _unit.Press(ScreenKey.Up);
            AssertCursorAt(3, 0, "a value change leaves it");

            _power.ColdStart();
            _unit.Tick(Dt);
            AssertCursor(false, "dark: no cursor");
            Ticks(0.6f);
            AssertCursor(false, "and it stays off");
        }

        [Test]
        public void Cursor_OnStandby_AfterPullToOpen()
        {
            // Owner ruling 2: standby has a cursor too, one space after PULL TO OPEN, dimmed with the page.
            Color bright = _lines[0].color;
            PowerUp(_power);
            _arm.Value = 0f;
            _unit.Tick(Dt);
            Assert.IsTrue(_unit.Standby);
            Assert.IsTrue(_unit.TypingOn, "the standby page types on");
            AssertCursor(false, "no cursor while typing");
            Ticks(0.3f);
            Assert.IsFalse(_unit.TypingOn);
            Assert.IsTrue(ScreenText.CursorCell(_unit.Menu, true, out int row, out int col));
            AssertCursor(true, "typed: the cursor on");
            AssertCursorAt(row, col, "after PULL TO OPEN");
            AssertColour(Dimmed(bright), CursorColour(), "dimmed with the page");

            int edges = 0, written = _unit.Redraws;
            bool was = _unit.CursorShown;
            for (int k = 0; k < 60; k++)
            {
                _unit.Tick(Dt);
                if (_unit.CursorShown != was) edges++;
                was = _unit.CursorShown;
            }
            Assert.AreEqual(4, edges, "1 s at 2 Hz: four edges");
            Assert.AreEqual(written, _unit.Redraws, "no text rewritten");

            // Out: the menu types on, nothing picked, no cursor; a pick brings it back at full brightness.
            _arm.Value = 1f;
            Settle(_arm);
            _unit.Tick(Dt);
            Assert.IsFalse(_unit.Standby);
            Assert.IsTrue(_unit.TypingOn, "standby to menu types on");
            Ticks(0.3f);
            AssertCursor(false, "the menu, nothing picked");
            _unit.Press(ScreenKey.Row2);
            AssertCursor(true, "picked");
            AssertColour(bright, CursorColour(), "full brightness");
        }

        // Rows type on one after another, each over RowTypeSeconds, character by character; the title at once.
        void AssertTypedAt(float t, string what)
        {
            for (int k = 0; k < 5; k++)
            {
                float start = k * SettingsScreen.RowTypeSeconds, end = start + SettingsScreen.RowTypeSeconds;
                int v = _lines[k].maxVisibleCharacters;
                if (t <= start - 1e-3f) Assert.AreEqual(0, v, what + " t=" + t + ": row " + k + " not begun");
                else if (t >= end + 1e-3f) Assert.GreaterOrEqual(v, ScreenText.Width, what + " t=" + t + ": row " + k + " complete");
                else if (t > start + 0.01f && t < end - 0.01f)
                {
                    Assert.Greater(v, 0, what + " t=" + t + ": row " + k + " part typed");
                    Assert.Less(v, ScreenText.Width, what + " t=" + t + ": row " + k + " part typed");
                }
            }
            Assert.GreaterOrEqual(_title.maxVisibleCharacters, ScreenText.Width, what + ": the title at once");
        }

        void AssertAllShown(string what)
        {
            Assert.IsFalse(_unit.TypingOn, what + ": done");
            for (int k = 0; k < 5; k++) Assert.GreaterOrEqual(_lines[k].maxVisibleCharacters, ScreenText.Width, what + ": row " + k);
            Assert.GreaterOrEqual(_title.maxVisibleCharacters, ScreenText.Width, what + ": the title");
        }

        [Test]
        public void PageChange_TypesOn()
        {
            Assert.AreEqual(5 * SettingsScreen.RowTypeSeconds, SettingsScreen.TypeOnSeconds, 1e-6f, "five rows in the page's time");
            MakeLive();
            Assert.IsTrue(_unit.TypingOn, "power-up types the page on");
            Ticks(0.3f);
            AssertAllShown("after power-up");

            _unit.Press(ScreenKey.Row0);
            _unit.Press(ScreenKey.Up);
            Assert.IsFalse(_unit.TypingOn, "a pick or a value change does not type on");

            _unit.Press(ScreenKey.Page);
            Assert.IsTrue(_unit.TypingOn, "a page change types on");
            StringAssert.StartsWith("> INVERT PITCH", _lines[0].text, "the text is whole; only its showing is held back");
            AssertTypedAt(0f, "page 2");
            AssertCursor(false, "no cursor while typing");
            const float step = 0.005f;
            float t = 0f;
            for (int n = 0; n < 56; n++)
            {
                _unit.Tick(step);
                t += step;
                AssertTypedAt(t, "page 2");
            }
            AssertAllShown("page 2 after 0.28 s");
            AssertCursor(true, "typed: the cursor on the picked row");

            // A type-on that ends inside one long tick (a hitch) still shows the cursor on at once.
            _unit.Press(ScreenKey.Page);
            _unit.Tick(0.3f);
            AssertAllShown("one 0.3 s tick");
            AssertCursor(true, "on at once after a long tick");

            // A key during type-on finishes it at once, and still does its job.
            _unit.Press(ScreenKey.Page);
            _unit.Tick(0.06f);
            Assert.IsTrue(_unit.TypingOn);
            Assert.AreEqual(MenuResult.Picked, _unit.Press(ScreenKey.Row1));
            AssertAllShown("a key mid-type");
            Assert.AreEqual(1, _unit.Menu.Picked, "the press still picked");
        }

        [Test]
        public void Material_HasLiveInputs()
        {
            // The shader's own clock drives the roll, the grain and the flicker: no script per frame.
            var face = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/ControlKit/Kit_ScreenPhosphor.mat");
            var sheet = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/ControlKit/Kit_ScreenScan.mat");
            Assert.IsNotNull(face);
            Assert.IsNotNull(sheet);
            foreach (string p in new[] { "_RollSpeed", "_RollStrength", "_Grain", "_GrainRate", "_Flicker" })
            {
                Assert.IsTrue(face.HasProperty(p), "the face's shader has " + p);
                Assert.IsTrue(sheet.HasProperty(p), "the sheet's shader has " + p);
            }
            // Owner ruling 4: a band about every 8 s at about 7 %; grain re-drawn about 20 times a second;
            // flicker about 3 %, on the sheet over the text so the letters flicker with the glass; faint.
            Assert.AreEqual(0.12f, face.GetFloat("_RollSpeed"), 0.03f, "one pass about every 8 s");
            Assert.AreEqual(0.07f, face.GetFloat("_RollStrength"), 0.02f, "the band about 7 %");
            Assert.Greater(face.GetFloat("_Grain"), 0f, "grain");
            Assert.AreEqual(20f, face.GetFloat("_GrainRate"), 5f, "the grain moves, about 20 times a second");
            Assert.AreEqual(1f, sheet.GetFloat("_Mode"), "the sheet is the overlay");
            Assert.Greater(sheet.GetFloat("_Flicker"), 0f, "the sheet flickers");
            Assert.LessOrEqual(sheet.GetFloat("_Flicker"), 0.04f, "faintly: no strobe");
            Assert.AreEqual(0f, face.GetFloat("_Flicker"), "the face doesn't flicker twice under the sheet");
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

        [Test]
        public void Prefab_CursorWired()
        {
            // The builder's cursor: a quad beside the text on the face, one cell wide, no collider, and on a
            // pick it covers the picked row's '>' as TMP lays it out.
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Transform Find(string name)
                {
                    foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
                    Assert.Fail("no " + name);
                    return null;
                }
                Transform cursor = Find("Cursor");
                var line0 = Find("Line0").GetComponent<TextMeshPro>();
                var line1 = Find("Line1").GetComponent<TextMeshPro>();
                var quad = cursor.GetComponent<MeshRenderer>();
                Assert.IsNotNull(quad, "a quad you can see");
                Assert.IsNotNull(quad.sharedMaterial, "with a material");
                Assert.IsNull(cursor.GetComponent<Collider>(), "no collider");
                Assert.AreEqual(line0.transform.parent, cursor.parent, "beside the lines on the face");
                float cell = line0.rectTransform.rect.width / ScreenText.Width;
                Assert.AreEqual(cell, cursor.localScale.x, cell * 0.1f, "one cell wide");
                float dz = cursor.localPosition.z - line0.transform.localPosition.z;
                Assert.Greater(dz, 0f, "behind the text (the pilot is on -Z): the '>' draws over it");
                Assert.Less(dz, 0.0004f, "and in front of the face");

                var unit = root.GetComponent<SettingsScreen>();
                var arm = root.GetComponent<SwingArm>();
                PowerUp(_power);
                unit.Bind(new SettingsModel(), arm, _power);
                arm.Value = 1f;
                Settle(arm);
                for (int k = 0; k < 30; k++) unit.Tick(Dt);
                unit.Press(ScreenKey.Row1);
                Assert.IsTrue(unit.CursorShown);
                Assert.IsTrue(quad.enabled, "shown");

                line1.ForceMeshUpdate();
                var ch = line1.textInfo.characterInfo[0];
                Assert.AreEqual('>', ch.character);
                Vector3 mid = line1.transform.TransformPoint((ch.bottomLeft + ch.topRight) * 0.5f);
                Vector3 off = cursor.parent.InverseTransformVector(mid - cursor.position);
                Assert.Less(Mathf.Abs(off.x), cell * 0.35f, "over the '>' across: " + off.x);
                Assert.Less(Mathf.Abs(off.y), cursor.localScale.y * 0.35f, "and up and down: " + off.y);
                // A block the size of the letter's box: covers the '>' top to bottom, no taller (not a bar).
                float h = ch.topRight.y - ch.bottomLeft.y;
                float bottom = cursor.localPosition.y - cursor.localScale.y * 0.5f - line1.transform.localPosition.y;
                float top = bottom + cursor.localScale.y;
                Assert.LessOrEqual(bottom, ch.bottomLeft.y + 0.05f * h, "covers the '>' at the bottom");
                Assert.GreaterOrEqual(top, ch.topRight.y - 0.05f * h, "and at the top");
                Assert.LessOrEqual(cursor.localScale.y, 1.25f * h, "a block, not a bar: " + cursor.localScale.y * 1000f + " mm for a " + h * 1000f + " mm letter");
                Assert.Less(cursor.localScale.y / cursor.localScale.x, 2.2f, "block proportions");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}

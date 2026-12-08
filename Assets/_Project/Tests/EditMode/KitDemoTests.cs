using System.Collections.Generic;
using System.Reflection;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Control kit Task 11: the showcase demo works every part through its states as a hand would
    /// (through each part's own rule: clicks, detents, gate, latch), and leaves alone a part a hand is on.
    /// One of each part, built as the parts' own tests build them; each frame ticks the demo, then the parts.
    /// </summary>
    public class KitDemoTests
    {
        const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Instance;
        const float Dt = 1f / 72f;

        GameObject _root;
        PokeSwitch _toggle;
        ThreeWaySwitch _threeWay;
        GuardedToggle _guarded;
        PushButton _button;
        RotaryKnob _rotary;
        RotaryKnob _spring;
        KeySwitch _keySwitch;
        RotaryKnob _barrel;
        KitLever _lever;
        PullHandle _pull;
        NeedleGauge _gauge;
        CautionPanel _caution;
        KitDemo _demo;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("DemoTest");
            Transform away = Child(_root.transform, "Away");
            away.localPosition = new Vector3(0f, 5f, 0f);
            var tips = _root.AddComponent<Fingertips>();
            tips.Bind(away, away, _ => false);

            _toggle = Poke("Toggle", tips, new Vector3(0f, 1f, 0f));
            _threeWay = MakeThreeWay(tips);
            _guarded = Guarded(tips);

            Transform buttonPart = Child(_root.transform, "Button");
            buttonPart.localPosition = new Vector3(0.3f, 1f, 0f);
            Transform cap = Child(buttonPart, "Cap");
            cap.localPosition = new Vector3(0f, 0.0105f, 0f);
            _button = buttonPart.gameObject.AddComponent<PushButton>();
            _button.Bind(cap, tips, latching: false);

            _rotary = Knob("Rotary", 5, 30f, -1);
            _spring = Knob("Spring", 3, 30f, 2);

            Transform keyPart = Child(_root.transform, "Key");
            Transform barrel = Child(keyPart, "Barrel");
            Transform seat = Child(barrel, "Keyhole");
            var key = new GameObject("KeyItem").AddComponent<XRGrabInteractable>();
            key.transform.SetParent(keyPart, false);
            _barrel = keyPart.gameObject.AddComponent<RotaryKnob>();
            _barrel.Bind(barrel, 2, 90f);
            _keySwitch = keyPart.gameObject.AddComponent<KeySwitch>();
            _keySwitch.Bind(_barrel, key, seat);
            Assert.IsTrue(_keySwitch.Seat(), "the key starts seated");

            Transform leverPart = Child(_root.transform, "Lever");
            Transform lever = Child(leverPart, "Arm");
            lever.localPosition = new Vector3(0f, 0.005f, 0f);
            _lever = leverPart.gameObject.AddComponent<KitLever>();
            _lever.Bind(lever, 30f, 0f);

            Transform pullPart = Child(_root.transform, "Pull");
            Transform handle = Child(pullPart, "Handle");
            _pull = pullPart.gameObject.AddComponent<PullHandle>();
            typeof(PullHandle).GetField("handle", F).SetValue(_pull, handle);
            typeof(PullHandle).GetField("maxTravel", F).SetValue(_pull, 0.035f);
            typeof(PullHandle).GetField("returnSpeed", F).SetValue(_pull, 0.3f);
            _pull.ResetPull();

            Transform gaugePart = Child(_root.transform, "Gauge");
            _gauge = gaugePart.gameObject.AddComponent<NeedleGauge>();
            _gauge.Bind(Child(gaugePart, "Needle"), Child(gaugePart, "Mark"), 240f, 0.8f);

            Transform cautionPart = Child(_root.transform, "Caution");
            var lamps = new KitLamp[8];
            for (int i = 0; i < 8; i++)
            {
                var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tile.transform.SetParent(cautionPart, false);
                lamps[i] = tile.AddComponent<KitLamp>();
                lamps[i].Bind(tile.GetComponent<MeshRenderer>(), -1, new Color(1f, 0.55f, 0.12f), 0.8f);
            }

            _caution = cautionPart.gameObject.AddComponent<CautionPanel>();
            _caution.Bind(lamps);

            _demo = _root.AddComponent<KitDemo>();
            _demo.Bind(new Component[] { _toggle, _threeWay, _guarded, _button, _rotary, _spring, _keySwitch, _lever, _pull, _gauge, _caution }, 6f);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        [Test]
        public void KitDemo_CyclesEveryPart()
        {
            bool toggled = false, threeWayed = false, guardedOn = false, coverOpened = false, rotated = false, sprang = false, levered = false, latched = false;
            int presses = 0, keyTurns = 0, pulls = 0;
            float gaugeLow = 1f, gaugeHigh = 0f;
            bool tileLit = false;
            bool toggleStart = _toggle.IsOn;
            ThreeWay threeStart = _threeWay.State;
            _button.onPressed.AddListener(() => presses++);
            _rotary.Changed += _ => rotated = true;
            _spring.Changed += i => { if (i == 2) sprang = true; };
            _keySwitch.onTurned.AddListener(on => { if (on) keyTurns++; });
            _lever.BandChanged += b => { if (b == 1) levered = true; };
            _pull.onPulled.AddListener(() => pulls++);

            int frames = Mathf.CeilToInt(6f / Dt) + 1;
            for (int f = 0; f < frames; f++)
            {
                Frame(Dt);
                toggled |= _toggle.IsOn != toggleStart;
                threeWayed |= _threeWay.State != threeStart;
                guardedOn |= _guarded.IsOn;
                coverOpened |= _guarded.CoverOpen;
                latched |= _pull.Travel > 0.5f * 0.035f;
                gaugeLow = Mathf.Min(gaugeLow, _gauge.Reading);
                gaugeHigh = Mathf.Max(gaugeHigh, _gauge.Reading);
                for (int i = 0; i < _caution.Count; i++) tileLit |= _caution.Get(i) != LampMode.Off;
            }

            Assert.IsTrue(toggled, "the toggle flicked");
            Assert.IsTrue(threeWayed, "the three-way moved");
            Assert.IsTrue(coverOpened, "the guard's cover opened");
            Assert.IsTrue(guardedOn, "the guarded switch came on");
            Assert.Greater(presses, 0, "the button clicked");
            Assert.IsTrue(rotated, "the rotary turned through a detent");
            Assert.IsTrue(sprang, "the spring rotary reached its spring position");
            Assert.Greater(keyTurns, 0, "the key turned to ON");
            Assert.IsTrue(levered, "the lever went over the gate to IDLE");
            Assert.IsTrue(latched, "the pull came out past half its travel");
            Assert.Greater(gaugeHigh - gaugeLow, 0.3f, "the needle swept");
            Assert.IsTrue(tileLit, "a caution tile lit");
        }

        [Test]
        public void KitDemo_SkipsPartWhileTouched()
        {
            int changes = 0;
            _rotary.Changed += _ => changes++;
            Assert.IsTrue(_rotary.BeginGrab(Hand.Right, Quaternion.identity), "a hand holds the rotary still");
            int index = _rotary.Index;
            for (int f = 0; f < Mathf.CeilToInt(12f / Dt); f++) Frame(Dt);
            Assert.AreEqual(0, changes, "the demo doesn't turn a knob a hand holds");
            Assert.AreEqual(index, _rotary.Index);
            Assert.AreEqual(0f, _rotary.Angle, 1e-4f, "nor drag it");

            // Let go: after a pause the demo takes it up again.
            _rotary.EndGrab(Hand.Right);
            for (int f = 0; f < Mathf.CeilToInt(12f / Dt); f++) Frame(Dt);
            Assert.Greater(changes, 0, "the demo turns it again once the hand has gone");
        }

        [Test]
        public void KitDemo_SkipsAToggleUnderAFingertip()
        {
            // A toggle's Flick has no guard of its own: only the demo's skip keeps it still.
            Transform tip = Child(_root.transform, "Tip");
            tip.position = _toggle.transform.TransformPoint(new Vector3(0f, 0.02f, 0f));
            Transform away = _root.transform.Find("Away");
            _root.GetComponent<Fingertips>().Bind(away, tip, _ => false);
            bool start = _toggle.IsOn;
            bool flicked = false;
            for (int f = 0; f < Mathf.CeilToInt(12f / Dt); f++)
            {
                Frame(Dt);
                flicked |= _toggle.IsOn != start;
            }

            Assert.IsTrue(_toggle.Touched, "the fingertip rests on the toggle");
            Assert.IsFalse(flicked, "the demo doesn't flick a toggle under a fingertip");
        }

        // ---- taken up again from where the hand left it (owner ruling D18, 2026-12-05; Phase C review 4) --

        // Runs the demo until done says the part is where we want it (at most 12 s).
        void RunUntil(System.Func<bool> done)
        {
            for (int f = 0; f < Mathf.CeilToInt(12f / Dt) && !done(); f++) Frame(Dt);
            Assert.IsTrue(done(), "the demo got the part there");
        }

        [Test]
        public void KitDemo_Resumed_ARotaryEasesFromItsStep_NoBurstOfClicks()
        {
            RunUntil(() => _rotary.Index == _rotary.Positions - 1);
            Assert.IsTrue(_rotary.BeginGrab(Hand.Right, Quaternion.identity));
            Frame(Dt);
            _rotary.EndGrab(Hand.Right);   // left at its top step
            int now = 0, most = 0;
            _rotary.Changed += _ => now++;
            float jump = 0f, last = _rotary.Angle;
            for (int f = 0; f < Mathf.CeilToInt(8f / Dt); f++)
            {
                now = 0;
                Frame(Dt);
                most = Mathf.Max(most, now);
                jump = Mathf.Max(jump, Mathf.Abs(_rotary.Angle - last));
                last = _rotary.Angle;
            }

            Assert.LessOrEqual(most, 1, "one step at a time, never a burst of clicks in a frame");
            Assert.That(jump, Is.LessThan(10f), "no snap back to the start");
        }

        [Test]
        public void KitDemo_Resumed_ALeverEasesFromIdle()
        {
            RunUntil(() => _lever.Band == 1 && _lever.Normalized > 0.55f);
            Assert.IsTrue(_lever.BeginGrab(Hand.Right, _lever.transform.position));
            Frame(Dt);
            _lever.EndGrab(Hand.Right);   // left in IDLE
            float jump = 0f, last = _lever.Normalized;
            for (int f = 0; f < Mathf.CeilToInt(8f / Dt); f++)
            {
                Frame(Dt);
                jump = Mathf.Max(jump, Mathf.Abs(_lever.Normalized - last));
                last = _lever.Normalized;
            }

            Assert.That(jump, Is.LessThan(0.05f), "it comes back from IDLE, not snapped to CUTOFF");
        }

        [Test]
        public void KitDemo_Resumed_ALatchedHandleIsntSnappedIn()
        {
            typeof(PullHandle).GetField("latching", F).SetValue(_pull, true);
            typeof(PullHandle).GetField("latchAt", F).SetValue(_pull, 0.8f);
            _pull.ResetPull();
            RunUntil(() => _pull.IsLatched && !_pull.IsHeld && Mathf.Abs(_pull.Pull01 - 0.8f) < 0.02f);
            var hand = new GameObject("Hand").AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>();
            try
            {
                var enter = new UnityEngine.XR.Interaction.Toolkit.HoverEnterEventArgs { interactorObject = hand, interactableObject = _pull };
                ((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRHoverInteractable)_pull).OnHoverEntering(enter);
                Assert.IsTrue(_pull.Touched, "a hand at it");
                Frame(Dt);
                var exit = new UnityEngine.XR.Interaction.Toolkit.HoverExitEventArgs { interactorObject = hand, interactableObject = _pull };
                ((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRHoverInteractable)_pull).OnHoverExiting(exit);
                Assert.IsFalse(_pull.Touched);
            }
            finally
            {
                Object.DestroyImmediate(hand.gameObject);
            }

            float drop = 0f, last = _pull.Pull01;
            for (int f = 0; f < Mathf.CeilToInt(8f / Dt); f++)
            {
                Frame(Dt);
                drop = Mathf.Max(drop, last - _pull.Pull01);
                last = _pull.Pull01;
            }

            // Springing back onto its latch after the demo's own full pull drops ~0.12 a frame; unlatched by
            // a drive to 0, it dropped 0.8 at once.
            Assert.That(drop, Is.LessThan(0.2f), "taken up from the latch, not unlatched and snapped in");
        }

        [Test]
        public void KitDemo_Resumed_ASwitchLeftOnIsntFlickedStraightBack()
        {
            Transform tip = Child(_root.transform, "Tip");
            tip.position = _toggle.transform.TransformPoint(new Vector3(0f, 0.02f, 0f));
            Transform away = _root.transform.Find("Away");
            _root.GetComponent<Fingertips>().Bind(away, tip, _ => false);
            Frame(Dt);
            Assert.IsTrue(_toggle.Touched);
            _toggle.Set(!_toggle.IsOn, false);   // the hand flicked it
            tip.position = away.position;
            int flicks = 0;
            bool was = _toggle.IsOn;
            for (int f = 0; f < Mathf.CeilToInt(7.9f / Dt); f++)   // the 2 s wait and one 6 s loop
            {
                Frame(Dt);
                if (_toggle.IsOn != was) flicks++;
                was = _toggle.IsOn;
            }

            Assert.AreEqual(1, flicks, "taken up where the hand left it: it changes once in the loop, not flicked straight back first");
        }

        [Test]
        public void KitDemo_AChainStillSwinging_IsntPulledStraight()
        {
            Transform part = Child(_root.transform, "Chain");
            part.position = new Vector3(2f, 1.8f, 0f);
            var links = new Transform[6];
            for (int i = 0; i < 6; i++)
            {
                links[i] = Child(part, "Link_" + i);
                links[i].localPosition = new Vector3(0f, 0.030f - 0.012f * i, 0f);
            }

            Transform handle = Child(part, "Handle");
            handle.localPosition = new Vector3(0f, 0.030f - 0.012f * 6, 0f);
            var pull = part.gameObject.AddComponent<PullHandle>();
            typeof(PullHandle).GetField("handle", F).SetValue(pull, handle);
            typeof(PullHandle).GetField("maxTravel", F).SetValue(pull, 0.03f);
            typeof(PullHandle).GetField("returnSpeed", F).SetValue(pull, 0.25f);
            pull.ResetPull();
            var chain = part.gameObject.AddComponent<ChainPull>();
            chain.Bind(pull, links, handle, Vector3.zero);
            _demo.Bind(new Component[] { chain }, 6f);

            bool pulledSwinging = false;
            for (int f = 0; f < Mathf.CeilToInt(6f / Dt); f++)
            {
                if (f <= 4) chain.HandAt(0, part.TransformPoint(new Vector3(-0.06f + 0.03f * f, -0.025f, 0f)));   // a smack
                float swing = chain.Swing;   // held, the chain is pulled straight at once: look before
                _demo.Tick(Dt);
                pull.Step(Dt);
                pulledSwinging |= pull.IsHeld && swing > 0.15f;
                chain.Tick(Dt, pull.IsHeld, pull.Travel);
            }

            Assert.IsFalse(pulledSwinging, "the demo waits for a swinging chain to settle before pulling it");
        }

        [Test]
        public void KitDemo_Stopped_MovesNothing()
        {
            _demo.Running = false;
            int changes = 0;
            _rotary.Changed += _ => changes++;
            bool toggleStart = _toggle.IsOn;
            for (int f = 0; f < Mathf.CeilToInt(6f / Dt); f++) Frame(Dt);
            Assert.AreEqual(0, changes);
            Assert.AreEqual(toggleStart, _toggle.IsOn);
        }

        [Test]
        public void KitDemo_NoGC_AfterFirstLoop()
        {
            for (int f = 0; f < Mathf.CeilToInt(6.5f / Dt); f++) Frame(Dt);
            // As KitLamp_NoGC_AfterFirstFrame: the profiler's "GC Allocated In Frame", a 1 KB positive
            // control, the least of three windows.
            using (var gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame"))
            {
                long start = gc.CurrentValue;
                var control = new byte[1024];
                Assert.GreaterOrEqual(gc.CurrentValue - start, 1024, "the counter must see a known 1 KB allocation");
                System.GC.KeepAlive(control);
                long least = long.MaxValue;
                for (int window = 0; window < 3; window++)
                {
                    long before = gc.CurrentValue;
                    for (int f = 0; f < 150; f++) _demo.Tick(Dt);
                    least = System.Math.Min(least, gc.CurrentValue - before);
                }

                Assert.AreEqual(0, least, "bytes allocated by 150 demo frames (least of 3 windows)");
            }
        }

        // ---- helpers -------------------------------------------------------------------------------

        void Frame(float dt)
        {
            _demo.Tick(dt);
            _toggle.Tick(dt);
            _threeWay.Tick(dt);
            _button.Tick(dt);
            _rotary.Tick(dt);
            _spring.Tick(dt);
            _barrel.Tick(dt);
            _lever.Tick(dt);
            _pull.Step(dt);
            _gauge.Tick(dt);
            _caution.Tick(_t += dt);
        }

        float _t;

        static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        PokeSwitch Poke(string name, Fingertips tips, Vector3 at, Transform parent = null)
        {
            Transform part = Child(parent != null ? parent : _root.transform, name);
            part.localPosition = at;
            Transform lever = Child(part, "Lever");
            var s = part.gameObject.AddComponent<PokeSwitch>();
            void Field(string n, object v) => typeof(PokeSwitch).GetField(n, F).SetValue(s, v);
            Field("lever", lever);
            Field("offAngle", 25f);
            Field("onAngle", -25f);
            Field("fingertips", tips);
            Field("zoneCentre", new Vector3(0f, 0.02f, 0f));
            Field("zoneSize", new Vector3(0.03f, 0.03f, 0.03f));
            s.Set(false, false);
            return s;
        }

        ThreeWaySwitch MakeThreeWay(Fingertips tips)
        {
            Transform part = Child(_root.transform, "ThreeWay");
            part.localPosition = new Vector3(0.1f, 1f, 0f);
            Transform lever = Child(part, "Bat");
            var s = part.gameObject.AddComponent<ThreeWaySwitch>();
            void Field(string n, object v) => typeof(ThreeWaySwitch).GetField(n, F).SetValue(s, v);
            Field("lever", lever);
            Field("downAngle", 25f);
            Field("upAngle", -25f);
            Field("start", IronLiturgy.Core.ThreeWay.Centre);
            Field("fingertips", tips);
            Field("zoneCentre", new Vector3(0f, 0.022f, 0f));
            Field("zoneSize", new Vector3(0.03f, 0.03f, 0.03f));
            s.Set(IronLiturgy.Core.ThreeWay.Centre, false);
            return s;
        }

        GuardedToggle Guarded(Fingertips tips)
        {
            Transform part = Child(_root.transform, "Guarded");
            part.localPosition = new Vector3(0.2f, 1f, 0f);
            PokeSwitch cover = Poke("Cover", tips, Vector3.zero, part);
            PokeSwitch toggle = Poke("Toggle", tips, Vector3.zero, part);
            var g = part.gameObject.AddComponent<GuardedToggle>();
            typeof(GuardedToggle).GetField("cover", F).SetValue(g, cover);
            typeof(GuardedToggle).GetField("toggle", F).SetValue(g, toggle);
            g.Init();
            return g;
        }

        RotaryKnob Knob(string name, int positions, float step, int springFrom)
        {
            Transform part = Child(_root.transform, name);
            Transform knob = Child(part, "Knob");
            var r = part.gameObject.AddComponent<RotaryKnob>();
            r.Bind(knob, positions, step, start: 0, springFrom: springFrom);
            return r;
        }
            [Test]
        public void KitDemo_SwingScreen_CarriedOut_WorksTheKeys_LetGoHome()
        {
            // Settings screen Task 13 (owner ruling 2026-12-06, the free route): one loop takes the handle as a hand
            // would and carries the screen out to spot A, lets go, steps TWIST up twice and back down twice on its keys
            // while it's live, takes it again, carries it back to the wall and lets go near home: the return assist
            // stows it. No dull clicks: no key is pressed while the screen is stowed, held or moving.
            var unitRoot = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/ControlKit/Kit_SwingScreen.prefab");
            try
            {
                var arm = unitRoot.GetComponent<SwingArm>();
                var screen = unitRoot.GetComponent<SettingsScreen>();
                var model = new SettingsModel();
                screen.Bind(model, arm, null);   // no MechPower: powered (the showcase stand)
                var keys = unitRoot.GetComponentsInChildren<PushButton>(true);
                var joint = unitRoot.transform.Find("Bracket/Upper/Lift/ForeMount/Fore/Yoke/Screen");
                var grip = (Vector3)typeof(SwingArm).GetField("handle", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(arm);
                Vector3 spotA = arm.GripWorld(1f);
                var demo = unitRoot.AddComponent<KitDemo>();
                demo.Bind(new Component[] { arm }, 6f);

                bool carried = false, leftAtA = false, wentHome = false, set = false;
                float lastValue = arm.Value;
                int maxTwist = 0, changes = 0;
                model.Changed += id => changes++;
                int frames = Mathf.CeilToInt(6f / Dt) + 1;
                for (int f = 0; f < frames; f++)
                {
                    demo.Tick(Dt);
                    foreach (var k in keys) k.Tick(Dt);
                    arm.Tick(Dt);   // as XRI does each frame
                    screen.Tick(Dt);
                    carried |= arm.IsHeld && !arm.IsHandHeld && arm.IsMoving;
                    leftAtA |= !arm.IsHeld && arm.IsOut && Vector3.Distance(spotA, joint.TransformPoint(grip)) <= 0.02f;
                    wentHome |= arm.IsHomeBound && !arm.IsHeld;
                    set |= arm.Value != lastValue && !arm.IsMoving;   // under a hand the path number moves too: a placement is a change that isn't a move
                    lastValue = arm.Value;
                    maxTwist = Mathf.Max(maxTwist, model.Get(SettingId.Twist));
                }

                Assert.IsTrue(carried, "carried by the demo's hand");
                Assert.IsFalse(set, "never placed by Value: it moves as under a hand");
                Assert.IsTrue(leftAtA, "let go out at spot A");
                Assert.AreEqual(2, maxTwist, "TWIST stepped up twice (SNAP 45)");
                Assert.AreEqual(0, model.Get(SettingId.Twist), "and back down to where it was");
                Assert.AreEqual(4, changes, "four steps");
                Assert.AreEqual(0, screen.DullClicks, "no key pressed while it wasn't live");
                Assert.IsTrue(wentHome, "let go near home: it went home by itself");
                Assert.IsTrue(arm.IsStowed, "stowed at the loop's end");
                Assert.IsFalse(arm.IsHeld, "and let go");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(unitRoot);
            }
        }

        [Test]
        public void KitDemo_SwingScreen_SwitchedOffMidCarry_LetsGo()
        {
            // The DEMO switch goes off while the demo carries the screen: it lets go where it is (held, the screen
            // would never go live under a pilot's finger).
            var unitRoot = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/ControlKit/Kit_SwingScreen.prefab");
            try
            {
                var arm = unitRoot.GetComponent<SwingArm>();
                var demo = unitRoot.AddComponent<KitDemo>();
                demo.Bind(new Component[] { arm }, 6f);
                for (int f = 0; f < Mathf.CeilToInt(0.9f / Dt); f++)
                {
                    demo.Tick(Dt);
                    arm.Tick(Dt);
                }

                Assert.IsTrue(arm.IsHeld && !arm.IsHandHeld, "the demo carries it");
                demo.Running = false;
                Assert.IsFalse(arm.IsHeld, "let go");
                for (int f = 0; f < 30; f++) arm.Tick(Dt);
                Assert.IsTrue(arm.IsOut, "out where it was let go");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(unitRoot);
            }
        }
    }
}

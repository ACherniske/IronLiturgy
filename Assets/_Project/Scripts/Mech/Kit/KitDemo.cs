using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The control kit showcase's demo mode (control kit Task 11): works every part it's given through
    /// its states, each on its own loop (staggered, so the room isn't in step): toggles flick, three-ways
    /// step up and down, a guard opens, its switch goes on and off and it shuts, buttons press, stepped
    /// rotaries twist through their detents and back, a spring rotary turns to START and springs back,
    /// a seated key turns ON and OFF, a lever lifts over its gate to IDLE and comes back, pulls come out
    /// (and a latching one latches and is pushed back in), gauges sweep, caution tiles blink in turn.
    /// It moves each part through the part's own drive input (<c>Flick</c>, <c>Drive</c>), so the same
    /// rules, clicks and events run as under a hand, and never buzzes a controller.
    /// It leaves a part alone while a hand is on it, and takes it up again a little after the hand goes,
    /// from where the hand left it: a knob, lever or key eases back onto its loop over a second, a
    /// switch waits for its loop's next change, a latched pull is taken up from the latch (owner ruling
    /// D18). A chain still swinging is left to settle before it's pulled.
    /// No garbage once running (each part's player is made once).
    /// </summary>
    public class KitDemo : MonoBehaviour
    {
        [Tooltip("Off: every part is left as it is (switch it in the showcase).")]
        [SerializeField] bool running = true;
        [Tooltip("The parts it works: PokeSwitch, ThreeWaySwitch, GuardedToggle, PushButton, RotaryKnob, KeySwitch, KitLever, PullHandle, ChainPull, NeedleGauge, CautionPanel, SwingArm (with its SettingsScreen).")]
        [SerializeField] Component[] parts;
        [Tooltip("Seconds for one part's loop.")]
        [SerializeField] float loopSeconds = 6f;
        [Tooltip("Seconds after a hand leaves a part before the demo takes it up again.")]
        [SerializeField] float resumeAfter = 2f;

        Act[] _acts;
        float _time;
        bool _ready;

        /// <summary>On: the demo works the parts. Off: it lets go of them where they are.</summary>
        public bool Running
        {
            get => running;
            set
            {
                if (running && !value) StopAll();
                running = value;
            }
        }

        /// <summary>For a switch's onChanged (the showcase's DEMO switch).</summary>
        public void SetRunning(bool on) => Running = on;

        public int PartCount => parts != null ? parts.Length : 0;

        /// <summary>Sets the demo from code (builders and tests).</summary>
        public void Bind(Component[] demoParts, float loop)
        {
            StopAll();
            parts = demoParts;
            loopSeconds = loop;
            _ready = false;
        }

        void Update() => Tick(Time.deltaTime);

        void OnDisable() => StopAll();

        /// <summary>One frame of the demo. A paused frame (dt 0) moves nothing.</summary>
        public void Tick(float dt)
        {
            Init();
            if (!running || !(dt > 0f)) return;
            _time += dt;
            for (int i = 0; i < _acts.Length; i++) _acts[i]?.Step(dt, loopSeconds, resumeAfter, _time);
        }

        void Init()
        {
            if (_ready) return;
            _ready = true;
            int n = parts != null ? parts.Length : 0;
            _acts = new Act[n];
            for (int i = 0; i < n; i++)
            {
                _acts[i] = Make(parts[i]);
                if (_acts[i] != null) _acts[i].Start(Mathf.Repeat(i * 0.618034f, 1f));   // golden-ratio stagger
            }
        }

        void StopAll()
        {
            if (_acts == null) return;
            foreach (Act a in _acts) a?.Stop();
        }

        static Act Make(Component c)
        {
            switch (c)
            {
                case GuardedToggle g: return new GuardedAct(g);
                case PokeSwitch p: return new ToggleAct(p);
                case ThreeWaySwitch t: return new ThreeWayAct(t);
                case PushButton b: return new ButtonAct(b);
                case KeySwitch k: return k.Barrel != null ? new KeyAct(k) : null;
                case RotaryKnob r: return r.SpringFrom > 0 ? new SpringRotaryAct(r) : (Act)new RotaryAct(r);
                case KitLever l: return new LeverAct(l);
                case ChainPull ch: return ch.Pull != null ? new PullAct(ch.Pull, ch) : null;
                case PullHandle h: return new PullAct(h);
                case NeedleGauge n: return new GaugeAct(n);
                case CautionPanel cp: return new CautionAct(cp);
                case SwingArm sa: return new SwingScreenAct(sa, sa.GetComponent<SettingsScreen>());
                default: return null;
            }
        }

        static float Ease(float s) => s <= 0f ? 0f : s >= 1f ? 1f : s * s * (3f - 2f * s);

        // Where u is in [from, to), 0..1 (eased); outside it, -1.
        static float Span(float u, float from, float to) => u >= from && u < to ? Ease((u - from) / (to - from)) : -1f;

        // ---- the players ---------------------------------------------------------------------------

        /// <summary>One part's loop: <see cref="Run"/> gets where it is in the loop, 0..1.</summary>
        abstract class Act
        {
            const float EaseIn = 1f;   // seconds to ease a part from where the hand left it onto its loop
            float _phase;      // 0..1 through the loop
            float _away = -1f; // seconds since a hand left, -1 none on it
            float _blend = 1f; // 0..1 through the ease after taking a part up again
            float _easeFrom;   // where the part was when the ease began
            float _dt;
            bool _waitChange;  // a switch taken up again: nothing until its loop asks for a change
            int _cmd;

            public void Start(float phase) => _phase = phase;

            public void Step(float dt, float loop, float resume, float time)
            {
                if (Touched)
                {
                    if (_away < 0f) Stop();   // a hand came: let go at once
                    _away = 0f;
                    return;
                }

                if (_away >= 0f)
                {
                    _away += dt;
                    if (_away < resume) return;
                    _away = -1f;
                    _phase = 0f;   // take it up from the top, from where the hand left it
                    _blend = 0f;
                    _easeFrom = float.NaN;
                    _waitChange = true;
                    _cmd = int.MinValue;
                    Resumed();
                }

                _dt = dt;

                _phase += loop > 0f ? dt / loop : 1f;
                if (_phase >= 1f) _phase -= Mathf.Floor(_phase);
                Run(_phase, time);
            }

            protected abstract bool Touched { get; }

            /// <summary>Taken up again after a hand: note where the part was left.</summary>
            protected virtual void Resumed() { }

            /// <summary>Where to drive a part the loop wants at target: after a hand, eased over a second
            /// from where the part is (current) at the first drive.</summary>
            protected float FromLeft(float current, float target)
            {
                if (_blend >= 1f) return target;
                if (float.IsNaN(_easeFrom)) _easeFrom = current;
                _blend = Mathf.Min(1f, _blend + _dt / EaseIn);
                return Mathf.Lerp(_easeFrom, target, Ease(_blend));
            }

            /// <summary>A switch's command this frame: false while it's waiting, after being taken up
            /// again, for its loop to ask for something new.</summary>
            protected bool Commands(int cmd)
            {
                if (_waitChange)
                {
                    if (_cmd == int.MinValue) _cmd = cmd;
                    if (cmd == _cmd) return false;
                    _waitChange = false;
                }

                _cmd = cmd;
                return true;
            }

            protected abstract void Run(float u, float time);

            public virtual void Stop() { }
        }

        sealed class ToggleAct : Act
        {
            readonly PokeSwitch _s;
            public ToggleAct(PokeSwitch s) => _s = s;
            protected override bool Touched => _s.Touched;
            protected override void Run(float u, float time)
            {
                bool on = u >= 0.1f && u < 0.55f;
                if (Commands(on ? 1 : 0)) _s.Flick(on);
            }
        }

        sealed class ThreeWayAct : Act
        {
            readonly ThreeWaySwitch _s;
            public ThreeWayAct(ThreeWaySwitch s) => _s = s;
            protected override bool Touched => _s.Touched;

            protected override void Run(float u, float time)
            {
                ThreeWay to = u < 0.2f ? ThreeWay.Centre : u < 0.45f ? ThreeWay.Up : u < 0.65f ? ThreeWay.Centre : ThreeWay.Down;
                if (Commands((int)to)) _s.Flick(to);
            }
        }

        sealed class GuardedAct : Act
        {
            readonly GuardedToggle _g;
            public GuardedAct(GuardedToggle g) => _g = g;
            protected override bool Touched => _g.Touched;

            protected override void Run(float u, float time)
            {
                if (_g.Cover == null || _g.Toggle == null) return;
                bool open = u >= 0.05f && u < 0.8f;
                bool on = open && u >= 0.25f && u < 0.6f;
                if (!Commands((open ? 2 : 0) + (on ? 1 : 0))) return;
                if (!on) _g.Toggle.Flick(false);   // the switch goes off before the cover shuts on it
                _g.Cover.Flick(open);
                if (on) _g.Toggle.Flick(true);
            }
        }

        sealed class ButtonAct : Act
        {
            const float Depth = 0.0045f;   // past the 3 mm click
            readonly PushButton _b;
            public ButtonAct(PushButton b) => _b = b;
            protected override bool Touched => _b.Touched;

            protected override void Run(float u, float time)
            {
                bool down = (u >= 0.1f && u < 0.16f) || (u >= 0.55f && u < 0.61f);
                _b.Drive(down ? Depth : 0f);
            }

            public override void Stop() => _b.Drive(0f);
        }

        sealed class RotaryAct : Act
        {
            readonly RotaryKnob _r;
            public RotaryAct(RotaryKnob r) => _r = r;
            protected override bool Touched => _r.Touched;

            protected override void Run(float u, float time)
            {
                float max = (_r.Positions - 1) * _r.StepDegrees;
                float up = Span(u, 0.05f, 0.4f);
                float down = Span(u, 0.55f, 0.9f);
                if (up >= 0f) _r.Drive(FromLeft(_r.Angle, up * max));
                else if (down >= 0f) _r.Drive(FromLeft(_r.Angle, (1f - down) * max));
                else _r.EndDrive();
            }

            public override void Stop() => _r.EndDrive();
        }

        sealed class SpringRotaryAct : Act
        {
            readonly RotaryKnob _r;
            public SpringRotaryAct(RotaryKnob r) => _r = r;
            protected override bool Touched => _r.Touched;

            protected override void Run(float u, float time)
            {
                float spring = _r.SpringFrom * _r.StepDegrees;
                float up = Span(u, 0.1f, 0.3f);
                float down = Span(u, 0.65f, 0.8f);
                float below = (_r.SpringFrom - 1) * _r.StepDegrees;
                if (up >= 0f) _r.Drive(FromLeft(_r.Angle, up * spring));                // OFF, ON, START
                else if (u >= 0.3f && u < 0.45f) _r.Drive(FromLeft(_r.Angle, spring)); // hold at START
                else if (down >= 0f) _r.Drive(FromLeft(_r.Angle, (1f - down) * below)); // back from ON to OFF
                else _r.EndDrive();                                                // let go at START: springs back
            }

            public override void Stop() => _r.EndDrive();
        }

        sealed class KeyAct : Act
        {
            readonly KeySwitch _k;
            public KeyAct(KeySwitch k) => _k = k;
            protected override bool Touched => _k.Touched;

            protected override void Run(float u, float time)
            {
                if (_k.State == KeyState.Out) return;   // no key in the barrel: nothing to turn
                RotaryKnob barrel = _k.Barrel;
                float max = (barrel.Positions - 1) * barrel.StepDegrees;
                float on = Span(u, 0.15f, 0.3f);
                float off = Span(u, 0.6f, 0.75f);
                if (on >= 0f) barrel.Drive(FromLeft(barrel.Angle, on * max));
                else if (off >= 0f) barrel.Drive(FromLeft(barrel.Angle, (1f - off) * max));
                else barrel.EndDrive();
            }

            public override void Stop() => _k.Barrel?.EndDrive();
        }

        sealed class LeverAct : Act
        {
            const float Forward = 0.6f;
            readonly KitLever _l;
            public LeverAct(KitLever l) => _l = l;
            protected override bool Touched => _l.Touched;

            protected override void Run(float u, float time)
            {
                float push = Span(u, 0.1f, 0.35f);
                float back = Span(u, 0.6f, 0.85f);
                if (push >= 0f) _l.Drive(FromLeft(_l.Normalized, push * Forward), true);              // lifted over the gate
                else if (back >= 0f) _l.Drive(FromLeft(_l.Normalized, (1f - back) * Forward), false); // back needs no lift
                else _l.EndDrive();
            }

            public override void Stop() => _l.EndDrive();
        }

        sealed class PullAct : Act
        {
            const float Settled = 0.05f;   // radians: a chain swinging more than this is left to settle
            readonly PullHandle _p;
            readonly ChainPull _chain;
            float _from = -1f;   // where a push back in started, 0..1; -1 not pushing
            float _left;         // taken up again: pulled out from where the hand left it (a latch), 0..1
            public PullAct(PullHandle p, ChainPull chain = null)
            {
                _p = p;
                _chain = chain;
            }

            // A chain still swinging (smacked) is let be till it settles: pulled, it'd snap straight.
            protected override bool Touched => _p.Touched || (_chain != null && !_p.IsHeld && _chain.Swing > Settled);
            protected override void Resumed() => _left = _p.Pull01;

            protected override void Run(float u, float time)
            {
                float out01 = Span(u, 0.1f, 0.25f);
                if (out01 >= 0f)
                {
                    _p.Drive(Mathf.Max(out01, _left));
                    return;
                }

                if (u >= 0.25f && u < 0.35f)
                {
                    _left = 0f;
                    _p.Drive(1f);   // held out
                    return;
                }

                float back = Span(u, 0.6f, 0.72f);
                if (back >= 0f && (_from >= 0f || _p.IsLatched))
                {
                    if (_from < 0f) _from = _p.Pull01;   // a latched handle: pushed back in from the latch
                    _p.Drive((1f - back) * _from);
                    return;
                }

                _from = -1f;
                _p.EndDrive();
            }

            public override void Stop()
            {
                _from = -1f;
                _p.EndDrive();
            }
        }

        /// <summary>The settings screen (settings screen, Tasks 8 and 13): its handle taken as a hand would and the
        /// screen carried out to the deployed spot, let go; TWIST stepped up twice and back down twice on its keys
        /// while it's live; taken again and carried back to the wall, let go near home: the return assist stows
        /// it. The route is the grip's along <see cref="SwingArm.GripWorld"/>; the arm follows it along its path at its own
        /// speed. A hand's grab takes it from the demo at once.</summary>
        sealed class SwingScreenAct : Act
        {
            const float Depth = 0.0045f;   // past the 3 mm click
            const float NearHome = 0.08f;  // let go here on the way back (under HomeAt): the return assist stows it
            // (from, to, key) in the loop: pick TWIST, up, up, down, down.
            static readonly (float, float, ScreenKey)[] Script =
            {
                (0.30f, 0.34f, ScreenKey.Row1), (0.38f, 0.42f, ScreenKey.Up), (0.46f, 0.50f, ScreenKey.Up),
                (0.56f, 0.60f, ScreenKey.Down), (0.64f, 0.68f, ScreenKey.Down),
            };

            readonly SwingArm _arm;
            readonly PushButton[] _keys = new PushButton[Script.Length];

            public SwingScreenAct(SwingArm arm, SettingsScreen screen)
            {
                _arm = arm;
                for (int i = 0; i < Script.Length && screen != null; i++) _keys[i] = screen.Key(Script[i].Item3);
            }

            protected override bool Touched
            {
                get
                {
                    if (_arm.IsHandHeld) return true;
                    foreach (var k in _keys) if (k != null && k.Touched) return true;
                    return false;
                }
            }

            protected override void Run(float u, float time)
            {
                // Out along the way out, held there a moment to arrive; back along it to near home, held there, let go.
                float out01 = Span(u, 0.05f, 0.21f);
                float back = Span(u, 0.74f, 0.86f);
                if (out01 >= 0f || (u >= 0.21f && u < 0.25f)) Carry(out01 >= 0f ? out01 : 1f);
                else if (back >= 0f || (u >= 0.86f && u < 0.90f)) Carry(Mathf.Lerp(1f, NearHome, back >= 0f ? back : 1f));
                else _arm.DemoRelease();

                // A key can be in the script twice (UP, UP): let every key up, then press the ones due now.
                foreach (var k in _keys) if (k != null) k.Drive(0f);
                for (int i = 0; i < _keys.Length; i++)
                    if (_keys[i] != null && u >= Script[i].Item1 && u < Script[i].Item2) _keys[i].Drive(Depth);
            }

            // The demo's hand at the grip's spot `along` the way out (taking the handle first if it has let go).
            void Carry(float along)
            {
                if (!_arm.IsHeld) _arm.DemoGrab();
                _arm.DemoDrag(_arm.GripWorld(along));
            }

            public override void Stop()
            {
                _arm.DemoRelease();
                foreach (var k in _keys) if (k != null) k.Drive(0f);
            }
        }

        sealed class GaugeAct : Act
        {
            readonly NeedleGauge _g;
            public GaugeAct(NeedleGauge g) => _g = g;
            protected override bool Touched => false;

            protected override void Run(float u, float time)
            {
                // Up into the red and back, with a little flutter.
                float a = u * Mathf.PI * 2f;
                _g.Target = Mathf.Clamp01(0.5f - 0.42f * Mathf.Cos(a) + 0.025f * Mathf.Sin(a * 7f));
            }
        }

        sealed class CautionAct : Act
        {
            readonly CautionPanel _c;
            public CautionAct(CautionPanel c) => _c = c;
            protected override bool Touched => false;

            protected override void Run(float u, float time)
            {
                int n = _c.Count;
                if (n == 0) return;
                float at = u * n;
                int lit = (int)at % n;
                bool fresh = at - Mathf.Floor(at) < 0.5f;   // a new caution blinks, then holds on
                int dim = (lit + n / 2) % n;
                for (int i = 0; i < n; i++)
                    _c.Set(i, i == lit ? (fresh ? LampMode.Blink : LampMode.On) : i == dim ? LampMode.Dim : LampMode.Off);
            }
        }
    }
}

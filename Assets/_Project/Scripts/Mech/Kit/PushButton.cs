using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.Events;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// K4, the lit push button (control kit Task 5). A fingertip over the cap pushes it: its depth below
    /// the cap's rest top (along the cap's parent's -Y, so the panel's tilt and the mech's motion
    /// don't count) drives a <see cref="PressRule"/>: one click at 3 mm with a click sound and a pulse,
    /// re-armed above 1.5 mm. With two fingertips over it, the deeper one presses it, so a second hand
    /// can't click it again while the first holds it down (review focus 1). Momentary or latching; an
    /// optional <see cref="KitLamp"/> lights while it is down. A finger can go through the panel: one that
    /// has (or is under the panel beside the cap) can't press it again until it's been back above the
    /// cap's top, so it clicks once, not again on the way out. A paused frame (dt 0) changes nothing.
    /// </summary>
    public class PushButton : MonoBehaviour
    {
        const float Travel = 0.004f;   // the cap's travel: it stands this proud of the panel
        [Tooltip("The moving cap; its origin at its rest top face, authored at rest.")]
        [SerializeField] Transform cap;
        [SerializeField] Fingertips fingertips;
        [SerializeField] bool latching;
        [SerializeField] KitLamp lamp;
        [Tooltip("Half-size of the touch area across the cap (x, z), metres.")]
        [SerializeField] Vector2 halfSize = new Vector2(0.009f, 0.009f);
        [Tooltip("How far above the cap's top a fingertip counts as over it.")]
        [SerializeField] float hover = 0.02f;
        [Tooltip("How far below the cap's rest top a fingertip still counts (pushed through).")]
        [SerializeField] float reach = 0.03f;
        [SerializeField] AudioSource sound;
        [SerializeField] MechHaptics haptics;

        /// <summary>Raised on every click.</summary>
        public UnityEvent onPressed = new UnityEvent();

        /// <summary>A latching button's new state on each click.</summary>
        public UnityEvent<bool> onLatched = new UnityEvent<bool>();

        PressRule _rule;
        Vector3 _rest;
        AudioClip _click;
        int _touching = -1;   // the hand whose fingertip is over the cap, -1 none
        readonly bool[] _armed = { true, true };   // each hand: above the cap since it last went through the panel
        bool _ready;

        public bool IsDown => _rule != null && _rule.IsDown;

        /// <summary>A fingertip is over the cap (the showcase demo leaves it alone).</summary>
        public bool Touched => _touching >= 0;

        float _driveDepth;

        /// <summary>Presses the cap from code (the showcase demo) <paramref name="depth"/> metres, as a
        /// fingertip would (the same click point and re-arm), no haptics; 0 lets go. A fingertip on the cap wins.</summary>
        public void Drive(float depth) => _driveDepth = depth > 0f ? depth : 0f;

        /// <summary>Sets the parts from code (builders and tests); the cap must be at rest.</summary>
        public void Bind(Transform capTransform, Fingertips tips, bool latching, KitLamp lampToLight = null)
        {
            cap = capTransform;
            fingertips = tips;
            this.latching = latching;
            lamp = lampToLight;
            _ready = false;
            Init();
        }

        void Awake() => Init();

        void Init()
        {
            if (_ready || cap == null) return;
            _ready = true;
            // Placed from its prefab, it can't name the scene's rig: take the scene's Fingertips, as PokeSwitch does
            // (look gate 2, owner 2026-12-09: breakers wouldn't push in, three-way switches and buttons did nothing).
            if (fingertips == null) fingertips = FindAnyObjectByType<Fingertips>();
            _rule = new PressRule(latching, Travel);
            _rest = cap.localPosition;
            if (sound == null && Application.isPlaying)
            {
                sound = gameObject.AddComponent<AudioSource>();
                sound.spatialBlend = 1f;
                sound.minDistance = 0.3f;
            }

            if (sound != null) sound.playOnAwake = false;
            _click = MechSounds.SwitchClick();
            ShowLamp();
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>One frame: the deepest fingertip over the cap presses it.</summary>
        public void Tick(float dt)
        {
            Init();
            if (cap == null || dt <= 0f) return;

            float depth = 0f;
            int hand = -1;
            for (int h = 0; h < 2; h++)
            {
                if (fingertips == null || !fingertips.TryGet((Hand)h, out Vector3 world))
                {
                    _armed[h] = false;   // no fingertip (holding something, untracked): back over the top first
                    continue;
                }
                Vector3 p = cap.parent != null ? cap.parent.InverseTransformPoint(world) : world;
                p -= _rest;
                float d = -p.y;
                bool over = Mathf.Abs(p.x) <= halfSize.x && Mathf.Abs(p.z) <= halfSize.y;
                if (d <= 0f) _armed[h] = true;                          // above the cap's top
                else if (d > reach || (!over && d > Travel)) _armed[h] = false;   // through the panel, or in it beside the cap
                if (!_armed[h] || !over || d < -hover || d > reach) continue;
                if (hand < 0 || d > depth)
                {
                    depth = d;
                    hand = h;
                }
            }

            if (hand >= 0 && _touching < 0 && haptics != null) haptics.Pulse((Hand)hand, 0.15f, 0.02f);
            _touching = hand;

            bool driven = hand < 0 && _driveDepth > 0f;
            if (driven) depth = _driveDepth;
            PressEvent e = _rule.Step(hand >= 0 || driven ? depth : 0f);
            if (e == PressEvent.Clicked)
            {
                if (sound != null) sound.PlayOneShot(_click);
                if (haptics != null && hand >= 0) haptics.Pulse((Hand)hand, 0.3f, 0.03f);
                onPressed.Invoke();
                if (latching) onLatched.Invoke(_rule.IsDown);
            }

            if (e != PressEvent.None) ShowLamp();
            Vector3 pos = _rest;
            pos.y -= _rule.CapDepth;
            cap.localPosition = pos;
        }

        void ShowLamp()
        {
            if (lamp != null) lamp.Mode = IsDown ? LampMode.On : LampMode.Off;
        }
    }
}

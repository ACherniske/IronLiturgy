using IronLiturgy.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The three start-up switches on the front panel, poked with a fingertip (<see cref="PokeSwitch"/>),
    /// and the checklist beside the cell slot. An accepted switch stays on and locked, its lamp green,
    /// with a rising tone; a wrong one blinks red three times, buzzes and springs back after 0.3 s;
    /// with no cell a switch springs back without a sound or a lamp. Cold Start turns them all off.
    /// <see cref="Tick"/> and <see cref="OnSwitch"/> are public so EditMode tests can drive it.
    /// </summary>
    public class StartupPanel : MonoBehaviour
    {
        public enum Lamp { Off, Green, Red }

        const float SpringBackSeconds = 0.3f;
        const float BlinkSeconds = 0.12f;
        const int Blinks = 3;
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] MechPower power;
        [Tooltip("Switches 1, 2, 3 in order.")]
        [SerializeField] PokeSwitch[] switches = new PokeSwitch[3];
        [Tooltip("One emissive lamp per switch.")]
        [SerializeField] Renderer[] lamps = new Renderer[3];
        [SerializeField] TMP_Text checklist;
        [SerializeField] MasterArmPanel masterArm;
        [SerializeField] MechHaptics haptics;
        [Tooltip("3D source on the panel. Created at runtime if empty.")]
        [SerializeField] AudioSource sfx;
        [SerializeField] Color green = new Color(0.15f, 0.95f, 0.25f);
        [SerializeField] Color red = new Color(1f, 0.12f, 0.08f);
        [SerializeField] Color dark = new Color(0.08f, 0.08f, 0.08f);

        float _now;
        float[] _springAt;
        float[] _blinkFrom;
        bool[] _green;
        Lamp[] _shownLamp;
        UnityAction<bool>[] _handlers;
        AudioClip _buzz;
        AudioClip[] _stages;
        MaterialPropertyBlock _block;
        string _shownChecklist;
        bool _ready;

        /// <summary>Wrong-switch buzzes so far (EditMode tests).</summary>
        public int BuzzCount { get; private set; }

        /// <summary>What switch <paramref name="i"/>'s lamp shows now.</summary>
        public Lamp LampOf(int i)
        {
            Init();
            float since = _now - _blinkFrom[i];
            if (since >= 0f && since < Blinks * 2 * BlinkSeconds)
            {
                return ((int)(since / BlinkSeconds) & 1) == 0 ? Lamp.Red : Lamp.Off;
            }

            return _green[i] ? Lamp.Green : Lamp.Off;
        }

        void Awake() => Init();

        public void Init()
        {
            if (_ready)
            {
                return;
            }

            _ready = true;
            int n = switches != null ? switches.Length : 0;
            _springAt = new float[n];
            _blinkFrom = new float[n];
            _green = new bool[n];
            _shownLamp = new Lamp[n];
            _handlers = new UnityAction<bool>[n];
            for (int i = 0; i < n; i++)
            {
                _springAt[i] = float.PositiveInfinity;
                _blinkFrom[i] = float.NegativeInfinity;
                _shownLamp[i] = (Lamp)(-1);
                int k = i;
                _handlers[i] = on => OnSwitch(k, on);
                if (switches[i] != null) switches[i].onChanged.AddListener(_handlers[i]);
            }

            _block = new MaterialPropertyBlock();
            if (sfx == null)
            {
                sfx = gameObject.AddComponent<AudioSource>();
                sfx.spatialBlend = 1f;
                sfx.minDistance = 0.5f;
            }

            sfx.playOnAwake = false;
            _buzz = MechSounds.OverheatBuzz();
            _stages = new AudioClip[n];
            for (int i = 0; i < n; i++) _stages[i] = MechSounds.PowerStage(i);

            if (power != null)
            {
                power.Init();
                power.PoweredOff += OnPoweredOff;
            }
        }

        void OnDestroy()
        {
            if (!_ready) return;
            for (int i = 0; i < _handlers.Length; i++)
            {
                if (switches[i] != null) switches[i].onChanged.RemoveListener(_handlers[i]);
            }

            if (power != null) power.PoweredOff -= OnPoweredOff;
        }

        void Start()
        {
            // After the switches' own Awake (which sets them to their start state): with startPowered
            // the accepted switches start on and locked.
            Init();
            if (power == null) return;
            for (int i = 0; i < switches.Length; i++)
            {
                bool on = i < power.Sequence.SwitchesOn;
                _green[i] = on;
                if (switches[i] != null)
                {
                    switches[i].Set(on, false);
                    switches[i].Locked = on;
                }
            }
        }

        void Update() => Tick(Time.time);

        /// <summary>Springs back refused switches, blinks lamps and updates the checklist (Update calls it with <see cref="Time.time"/>).</summary>
        public void Tick(float now)
        {
            Init();
            _now = now;
            for (int i = 0; i < switches.Length; i++)
            {
                if (now >= _springAt[i])
                {
                    _springAt[i] = float.PositiveInfinity;
                    if (switches[i] != null) switches[i].Set(false, false);
                }
            }

            ShowLamps();
            if (checklist != null && power != null)
            {
                StartupSequence s = power.Sequence;
                string text = HudText.Checklist(s.CellSeated, s.SwitchesOn, masterArm != null && masterArm.Armed);
                if (!ReferenceEquals(text, _shownChecklist))
                {
                    _shownChecklist = text;
                    checklist.text = text;
                }
            }
        }

        /// <summary>A switch flipped (its onChanged): on = poked on.</summary>
        public void OnSwitch(int i, bool on)
        {
            Init();
            if (!on || power == null)
            {
                return;
            }

            switch (power.Sequence.Flip(i))
            {
                case SwitchResult.Accepted:
                    // An earlier wrong or dead poke of this switch may still be due to spring back.
                    _springAt[i] = float.PositiveInfinity;
                    _blinkFrom[i] = float.NegativeInfinity;
                    _green[i] = true;
                    switches[i].Locked = true;
                    sfx.PlayOneShot(_stages[i]);
                    power.Refresh();
                    break;
                case SwitchResult.Wrong:
                    _springAt[i] = _now + SpringBackSeconds;
                    _blinkFrom[i] = _now;
                    BuzzCount++;
                    sfx.PlayOneShot(_buzz, 0.7f);
                    if (haptics != null) haptics.Pulse(switches[i].LastPokedBy, 0.5f, 0.1f);
                    break;
                case SwitchResult.Dead:
                    _springAt[i] = _now + SpringBackSeconds;
                    break;
            }

            ShowLamps();
        }

        void OnPoweredOff()
        {
            for (int i = 0; i < switches.Length; i++)
            {
                _green[i] = false;
                _springAt[i] = float.PositiveInfinity;
                _blinkFrom[i] = float.NegativeInfinity;
                if (switches[i] != null)
                {
                    switches[i].Locked = false;
                    switches[i].Set(false, false);
                }
            }

            ShowLamps();
        }

        void ShowLamps()
        {
            if (lamps == null) return;
            for (int i = 0; i < lamps.Length && i < switches.Length; i++)
            {
                Lamp lamp = LampOf(i);
                if (lamps[i] == null || lamp == _shownLamp[i]) continue;
                _shownLamp[i] = lamp;
                Color c = lamp == Lamp.Green ? green : lamp == Lamp.Red ? red : dark;
                lamps[i].GetPropertyBlock(_block);
                _block.SetColor(ColorId, c);
                _block.SetColor(EmissionId, lamp == Lamp.Off ? Color.black : c * 2f);
                lamps[i].SetPropertyBlock(_block);
            }
        }
    }
}

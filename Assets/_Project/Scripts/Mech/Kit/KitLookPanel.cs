using TMPro;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The showcase's in-headset look panel (owner addition 2026-11-29): two sliders, Wear and Grime,
    /// that drive <see cref="KitLook"/>. A fingertip touching a track (a box around it) owns it and the
    /// knob follows the finger along the track's local X; the value is where the finger is, from 0 at
    /// one end to 1 at the other, clamped. A tick on touch and at every 0.05 step. Each value reads to
    /// two decimals so the owner can report the ones they like. Showcase only, not in the cockpit.
    /// </summary>
    public class KitLookPanel : MonoBehaviour
    {
        const float Step = 0.05f;

        [SerializeField] KitLook look;
        [SerializeField] Fingertips fingertips;
        [SerializeField] MechHaptics haptics;
        [Tooltip("Each track runs along its local X, centred on its origin.")]
        [SerializeField] Transform wearTrack;
        [SerializeField] Transform grimeTrack;
        [Tooltip("A child of its track; slides along the track's local X. Optional.")]
        [SerializeField] Transform wearKnob;
        [SerializeField] Transform grimeKnob;
        [SerializeField] TMP_Text wearLabel;
        [SerializeField] TMP_Text grimeLabel;
        [Tooltip("Length of each track, in metres.")]
        [SerializeField] float length = 0.12f;
        [Tooltip("Half-size of the touch box around a track beyond its ends (x), across (y) and through the panel (z).")]
        [SerializeField] Vector3 zoneMargin = new Vector3(0.01f, 0.015f, 0.025f);

        class Slider
        {
            public Transform track;
            public Transform knob;
            public TMP_Text label;
            public string format;
            public float value;
            public int owner = -1;
            public int step;
        }

        readonly Slider _wear = new Slider { format = "WEAR {0:2}" };
        readonly Slider _grime = new Slider { format = "GRIME {0:2}" };
        bool _ready;

        void Awake() => Init();

        void Update() => Tick(Time.deltaTime);

        void Init()
        {
            if (_ready) return;
            _ready = true;
            _wear.track = wearTrack;
            _wear.knob = wearKnob;
            _wear.label = wearLabel;
            _grime.track = grimeTrack;
            _grime.knob = grimeKnob;
            _grime.label = grimeLabel;
            Sync(_wear, look != null ? look.Wear : 0f);
            Sync(_grime, look != null ? look.Grime : 0f);
        }

        /// <summary>One frame: each slider follows the fingertip that owns it.</summary>
        public void Tick(float dt)
        {
            Init();
            // Edited in the Inspector while no finger holds that slider: take it first, so a drag of
            // the other slider doesn't write back a stale value (Phase A review 5).
            if (look != null && _wear.owner < 0 && !Mathf.Approximately(look.Wear, _wear.value)) Sync(_wear, look.Wear);
            if (look != null && _grime.owner < 0 && !Mathf.Approximately(look.Grime, _grime.value)) Sync(_grime, look.Grime);
            bool changed = Step1(_wear) | Step1(_grime);
            if (changed && look != null)
            {
                look.Set(_wear.value, _grime.value);
            }
        }

        bool Step1(Slider s)
        {
            if (s.track == null) return false;
            float x = 0f;
            bool touched = false;
            if (s.owner >= 0 && !Along(s, s.owner, out x)) s.owner = -1;
            if (s.owner < 0)
            {
                for (int h = 0; h < 2; h++)
                {
                    if (Along(s, h, out x))
                    {
                        s.owner = h;
                        touched = true;
                        break;
                    }
                }
            }

            if (s.owner < 0) return false;
            Hand hand = (Hand)s.owner;
            if (touched && haptics != null) haptics.Pulse(hand, 0.15f, 0.02f);
            float v = Mathf.Clamp01(x / length + 0.5f);
            if (Mathf.Abs(v - s.value) < 1e-5f) return false;
            int step = Mathf.RoundToInt(v / Step);
            if (step != s.step && !touched && haptics != null) haptics.Pulse(hand, 0.08f, 0.01f);
            Sync(s, v);
            return true;
        }

        // The fingertip of hand h is in the slider's touch box; x is how far along the track.
        bool Along(Slider s, int h, out float x)
        {
            x = 0f;
            if (fingertips == null || !fingertips.TryGet((Hand)h, out Vector3 world)) return false;
            Vector3 p = s.track.InverseTransformPoint(world);
            x = p.x;
            return Mathf.Abs(p.x) <= 0.5f * length + zoneMargin.x
                && Mathf.Abs(p.y) <= zoneMargin.y
                && Mathf.Abs(p.z) <= zoneMargin.z;
        }

        void Sync(Slider s, float v)
        {
            s.value = v;
            s.step = Mathf.RoundToInt(v / Step);
            if (s.knob != null && s.track != null)
            {
                Vector3 local = s.knob.localPosition;
                local.x = (v - 0.5f) * length;
                s.knob.localPosition = local;
            }

            if (s.label != null) s.label.SetText(s.format, v);
        }
    }
}

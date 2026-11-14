using System;
using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The grabbable throttle. This object is the pivot; <see cref="handle"/> swings about
    /// its local X axis. While held, the handle follows the hand (relative to where it was
    /// grabbed); when released it stays put. Each new notch clicks and buzzes the holding hand.
    /// </summary>
    public class ThrottleLever : XRBaseInteractable
    {
        [SerializeField] Transform handle;
        [Tooltip("Swing either side of upright, in degrees.")]
        [SerializeField] float maxAngle = 35f;
        [Tooltip("Starting position, 0 (full back) to 1 (full forward). 0.325 is the middle of Stop.")]
        [SerializeField] float startNormalized = 0.325f;
        [SerializeField] AudioSource click;
        [SerializeField] MechHaptics haptics;
        [SerializeField] float pulseAmplitude = 0.4f;
        [SerializeField] float pulseDuration = 0.05f;

        LeverArc _arc;
        readonly ThrottleDetents _detents = new ThrottleDetents();

        /// <summary>Lever position, 0 (full back) to 1 (full forward).</summary>
        public float Normalized => _arc.Normalized;

        /// <summary>The notch the lever is in.</summary>
        public ThrottleStep Step => _detents.Current;

        public bool IsHeld => isSelected;

        /// <summary>Raised when the lever enters a new notch.</summary>
        public event Action<ThrottleStep> StepChanged;

        protected override void Awake()
        {
            base.Awake();
            _arc = new LeverArc(maxAngle, startNormalized);
            _detents.Update(_arc.Normalized);
            ApplyHandleRotation();

            if (click != null && click.clip == null)
            {
                click.clip = MakeClickClip();
            }
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            _arc.BeginGrab(LocalHand(args.interactorObject));
        }

        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase updatePhase)
        {
            base.ProcessInteractable(updatePhase);

            if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic || !isSelected)
            {
                return;
            }

            var interactor = interactorsSelecting[0];
            _arc.Drag(LocalHand(interactor));
            ApplyHandleRotation();

            if (_detents.Update(_arc.Normalized))
            {
                OnDetent(interactor);
            }
        }

        public override Transform GetAttachTransform(IXRInteractor interactor) => handle;

        Vector3 LocalHand(IXRInteractor interactor)
        {
            return transform.InverseTransformPoint(interactor.GetAttachTransform(this).position);
        }

        void ApplyHandleRotation()
        {
            if (handle != null)
            {
                handle.localRotation = Quaternion.Euler(_arc.Angle, 0f, 0f);
            }
        }

        void OnDetent(IXRInteractor interactor)
        {
            if (click != null)
            {
                click.Play();
            }

            if (haptics != null)
            {
                var hand = interactor.handedness == InteractorHandedness.Right ? Hand.Right : Hand.Left;
                haptics.Pulse(hand, pulseAmplitude, pulseDuration);
            }

            StepChanged?.Invoke(_detents.Current);
        }

        // A short mechanical tick, so the greybox needs no audio asset.
        static AudioClip MakeClickClip()
        {
            const int rate = 44100;
            const float length = 0.035f;
            int n = Mathf.CeilToInt(rate * length);
            var data = new float[n];
            var rng = new System.Random(379);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                float envelope = Mathf.Exp(-t * 180f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float tone = Mathf.Sin(2f * Mathf.PI * 1800f * t);
                data[i] = envelope * (0.6f * noise + 0.4f * tone) * 0.8f;
            }

            var clip = AudioClip.Create("ThrottleClick", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

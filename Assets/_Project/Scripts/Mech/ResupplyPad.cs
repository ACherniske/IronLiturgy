using System;
using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// A marked resupply pad. While the mech stands stopped on it and the rack is missing boxes,
    /// one box clanks into the rack every 1.5 s. The lamp post is amber while a rack slot is empty
    /// (delivering, or waiting for a kicked box to fade) and green once every slot is filled; dark
    /// while the mech is off the pad.
    /// </summary>
    public class ResupplyPad : MonoBehaviour
    {
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly Color Amber = new Color(1f, 0.55f, 0.05f);
        static readonly Color Green = new Color(0.15f, 0.95f, 0.25f);
        static readonly Color Dark = new Color(0.12f, 0.12f, 0.12f);

        [Tooltip("The pad's volume: the mech root must be inside it.")]
        [SerializeField] BoxCollider area;
        [SerializeField] MechMover mover;
        [SerializeField] AmmoRack rack;
        [SerializeField] Renderer lamp;
        [SerializeField] float secondsPerBox = 1.5f;
        [Tooltip("Below this speed (m/s) the mech counts as stopped.")]
        [SerializeField] float stoppedBelow = 0.1f;

        Resupply _resupply;
        MaterialPropertyBlock _block;
        int _shown = -1;
        bool _ready;

        public event Action<ResupplyPad> BoxDelivered;

        /// <summary>True while the mech root stands inside the pad's volume.</summary>
        public bool MechOnPad { get; private set; }

        void Awake() => Init();

        public void Init()
        {
            if (_ready)
            {
                return;
            }

            _ready = true;
            _resupply = new Resupply(secondsPerBox);
            _block = new MaterialPropertyBlock();
            if (area == null)
            {
                area = GetComponent<BoxCollider>();
            }

            if (mover == null)
            {
                mover = FindAnyObjectByType<MechMover>();
            }

            if (rack == null && mover != null)
            {
                rack = mover.GetComponentInChildren<AmmoRack>(true);
            }
        }

        void Update() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            Init();
            if (mover == null || rack == null || area == null)
            {
                return;
            }

            MechOnPad = Inside(mover.transform.position);
            bool stopped = mover.Motion == null || Mathf.Abs(mover.Motion.Speed) < stoppedBelow;
            int missing = rack.Missing;
            if (_resupply.Tick(MechOnPad, stopped, missing, dt) && rack.Deliver())
            {
                BoxDelivered?.Invoke(this);
            }

            // Green only when every slot has its box: while kicked boxes still fade, Missing reads 0
            // but a slot is empty, so the lamp stays amber (phase review).
            ShowLamp(!MechOnPad ? 0 : (rack.Full ? 2 : 1));
        }

        bool Inside(Vector3 world)
        {
            Vector3 local = area.transform.InverseTransformPoint(world) - area.center;
            Vector3 half = area.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.z) <= half.z && Mathf.Abs(local.y) <= half.y;
        }

        // 0 dark, 1 amber (delivering), 2 green (rack full).
        void ShowLamp(int state)
        {
            if (lamp == null || state == _shown)
            {
                return;
            }

            _shown = state;
            Color c = state == 1 ? Amber : state == 2 ? Green : Dark;
            lamp.GetPropertyBlock(_block);
            _block.SetColor(ColorId, c);
            _block.SetColor(EmissionId, state == 0 ? Color.black : c * 2f);
            lamp.SetPropertyBlock(_block);
        }
    }
}

using IronLiturgy.Core;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The key on its hook (overhead panels plan, Task 5; owner 2026-12-09: "hang from split ring"): <see cref="ring"/>
    /// hangs from the hook at its origin and swings under gravity and the cockpit's motion; <see cref="key"/> and
    /// <see cref="streamer"/> (the REMOVE BEFORE FLIGHT tag) hang side by side from points on the ring's bottom
    /// wire and swing on it (each is light against what holds it: neither pulls the ring). The tag keeps its
    /// centre <see cref="sideClear"/> on its side of the key's plane, so it never swings through the key. Each
    /// piece's local +Y, as authored, points from its pivot along its length; each turns the least way from that
    /// rest, so its faces stay as they were made. Each keeps its far end <see cref="Clearance"/> off the panel (this
    /// transform's XZ plane). A move of more than <see cref="TeleportDistance"/> in a frame (a load, a respawn)
    /// starts it again at rest.
    /// The cockpit's key is also the master key (cockpit move plan, Task 5): a key that is a grab item takes the ring and
    /// the tag with it when grabbed (<see cref="Release"/>; owner 2026-12-09: one group): the ring then hangs from the
    /// key's bow (the ring's key point at the key's pivot) and the tag from the ring, wherever the key is (a hand, the
    /// keyhole); all hang on the hook again when the key comes home (its <see cref="LooseItem.ReturnedHome"/>, or
    /// <see cref="Rehang"/>).
    /// </summary>
    public class HangingKey : MonoBehaviour
    {
        /// <summary>How far each piece's end keeps off the panel (this transform's XZ plane), metres.</summary>
        public const float Clearance = 0.004f;
        public const float TeleportDistance = 0.25f;
        /// <summary>A key let go this near its hook hangs back on it, metres.</summary>
        public const float RehangReach = 0.06f;
        /// <summary>How far under a loose key its ring and tag look for something to lie on, metres.</summary>
        const float FloorSearch = 0.3f;

        // The ring's point opposite the key's, through its middle: its lowest when it hangs from the key, so the tag
        // hangs there once off the hook (owner, headset 2026-12-11: it hung up beside the key's bow).
        Vector3 LowOnRing => new Vector3(-keyOnRing.x, 2f * ringLength - keyOnRing.y, -keyOnRing.z);
        /// <summary>A free hand is a ball this big the key and the tag are knocked aside by (as the purge chain; look
        /// gate 2, owner 2026-12-09), metres.</summary>
        public const float HandReach = 0.035f;

        [Tooltip("The split ring: hangs from its origin (on the hook's arm); its +Y down through its middle at rest.")]
        [SerializeField] Transform ring;
        [Tooltip("Hangs from keyOnRing; its origin there (in its head hole), its +Y down its length at rest.")]
        [SerializeField] Transform key;
        [Tooltip("Hangs from tagOnRing; its origin there (in its hole), its +Y down its length at rest.")]
        [SerializeField] Transform streamer;
        [Tooltip("Where the key hangs on the ring, in the ring's space (its bottom wire).")]
        [SerializeField] Vector3 keyOnRing = new Vector3(-0.0012f, 0.0142f, 0f);
        [Tooltip("Where the tag hangs on the ring, in the ring's space, beside the key.")]
        [SerializeField] Vector3 tagOnRing = new Vector3(0.001f, 0.0142f, 0f);
        [Tooltip("The hook to the ring's middle, metres.")]
        [SerializeField] float ringLength = 0.0063f;
        [Tooltip("The hook to the ring's far side, metres: it keeps off the panel.")]
        [SerializeField] float ringReach = 0.0149f;
        [Tooltip("The key's ring point to its centre of mass, metres.")]
        [SerializeField] float keyLength = 0.013f;
        [Tooltip("The key's ring point to its tip, metres: the tip keeps off the panel.")]
        [SerializeField] float keyReach = 0.0265f;
        [Tooltip("The tag's ring point to its centre, in the tag's space: down the streamer (+Y, the way it hangs); any X, Z held, not swung.")]
        [SerializeField] Vector3 tagCentre = new Vector3(0f, 0.0496f, 0f);
        [Tooltip("The tag's ring point to the streamer's end, metres: the end keeps off the panel.")]
        [SerializeField] float tagReach = 0.1056f;
        [Tooltip("How far the tag's centre keeps off the key's plane, on the side it hangs (it mustn't swing through the key), metres.")]
        [SerializeField] float sideClear = 0.0015f;
        [Tooltip("The ring's friction on the hook, velocity damping per second.")]
        [SerializeField] float ringDrag = 5f;
        [Tooltip("The key's friction on the ring, velocity damping per second.")]
        [SerializeField] float keyDrag = 4f;
        [Tooltip("The streamer's air drag, velocity damping per second.")]
        [SerializeField] float tagDrag = 8f;
        [SerializeField, HideInInspector] Vector3 ringRestPosition;
        [SerializeField, HideInInspector] Quaternion ringRest = Quaternion.identity;
        [SerializeField, HideInInspector] Quaternion keyRest = Quaternion.identity;
        [SerializeField, HideInInspector] Quaternion tagRest = Quaternion.identity;
        [SerializeField, HideInInspector] bool hasRest;

        SwingPoint _ring, _key, _tag;
        Vector3 _side;     // in the key's space: the side of its plane the tag hangs
        Vector3 _offset;   // tagCentre's X and Z: held off its hang line
        Vector3 _lastHook;
        Vector3 _lastKey;
        bool _ready;
        bool _released;
        Transform _keyParent;
        XRBaseInteractable _keyGrab;
        LooseItem _keyHome;

        /// <summary>The key hangs on the ring (not taken off it).</summary>
        public bool KeyOnHook => !_released;

        /// <summary>Sets the parts from code (builders and tests); all at their authored rest, the key and the tag
        /// where they hang on the ring.</summary>
        public void Bind(Transform ringTransform, float ringCentre, float ringFar, Transform keyTransform, float keyCentre, float keyTip,
            Transform tagTransform, Vector3 tagCentreOnTag, float tagEnd, float keepOffKey)
        {
            ring = ringTransform;
            key = keyTransform;
            streamer = tagTransform;
            ringLength = ringCentre;
            ringReach = ringFar;
            keyLength = keyCentre;
            keyReach = keyTip;
            tagCentre = tagCentreOnTag;
            tagReach = tagEnd;
            sideClear = keepOffKey;
            keyOnRing = ring.InverseTransformPoint(key.position);
            tagOnRing = ring.InverseTransformPoint(streamer.position);
            ringRestPosition = ring.localPosition;
            ringRest = ring.localRotation;
            keyRest = key.localRotation;
            tagRest = streamer.localRotation;
            hasRest = true;
            _ready = false;
            Init();
        }

        void Awake() => Init();

        void OnDestroy() => Unhook();

        void OnEnable() => Application.onBeforeRender += FollowKey;

        void OnDisable() => Application.onBeforeRender -= FollowKey;

        /// <summary>Off the hook, the ring and tag catch up with the key's last move: XRI moves a held key once more just
        /// before render, after <see cref="Tick"/> posed them (review 2026-12-11). Only their pose: the next tick swings
        /// on from where the key is then.</summary>
        [BeforeRenderOrder(UnityEngine.XR.Interaction.Toolkit.XRInteractionUpdateOrder.k_BeforeRenderOrder + 1)]
        public void FollowKey()
        {
            if (!_released || key == null) return;
            Vector3 moved = key.position - _lastKey;
            if (moved.sqrMagnitude < 1e-12f || moved.sqrMagnitude > TeleportDistance * TeleportDistance) return;
            ring.position += moved;
            streamer.position += moved;
        }

        /// <summary>The key leaves the hook (a hand took it): the ring and the tag come with it, hanging from its bow;
        /// the key itself is left to whatever holds it.</summary>
        public void Release()
        {
            Init();
            _released = true;
            if (_ready) HangFromKey();
        }

        /// <summary>The key hangs on the ring again: back under the hook, at rest on its ring point.</summary>
        public void Rehang()
        {
            Init();
            if (!_ready) return;
            _released = false;
            if (key.parent != _keyParent) key.SetParent(_keyParent, true);
            key.localRotation = keyRest;
            AtRest();   // the ring back on the hook, the key and the tag on the ring
        }

        // The ring hung straight down from the key's bow, the tag straight down from the ring.
        void HangFromKey()
        {
            Vector3 at = key.position, down = Physics.gravity.sqrMagnitude > 0f ? Physics.gravity.normalized : Vector3.down;
            _ring.Place(at, at + down * ringLength);
            PoseFromKey(down, at);
            Vector3 tagPivot = ring.TransformPoint(LowOnRing);
            _tag.Place(tagPivot, tagPivot + down * tagCentre.y);
            Pose(streamer, tagRest, down, tagPivot);
            _lastKey = at;
        }

        // The ring hanging from the key: turned the least way so its hang line runs from its key point the other way
        // (its -Y along dir), then moved so its key point is on the key's pivot.
        void PoseFromKey(Vector3 dir, Vector3 at)
        {
            if (dir.sqrMagnitude < 1e-12f) return;
            Quaternion rest = Along(ring) * ringRest;
            ring.rotation = Quaternion.FromToRotation(rest * Vector3.down, dir) * rest;
            ring.position += at - ring.TransformPoint(keyOnRing);
        }

        void OnKeyGrabbed(SelectEnterEventArgs _) => Release();

        void Unhook()
        {
            if (_keyGrab != null) _keyGrab.selectEntered.RemoveListener(OnKeyGrabbed);
            if (_keyHome != null) _keyHome.ReturnedHome -= Rehang;
            _keyGrab = null;
            _keyHome = null;
        }

        readonly Vector3[] _hand = new Vector3[2];
        readonly bool[] _handFresh = new bool[2];
        readonly List<IXRInteractor> _interactors = new List<IXRInteractor>();
        XRInteractionManager _manager;

        void LateUpdate()
        {
            FeedHands();
            Tick(Time.deltaTime);
        }

        // One free hand a side from the rig: its hand interactor (not a ray), as the purge chain.
        void FeedHands()
        {
            if (_manager == null) _manager = FindAnyObjectByType<XRInteractionManager>();
            if (_manager == null) return;
            _manager.GetRegisteredInteractors(_interactors);
            bool left = false, right = false;
            foreach (var i in _interactors)
            {
                if (i is XRRayInteractor || !(i is XRBaseInputInteractor hand) || !hand.isActiveAndEnabled) continue;
                if (hand.handedness == InteractorHandedness.Left && !left) { left = true; HandAt(0, hand.transform.position); }
                else if (hand.handedness == InteractorHandedness.Right && !right) { right = true; HandAt(1, hand.transform.position); }
            }
        }

        /// <summary>A free hand (<paramref name="slot"/> 0 or 1) is at <paramref name="world"/> this frame: the key and
        /// the tag are knocked aside by it. Call before this frame's Tick.</summary>
        public void HandAt(int slot, Vector3 world)
        {
            if (slot < 0 || slot > 1 || float.IsNaN(world.x) || float.IsInfinity(world.x)) return;
            _hand[slot] = world;
            _handFresh[slot] = true;
        }

        void Knock(SwingPoint p)
        {
            for (int s = 0; s < 2; s++)
                if (_handFresh[s]) p.PushOut(_hand[s], HandReach);
        }

        void Init()
        {
            if (_ready || ring == null || key == null || streamer == null) return;
            _ready = true;
            _keyParent = key.parent;
            Unhook();
            _keyGrab = key.GetComponent<XRBaseInteractable>();
            if (_keyGrab != null) _keyGrab.selectEntered.AddListener(OnKeyGrabbed);
            _keyHome = key.GetComponent<LooseItem>();
            if (_keyHome != null) _keyHome.ReturnedHome += Rehang;
            if (!hasRest)
            {
                ringRestPosition = ring.localPosition;
                ringRest = ring.localRotation;
                keyRest = key.localRotation;
                tagRest = streamer.localRotation;
                hasRest = true;
            }

            _ring = new SwingPoint(ringLength) { Damping = ringDrag };
            _key = new SwingPoint(keyLength) { Damping = keyDrag };
            _offset = new Vector3(tagCentre.x, 0f, tagCentre.z);
            _tag = new SwingPoint(tagCentre.y) { Damping = tagDrag };
            AtRest();
        }

        Quaternion Along(Transform t) => t.parent != null ? t.parent.rotation : Quaternion.identity;

        // All hanging as authored, from where the hook is now.
        const float Free = -1e6f;   // a clearance no plane asks for: off the hook, nothing to keep off

        void AtRest()
        {
            if (_released)
            {
                HangFromKey();
                return;
            }

            Vector3 hook = Hook();
            Vector3 dir = Along(ring) * ringRest * Vector3.up;
            _ring.Place(hook, hook + dir * ringLength);
            Pose(ring, ringRest, dir, hook);

            if (!_released)
            {
                Vector3 pivot = ring.TransformPoint(keyOnRing);
                dir = Along(key) * keyRest * Vector3.up;
                _key.Place(pivot, pivot + dir * keyLength);
                Pose(key, keyRest, dir, pivot);
            }

            Vector3 tagPivot = ring.TransformPoint(tagOnRing);
            dir = Along(streamer) * tagRest * Vector3.up;
            _tag.Place(tagPivot, tagPivot + dir * tagCentre.y);
            Pose(streamer, tagRest, dir, tagPivot);
            Vector3 centre = streamer.TransformPoint(tagCentre);
            if (!_released) _side = Vector3.Dot(key.InverseTransformPoint(centre), Vector3.right) >= 0f ? Vector3.right : Vector3.left;
            _lastHook = hook;
        }

        Vector3 Hook() => ring.parent != null ? ring.parent.TransformPoint(ringRestPosition) : ringRestPosition;

        /// <summary>One frame: all swing. A paused frame (dt 0) moves nothing.</summary>
        public void Tick(float dt)
        {
            Init();
            if (!_ready || !(dt > 0f)) return;
            Vector3 hook = Hook();
            Vector3 g = Physics.gravity;
            if (_released)
            {
                // Off the hook: the ring swings from the key's bow, the tag from the ring; nothing near a panel, and no
                // hand knocks them (the holding hand is round them).
                Vector3 at = key.position;
                if ((at - _lastKey).sqrMagnitude > TeleportDistance * TeleportDistance)
                {
                    HangFromKey();
                    return;
                }

                // Let go by the hook: it hangs back up (owner, headset 2026-12-11: "I can't hang the key back up").
                if (_keyHome != null && _keyHome.IsLoose && _keyGrab != null && !_keyGrab.isSelected
                    && (at - hook).sqrMagnitude < RehangReach * RehangReach)
                {
                    _keyHome.GoHome();
                    return;
                }

                // The air is the cabin's: it moves with the hook's frame, not the hand (review 2026-12-11).
                Vector3 cabin = hook - _lastHook;
                _lastKey = at;
                // Lying loose, the ring and the tag lie on what's under the key, not through it (owner, headset
                // 2026-12-11: it looked to sit on the tag); held or in the keyhole, nothing near.
                Vector3 floor = at, up = Vector3.up;
                float ringClear = Free, tagClear = Free;
                if (_keyGrab != null && !_keyGrab.isSelected
                    && Physics.Raycast(at, Vector3.down, out RaycastHit under, FloorSearch, ~0, QueryTriggerInteraction.Ignore))
                {
                    floor = under.point;
                    up = under.normal;
                    ringClear = AtCentre(at, floor, up, Clearance * 0.25f, ringLength, ringReach);
                }

                _ring.Step(at, g, dt, floor, up, ringClear, cabin);
                PoseFromKey(_ring.Position - at, at);
                Vector3 pivotOff = ring.TransformPoint(LowOnRing);
                if (ringClear != Free) tagClear = AtCentre(pivotOff, floor, up, Clearance * 0.25f, tagCentre.y, tagReach);
                _tag.Step(pivotOff, g, dt, floor, up, tagClear, cabin);
                Pose(streamer, tagRest, _tag.Position - pivotOff, pivotOff);
                _lastHook = hook;
                _handFresh[0] = _handFresh[1] = false;
                return;
            }

            if ((hook - _lastHook).sqrMagnitude > TeleportDistance * TeleportDistance)
            {
                AtRest();
                return;
            }

            Vector3 air = hook - _lastHook;   // the cabin's air moves with the hook
            _lastHook = hook;
            Vector3 plane = transform.position, normal = transform.up;
            float k = Mathf.Abs(transform.lossyScale.y);
            float clear = Clearance * (k > 1e-6f ? k : 1f);

            _ring.Step(hook, g, dt, plane, normal, AtCentre(hook, plane, normal, clear, ringLength, ringReach), air);
            Pose(ring, ringRest, _ring.Position - hook, hook);

            if (!_released)
            {
                Vector3 pivot = ring.TransformPoint(keyOnRing);
                _key.Step(pivot, g, dt, plane, normal, AtCentre(pivot, plane, normal, clear, keyLength, keyReach), air);
                if (_keyGrab == null || !_keyGrab.isHovered) Knock(_key);   // a hand reaching for the key doesn't knock it away
                Pose(key, keyRest, _key.Position - pivot, pivot);
            }

            Vector3 tagPivot = ring.TransformPoint(tagOnRing);
            _tag.Step(tagPivot, g, dt, plane, normal, AtCentre(tagPivot, plane, normal, clear, tagCentre.y, tagReach), air);
            Knock(_tag);
            // Its centre is the swung point plus the held offset (as last posed): that keeps off the key's plane.
            if (!_released) _tag.KeepOff(key.position - streamer.rotation * _offset, key.TransformDirection(_side), sideClear);
            Pose(streamer, tagRest, _tag.Position - tagPivot, tagPivot);
            _handFresh[0] = _handFresh[1] = false;
        }

        // The clearance at a piece's centre that keeps its far end (reach from the pivot) clear: the centre lies
        // centre/reach of the way from the pivot to the end, on the same line.
        static float AtCentre(Vector3 pivot, Vector3 plane, Vector3 normal, float clear, float centre, float reach)
        {
            float h = Vector3.Dot(pivot - plane, normal);
            return reach > centre ? h + (clear - h) * (centre / reach) : clear;
        }

        // Turns a piece the least way from its rest so its +Y (its hang line) lies along dir, at its pivot.
        void Pose(Transform t, Quaternion restLocal, Vector3 dir, Vector3 pivot)
        {
            if (dir.sqrMagnitude < 1e-12f) return;
            Quaternion rest = Along(t) * restLocal;
            t.SetPositionAndRotation(pivot, Quaternion.FromToRotation(rest * Vector3.up, dir) * rest);
        }
    }
}

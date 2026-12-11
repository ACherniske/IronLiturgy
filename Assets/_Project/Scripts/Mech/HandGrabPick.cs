using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// One hand's pick of what it grabs (deferred clean-up, owner 2026-12-09: breakers too hard to pick; the hand's
    /// dot not on what got grabbed). XRI's near grab sorted by attach point (the controller's grip to each control's
    /// cap) and offered only the first, even one a select filter then refused. As the hand's target filter: what any
    /// of a target's select filters refuses (its <see cref="CockpitGrabFilter"/>'s hands and reach, the chair's
    /// StickGate...) is not offered; those within the hand's near-grab radius come by their nearest surface to its grab
    /// point (what <see cref="CockpitGrabFilter"/> measures). A far cast (nothing that near) offers only the ray's first
    /// hit, and nothing if that is refused: with a target filter XRI no longer stops the ray there itself (review
    /// 2026-12-11), so a refused control would otherwise let the ray through to what is behind it. While something is that near, XRI hides the ray and its
    /// dot, so this shows its own small dot on the surface of what the hand would take. <see cref="CockpitHands"/>
    /// fits one to each hand.
    /// </summary>
    [DisallowMultipleComponent]
    public class HandGrabPick : MonoBehaviour, IXRTargetFilter
    {
        const float DotSize = 0.005f;
        const float FallbackRadius = 0.1f;

        [SerializeField] Material dotMaterial;

        Transform _dot;
        IXRInteractor _interactor;
        IXRInteractable _best;
        bool _processed;
        readonly List<IXRInteractable> _near = new List<IXRInteractable>();
        readonly List<float> _nearDistance = new List<float>();
        readonly List<IXRSelectFilter> _filters = new List<IXRSelectFilter>();

        public bool canProcess => isActiveAndEnabled;

        /// <summary>The dot (made on its first showing).</summary>
        public Transform Dot => _dot;

        public void SetDotMaterial(Material material)
        {
            dotMaterial = material;
            if (_dot != null) _dot.GetComponent<Renderer>().sharedMaterial = material;
        }

        public void Link(IXRInteractor interactor) { }

        public void Unlink(IXRInteractor interactor) { }

        public void Process(IXRInteractor interactor, List<IXRInteractable> targets, List<IXRInteractable> results)
        {
            _interactor = interactor;
            CockpitGrabFilter.KindOf(interactor, FallbackRadius, out Vector3 origin, out float radius);
            _near.Clear();
            _nearDistance.Clear();
            bool far = true;
            foreach (var target in targets)
            {
                if (target == null) continue;
                float d = CockpitGrabFilter.SurfaceDistance(origin, target, out _);
                if (d > radius) continue;
                far = false;
                if (!CanGrab(interactor, target)) continue;

                int i = _near.Count;
                while (i > 0 && _nearDistance[i - 1] > d) i--;   // stable: ties keep XRI's order
                _near.Insert(i, target);
                _nearDistance.Insert(i, d);
            }

            results.Clear();
            results.AddRange(_near);
            if (far && targets.Count > 0 && targets[0] != null && CanGrab(interactor, targets[0])) results.Add(targets[0]);
            _best = _near.Count > 0 ? _near[0] : null;
            _processed = true;
        }

        // Every select filter the target has decides, as XRI's select will: its registered ones (its starting ones,
        // from its Awake on), or its starting ones before that (edit mode). Nothing filtering it, anyone can.
        bool CanGrab(IXRInteractor interactor, IXRInteractable target)
        {
            if (!(target is XRBaseInteractable item) || !(interactor is IXRSelectInteractor hand)) return true;
            item.selectFilters.GetAll(_filters);
            if (_filters.Count == 0)
                foreach (var o in item.startingSelectFilters)
                    if (o is IXRSelectFilter starting) _filters.Add(starting);
            foreach (var filter in _filters)
                if (filter != null && filter.canProcess && !filter.Process(hand, item)) return false;
            return true;
        }

        Vector3 _on;   // the dot's point on the control, in the world

        void LateUpdate() => Refresh();

        void OnEnable() => Application.onBeforeRender += Hold;

        // After XRI's own before-render pose update (XRInteractionUpdateOrder.k_BeforeRenderOrder).
        [BeforeRenderOrder(XRInteractionUpdateOrder.k_BeforeRenderOrder + 1)]
        public void Hold()
        {
            // The dot rides on the hand; the hand moves once more just before render (review 2026-12-11): keep it on
            // the control's surface where it was put.
            if (_dot != null && _dot.gameObject.activeSelf) _dot.position = _on;
        }

        /// <summary>Shows the dot on what the hand would take if this frame offered something that near (and the hand
        /// holds nothing), else hides it. Called each frame after XRI's update.</summary>
        public void Refresh()
        {
            // Only on a breaker (owner, headset 2026-12-11): elsewhere it sometimes sat on the wrong spot and misled; on
            // the BREAKERS panel, where the caps stand close together, it helps.
            bool show = _processed && _best != null && !(_interactor is IXRSelectInteractor s && s.hasSelection)
                        && _best.transform.GetComponentInParent<CircuitBreaker>() != null;
            _processed = false;
            if (!show)
            {
                if (_dot != null) _dot.gameObject.SetActive(false);
                return;
            }

            MakeDot();
            CockpitGrabFilter.KindOf(_interactor, FallbackRadius, out Vector3 origin, out _);
            CockpitGrabFilter.SurfaceDistance(origin, _best, out Vector3 on);
            _on = on;
            _dot.position = on;
            float k = Mathf.Max(transform.lossyScale.x, 1e-6f);
            _dot.localScale = Vector3.one * (DotSize / k);
            _dot.gameObject.SetActive(true);
        }

        void MakeDot()
        {
            if (_dot != null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "GrabDot";
            var col = go.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = dotMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.layer = gameObject.layer;
            _dot = go.transform;
            _dot.SetParent(transform, false);
        }

        void OnDisable()
        {
            Application.onBeforeRender -= Hold;
            if (_dot != null) _dot.gameObject.SetActive(false);
        }
    }
}

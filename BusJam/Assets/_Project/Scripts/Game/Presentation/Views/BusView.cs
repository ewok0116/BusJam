using System.Collections;
using System.Collections.Generic;
using BusJam.Game.Config;
using UnityEngine;

namespace BusJam.Game.Presentation.Views
{
    /// <summary>
    /// Component on the Bus prefab. Seats are child transforms placed in the prefab, so
    /// moving a seat is a prefab edit, not a code change. Front of the bus points to +X.
    /// </summary>
    public sealed class BusView : MonoBehaviour
    {
        [Tooltip("Renderers that take the bus colour. White parts of the texture become the colour.")]
        [SerializeField] private Renderer[] tintRenderers;
        [Tooltip("Seat anchors in boarding order. Passenger feet go on the anchor, facing its forward.")]
        [SerializeField] private Transform[] seats;

        [Header("Exhaust smoke")]
        [Tooltip("Optional. Your own Particle System on the bus. Empty = a default puff effect is created at the back.")]
        [SerializeField] private ParticleSystem exhaust;
        [SerializeField] private Color smokeColor = new Color(0.85f, 0.85f, 0.88f, 0.9f);
        [Tooltip("Smoke position relative to the back-bottom corner of the bus.")]
        [SerializeField] private Vector3 exhaustOffset = new Vector3(-0.05f, 0.25f, -0.3f);

        [Header("Arrival bounce")]
        [Tooltip("How much the bus stretches up when it stops (0.06 = 6% taller at the peak).")]
        [SerializeField] private float bounceAmount = 0.06f;
        [SerializeField] private float bounceDuration = 0.45f;
        [SerializeField] private float bounceWobbles = 2.5f;

        [Header("Idling at the stop")]
        [Tooltip("Engine shake while waiting at the stop (0.012 = 1.2% height).")]
        [SerializeField] private float idleShake = 0.012f;
        [SerializeField] private float idleShakeSpeed = 22f;
        [Tooltip("Smoke while idling, relative to the smoke when driving off.")]
        [Range(0f, 1f)] [SerializeField] private float idleSmoke = 0.3f;

        private Vector3 _baseScale;
        private bool _idling;
        private float _bounceStart = -1f;
        private float _smokeRate = -1f;

        private readonly List<PassengerView> _seated = new List<PassengerView>();
        private MarkerDisplay _marker;

        public int BusIndex { get; private set; }

        private void Awake()
        {
            _baseScale = transform.localScale;
            float top = 1.5f;
            float back = -2f;
            if (tintRenderers != null && tintRenderers.Length > 0)
            {
                var bounds = tintRenderers[0].bounds;
                foreach (var r in tintRenderers) if (r != null) bounds.Encapsulate(r.bounds);
                // Local units: labels and accessories are children of this (possibly scaled) root.
                top = (bounds.max.y - transform.position.y) / Mathf.Max(0.0001f, transform.lossyScale.y);
                back = (bounds.min.x - transform.position.x) / Mathf.Max(0.0001f, transform.lossyScale.x);
            }
            if (exhaust == null) exhaust = ExhaustSmoke.Create(transform, new Vector3(back, 0f, 0f) + exhaustOffset, smokeColor);
            _smokeRate = exhaust.emission.rateOverTimeMultiplier;
            var label = BillboardLabel.Create(transform, new Vector3(0f, top + 0.45f, 0f), 6f);
            _marker = new MarkerDisplay(transform, label, top);
        }

        /// <summary>Camera that "Face Camera" accessories turn toward. Given by BoardView (from the composition root).</summary>
        public void SetViewCamera(Transform viewCamera) => _marker.ViewCamera = viewCamera;

        /// <param name="marker">Look of the bus kind from GameConfig (null = regular bus).</param>
        public void Setup(int busIndex, Color color, Vector3 position, MarkerVisual marker = null)
        {
            BusIndex = busIndex;
            ColorPainter.Paint(tintRenderers, color);
            transform.position = position;
            transform.rotation = Quaternion.identity;
            transform.localScale = _baseScale;
            _idling = false;
            _bounceStart = -1f;
            _marker.Set(marker);
            if (exhaust != null) exhaust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        public void Seat(PassengerView passenger, int seat)
        {
            if (seats == null || seats.Length == 0)
            {
                Debug.LogWarning("[BusJam] Bus prefab has no seat anchors.", this);
                passenger.SitDown(transform);
            }
            else
            {
                passenger.SitDown(seats[Mathf.Clamp(seat, 0, seats.Length - 1)]);
            }
            _seated.Add(passenger);
        }

        public List<PassengerView> TakeSeated()
        {
            var copy = new List<PassengerView>(_seated);
            _seated.Clear();
            return copy;
        }

        /// <summary>World bounds of the bus model (used for camera framing).</summary>
        public Bounds GetBounds()
        {
            var bounds = new Bounds(transform.position, Vector3.zero);
            if (tintRenderers == null) return bounds;
            foreach (var r in tintRenderers)
            {
                if (r != null) bounds.Encapsulate(r.bounds);
            }
            return bounds;
        }

        /// <summary>Starts or stops the exhaust puffs at full (driving) rate.</summary>
        public void SetSmoke(bool on) => SetSmoke(on, 1f);

        private void SetSmoke(bool on, float rate)
        {
            if (exhaust == null) return;
            if (!on)
            {
                exhaust.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                return;
            }
            var emission = exhaust.emission;
            emission.rateOverTimeMultiplier = _smokeRate * rate;
            if (!exhaust.isPlaying) exhaust.Play();
        }

        /// <summary>Waiting at the stop with the engine running: a small constant shake and light smoke.</summary>
        public void SetIdling(bool idling)
        {
            _idling = idling;
            if (idling) SetSmoke(true, idleSmoke);
            else SetSmoke(false);
        }

        /// <summary>
        /// Settles after pulling in: stretches up a little and back down a few times, fading out
        /// (pivot is on the ground, so it rises and sinks). Width shrinks slightly to keep the volume.
        /// </summary>
        public IEnumerator ArrivalBounce()
        {
            _bounceStart = Time.time;
            yield return new WaitForSeconds(bounceDuration);
        }

        private void Update()
        {
            float stretch = 0f;
            if (_bounceStart >= 0f && Time.time - _bounceStart < bounceDuration)
            {
                float k = (Time.time - _bounceStart) / bounceDuration;
                stretch = Mathf.Sin(k * bounceWobbles * 2f * Mathf.PI) * (1f - k) * bounceAmount;
            }
            else if (_idling)
            {
                stretch = Mathf.Sin(Time.time * idleShakeSpeed) * idleShake;
            }
            transform.localScale = new Vector3(_baseScale.x * (1f - stretch * 0.5f), _baseScale.y * (1f + stretch), _baseScale.z * (1f - stretch * 0.5f));
        }

        /// <summary>Drives away: speeds up from a standstill, puffing smoke while it goes.</summary>
        public IEnumerator DriveTo(Vector3 target, float duration)
        {
            var start = transform.position;
            _idling = false;
            SetSmoke(true);
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                transform.position = Vector3.Lerp(start, target, k * k); // ease in: pulls away, then speeds up
                yield return null;
            }
            transform.position = target;
            SetSmoke(false);
        }

        private void Reset() => tintRenderers = GetComponentsInChildren<Renderer>(true);

        private void OnValidate()
        {
            if (tintRenderers == null || tintRenderers.Length == 0) tintRenderers = GetComponentsInChildren<Renderer>(true);
        }
    }
}

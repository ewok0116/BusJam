using System.Collections;
using System.Collections.Generic;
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

        private readonly List<PassengerView> _seated = new List<PassengerView>();
        private BillboardLabel _label;

        public int BusIndex { get; private set; }

        private void Awake()
        {
            float top = 1.5f;
            if (tintRenderers != null && tintRenderers.Length > 0)
            {
                var bounds = tintRenderers[0].bounds;
                foreach (var r in tintRenderers) if (r != null) bounds.Encapsulate(r.bounds);
                top = bounds.max.y - transform.position.y;
            }
            _label = BillboardLabel.Create(transform, new Vector3(0f, top + 0.45f, 0f), 6f);
            _label.SetColor(new Color(1f, 0.85f, 0.2f));
        }

        /// <param name="reserved">Reserved buses show an "R" and accept only reserved passengers.</param>
        public void Setup(int busIndex, Color color, Vector3 position, bool reserved = false)
        {
            BusIndex = busIndex;
            ColorPainter.Paint(tintRenderers, color);
            transform.position = position;
            transform.rotation = Quaternion.identity;
            if (_label != null) _label.SetText(reserved ? "R" : string.Empty);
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

        public IEnumerator DriveTo(Vector3 target, float duration)
        {
            var start = transform.position;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                transform.position = Vector3.Lerp(start, target, k);
                yield return null;
            }
            transform.position = target;
        }

        private void Reset() => tintRenderers = GetComponentsInChildren<Renderer>(true);

        private void OnValidate()
        {
            if (tintRenderers == null || tintRenderers.Length == 0) tintRenderers = GetComponentsInChildren<Renderer>(true);
        }
    }
}

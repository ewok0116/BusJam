using BusJam.Game.Config;
using BusJam.Game.Presentation.Decorations;
using UnityEngine;

namespace BusJam.Game.Presentation.Views
{
    /// <summary>
    /// Shows a <see cref="MarkerVisual"/> on a view: the label text and the optional accessory model.
    /// Shared by PassengerView and BusView so neither knows about specific traits or bus kinds.
    /// </summary>
    public sealed class MarkerDisplay
    {
        private readonly Transform _owner;
        private readonly BillboardLabel _label;
        private readonly float _top;
        private readonly Bounds _body;
        private GameObject _accessory;
        private IPassengerDecoration[] _decorations = System.Array.Empty<IPassengerDecoration>();
        private GameObject _accessoryPrefab;

        public MarkerVisual Marker { get; private set; }

        /// <summary>Decoration scripts on the current accessory prefab (empty for plain models / no marker).</summary>
        public IPassengerDecoration[] Decorations => _decorations;

        /// <param name="body">Owner's body bounds in its local space, handed to decoration scripts.</param>
        public MarkerDisplay(Transform owner, BillboardLabel label, float top, Bounds body = default)
        {
            _owner = owner;
            _label = label;
            _top = top;
            _body = body;
        }

        /// <summary>Switches to a marker (null = none). The accessory is created only when it changes.</summary>
        public void Set(MarkerVisual marker)
        {
            Marker = marker;
            var prefab = marker != null ? marker.accessoryPrefab : null;
            if (prefab != _accessoryPrefab || (_accessory != null && marker != null && IsStale(marker)))
            {
                if (_accessory != null) Object.Destroy(_accessory);
                _accessory = null;
                _decorations = System.Array.Empty<IPassengerDecoration>();
                _accessoryPrefab = prefab;
                if (prefab != null)
                {
                    _accessory = Object.Instantiate(prefab, _owner);
                    _accessory.transform.localPosition = new Vector3(0f, _top, 0f) + marker.accessoryOffset;
                    _accessory.transform.localRotation = Quaternion.Euler(marker.accessoryRotation);
                    _accessory.transform.localScale = Vector3.one * (marker.accessoryScale > 0f ? marker.accessoryScale : 1f);
                    _decorations = _accessory.GetComponentsInChildren<IPassengerDecoration>(true);
                    foreach (var d in _decorations) d.Init(_owner, _body);
                }
            }
            foreach (var d in _decorations) d.ResetVisual();
            ShowOwn();
        }

        /// <summary>Forwards the rules' state to the decoration scripts (if any).</summary>
        public void Apply(in PassengerVisualState state)
        {
            foreach (var d in _decorations) d.Apply(state);
        }

        /// <summary>True if a decoration already shows the frozen state (no moves-left number needed).</summary>
        public bool ShowsFrozenState
        {
            get
            {
                foreach (var d in _decorations) if (d.ShowsFrozenState) return true;
                return false;
            }
        }

        // Offset/rotation/scale tweaked in GameConfig while playing: rebuild so the change shows at once.
        private bool IsStale(MarkerVisual marker)
        {
            var t = _accessory.transform;
            return t.localPosition != new Vector3(0f, _top, 0f) + marker.accessoryOffset
                   || t.localRotation != Quaternion.Euler(marker.accessoryRotation)
                   || t.localScale != Vector3.one * (marker.accessoryScale > 0f ? marker.accessoryScale : 1f);
        }

        /// <summary>The marker's own label and accessory (nothing for a regular passenger / bus).</summary>
        public void ShowOwn()
        {
            if (_accessory != null) _accessory.SetActive(true);
            if (_label == null) return;
            _label.SetText(Marker != null ? Marker.label : string.Empty);
            if (Marker != null) _label.SetColor(Marker.labelColor);
        }

        /// <summary>A state text instead of the marker's label (e.g. "?" while secret, ice moves left).</summary>
        public void ShowOverride(string text, Color color, bool showAccessory)
        {
            if (_accessory != null) _accessory.SetActive(showAccessory);
            if (_label == null) return;
            _label.SetText(text);
            _label.SetColor(color);
        }
    }
}

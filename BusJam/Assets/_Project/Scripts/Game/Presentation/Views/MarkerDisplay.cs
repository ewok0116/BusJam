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
        private readonly Transform _anchor;          // bone the accessory follows (null = owner)
        private readonly Matrix4x4 _anchorRestInverse; // owner space → anchor space, in the anchor's rest pose
        private Vector3 _appliedOffset, _appliedRotation;
        private float _appliedScale;
        private bool _appliedFaceCamera;
        private GameObject _accessory;
        private IPassengerDecoration[] _decorations = System.Array.Empty<IPassengerDecoration>();
        private GameObject _accessoryPrefab;

        public MarkerVisual Marker { get; private set; }

        private Transform _viewCamera;

        /// <summary>Camera the label and "Face Camera" accessories turn toward (passed in, not looked up).</summary>
        public Transform ViewCamera
        {
            get => _viewCamera;
            set
            {
                _viewCamera = value;
                if (_label != null) _label.SetCamera(value);
            }
        }

        /// <summary>Decoration scripts on the current accessory prefab (empty for plain models / no marker).</summary>
        public IPassengerDecoration[] Decorations => _decorations;

        /// <param name="body">Owner's body bounds in its local space, handed to decoration scripts.</param>
        /// <param name="anchor">Optional bone the accessory follows (e.g. the head), so it moves with the animation.</param>
        /// <param name="anchorRest">The anchor's rest pose in the owner's local space.</param>
        public MarkerDisplay(Transform owner, BillboardLabel label, float top, Bounds body = default,
            Transform anchor = null, Matrix4x4 anchorRest = default)
        {
            _owner = owner;
            _label = label;
            _top = top;
            _body = body;
            _anchor = anchor;
            _anchorRestInverse = anchor != null ? anchorRest.inverse : Matrix4x4.identity;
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
                    Place(marker);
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

        /// <summary>Lets the decorations change the body colour (e.g. icy while frozen).</summary>
        public Color TintBody(in PassengerVisualState state, Color color)
        {
            foreach (var d in _decorations) color = d.TintBody(state, color);
            return color;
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
        private bool IsStale(MarkerVisual marker) =>
            _appliedOffset != marker.accessoryOffset || _appliedRotation != marker.accessoryRotation
            || !Mathf.Approximately(_appliedScale, marker.accessoryScale) || _appliedFaceCamera != marker.faceCamera;

        // Offset/rotation/scale are given in the owner's space (above the top of the model). With an anchor
        // the accessory is re-expressed relative to the anchor's rest pose, then follows the anchor's animation.
        private void Place(MarkerVisual marker)
        {
            _appliedOffset = marker.accessoryOffset;
            _appliedRotation = marker.accessoryRotation;
            _appliedScale = marker.accessoryScale;
            _appliedFaceCamera = marker.faceCamera;
            var position = new Vector3(0f, _top, 0f) + marker.accessoryOffset;
            var rotation = Quaternion.Euler(marker.accessoryRotation);
            var scale = Vector3.one * (marker.accessoryScale > 0f ? marker.accessoryScale : 1f);
            var t = _accessory.transform;
            if (marker.faceCamera) _accessory.AddComponent<FaceCameraYaw>().Init(ViewCamera, rotation);
            if (_anchor == null)
            {
                t.localPosition = position;
                t.localRotation = rotation;
                t.localScale = scale;
                return;
            }
            var local = _anchorRestInverse * Matrix4x4.TRS(position, rotation, scale);
            t.SetParent(_anchor, false);
            t.localPosition = local.GetColumn(3);
            t.localRotation = local.rotation;
            t.localScale = local.lossyScale;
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

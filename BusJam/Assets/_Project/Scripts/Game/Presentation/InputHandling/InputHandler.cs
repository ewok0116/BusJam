using System;
using System.Collections.Generic;
using BusJam.Game.Presentation.Views;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BusJam.Game.Presentation.InputHandling
{
    /// <summary>
    /// Turns raw taps into intent. "Tapped" fires for any tap (used by tap-to-start screens);
    /// "PassengerTapped" fires only while gameplay input is enabled and a passenger was hit.
    /// Uses the legacy Input Manager (mouse clicks also cover single touches on mobile).
    /// Taps on UI buttons are left to the UI; taps on any UI panel never reach the passengers below it.
    /// </summary>
    public sealed class InputHandler : MonoBehaviour
    {
        private const float TapRadius = 0.2f;
        private const float MaxDistance = 200f;

        [Tooltip("Camera used to raycast taps. Defaults to Camera.main.")]
        [SerializeField] private Camera inputCamera;

        public event Action Tapped;
        public event Action<PassengerView> PassengerTapped;

        public bool GameplayEnabled { get; set; }

        private readonly List<RaycastResult> _uiHits = new List<RaycastResult>();

        public void Init(Camera camera) => inputCamera = camera;

        private void Update()
        {
            if (!UnityEngine.Input.GetMouseButtonDown(0)) return;

            bool overUi = PointerOverUi(out bool overButton);
            if (overButton) return; // the button handles it (e.g. settings), not "tap to start" or the board

            Tapped?.Invoke();
            if (overUi) return;

            if (inputCamera == null) inputCamera = Camera.main;
            if (!GameplayEnabled || inputCamera == null) return;

            var ray = inputCamera.ScreenPointToRay(UnityEngine.Input.mousePosition);
            if (Physics.SphereCast(ray, TapRadius, out var hit, MaxDistance)
                && hit.collider.GetComponentInParent<PassengerView>() is PassengerView view)
            {
                PassengerTapped?.Invoke(view);
            }
        }

        private bool PointerOverUi(out bool overButton)
        {
            overButton = false;
            var eventSystem = EventSystem.current;
            if (eventSystem == null) return false;

            var data = new PointerEventData(eventSystem) { position = UnityEngine.Input.mousePosition };
            _uiHits.Clear();
            eventSystem.RaycastAll(data, _uiHits);
            foreach (var hit in _uiHits)
            {
                var selectable = hit.gameObject.GetComponentInParent<Selectable>();
                if (selectable != null && selectable.IsInteractable()) overButton = true;
            }
            return _uiHits.Count > 0;
        }
    }
}

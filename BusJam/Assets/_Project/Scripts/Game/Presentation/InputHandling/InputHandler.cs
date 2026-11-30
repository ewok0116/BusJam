using System;
using BusJam.Game.Presentation.Views;
using UnityEngine;

namespace BusJam.Game.Presentation.InputHandling
{
    /// <summary>
    /// Turns raw taps into intent. "Tapped" fires for any tap (used by tap-to-start screens);
    /// "PassengerTapped" fires only while gameplay input is enabled and a passenger was hit.
    /// Uses the legacy Input Manager (mouse clicks also cover single touches on mobile).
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

        public void Init(Camera camera) => inputCamera = camera;

        private void Update()
        {
            if (!UnityEngine.Input.GetMouseButtonDown(0)) return;

            Tapped?.Invoke();

            if (inputCamera == null) inputCamera = Camera.main;
            if (!GameplayEnabled || inputCamera == null) return;

            var ray = inputCamera.ScreenPointToRay(UnityEngine.Input.mousePosition);
            if (Physics.SphereCast(ray, TapRadius, out var hit, MaxDistance)
                && hit.collider.GetComponentInParent<PassengerView>() is PassengerView view)
            {
                PassengerTapped?.Invoke(view);
            }
        }
    }
}

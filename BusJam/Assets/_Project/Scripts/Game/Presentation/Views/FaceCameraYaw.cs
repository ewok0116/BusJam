using UnityEngine;

namespace BusJam.Game.Presentation.Views
{
    /// <summary>
    /// Keeps an accessory turned toward the camera (around the vertical axis only), whichever way its owner
    /// faces: e.g. the "R" on the reserved cap stays readable while the passenger walks or sits sideways in a bus.
    /// The accessory still follows its parent's position. Added at runtime by MarkerDisplay when the
    /// marker's "Face Camera" is on. The camera is handed in (composition root → BoardView → view),
    /// it is not looked up globally.
    /// </summary>
    public sealed class FaceCameraYaw : MonoBehaviour
    {
        private Transform _camera;
        private Quaternion _baseRotation = Quaternion.identity;

        /// <param name="viewCamera">Camera to face. Null = faces the world's forward axis.</param>
        /// <param name="baseRotation">Rotation of the accessory relative to the camera (the marker's rotation).</param>
        public void Init(Transform viewCamera, Quaternion baseRotation)
        {
            _camera = viewCamera;
            _baseRotation = baseRotation;
        }

        private void LateUpdate()
        {
            float yaw = _camera != null ? _camera.eulerAngles.y : 0f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f) * _baseRotation;
        }
    }
}

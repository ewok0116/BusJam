using UnityEngine;

namespace BusJam.Game.Presentation.Views
{
    /// <summary>
    /// Keeps an accessory turned toward the camera (around the vertical axis only), whichever way its owner
    /// faces: e.g. the "R" on the reserved cap stays readable while the passenger walks or sits sideways in a bus.
    /// The accessory still follows its parent's position. Added at runtime by MarkerDisplay when the
    /// marker's "Face Camera" is on.
    /// </summary>
    public sealed class FaceCameraYaw : MonoBehaviour
    {
        /// <summary>Rotation of the accessory when the camera looks straight ahead (the marker's rotation).</summary>
        public Quaternion baseRotation = Quaternion.identity;

        private Camera _camera;

        private void LateUpdate()
        {
            if (_camera == null) _camera = Camera.main;
            float yaw = _camera != null ? _camera.transform.eulerAngles.y : 0f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f) * baseRotation;
        }
    }
}

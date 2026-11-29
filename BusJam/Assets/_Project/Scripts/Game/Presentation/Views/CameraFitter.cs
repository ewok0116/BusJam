using UnityEngine;

namespace BusJam.Game.Presentation.Views
{
    /// <summary>
    /// Frames the playfield for any screen aspect: a fixed tilt and field of view, and a
    /// distance chosen so the given bounds fit both horizontally and vertically.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraFitter : MonoBehaviour
    {
        private Camera _camera;

        public Camera Camera => _camera != null ? _camera : _camera = GetComponent<Camera>();

        public void Fit(Bounds bounds, float pitch, float fieldOfView, float padding, float topOffset)
        {
            var cam = Camera;
            pitch = Mathf.Clamp(pitch, 30f, 89f);
            cam.orthographic = false;
            cam.fieldOfView = Mathf.Clamp(fieldOfView, 15f, 70f);
            transform.rotation = Quaternion.Euler(pitch, 0f, 0f);

            float tanV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * Mathf.Max(0.1f, cam.aspect);
            float halfDepth = bounds.extents.z * Mathf.Sin(pitch * Mathf.Deg2Rad) + padding;
            float halfWidth = bounds.extents.x + padding;
            float distance = Mathf.Max(halfDepth / tanV, halfWidth / tanH) * 1.04f;

            var focus = bounds.center + Vector3.forward * topOffset;
            focus.y = 0f;
            transform.position = focus - transform.forward * distance;
        }
    }
}

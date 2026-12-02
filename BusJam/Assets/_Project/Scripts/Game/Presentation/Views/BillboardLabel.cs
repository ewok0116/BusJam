using TMPro;
using UnityEngine;

namespace BusJam.Game.Presentation.Views
{
    /// <summary>
    /// Small world-space text (TextMeshPro) that always faces the camera.
    /// Used for trait markers: "?" (secret), "R" (reserved), ice move counter.
    /// </summary>
    public sealed class BillboardLabel : MonoBehaviour
    {
        private TextMeshPro _text;
        private Transform _camera;

        public static BillboardLabel Create(Transform parent, Vector3 localPosition, float fontSize)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;

            var text = go.AddComponent<TextMeshPro>();
            text.fontSize = fontSize;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.outlineWidth = 0.25f;
            text.outlineColor = new Color32(20, 24, 40, 255);
            text.rectTransform.sizeDelta = new Vector2(2f, 1f);

            var label = go.AddComponent<BillboardLabel>();
            label._text = text;
            label.SetText(string.Empty);
            return label;
        }

        public void SetText(string value)
        {
            _text.text = value;
            _text.enabled = !string.IsNullOrEmpty(value);
        }

        public void SetColor(Color color) => _text.color = color;

        /// <summary>Camera to face, handed in by the view (from the composition root).</summary>
        public void SetCamera(Transform viewCamera) => _camera = viewCamera;

        private void LateUpdate()
        {
            if (!_text.enabled) return;
            if (_camera != null) transform.rotation = _camera.rotation;
        }
    }
}

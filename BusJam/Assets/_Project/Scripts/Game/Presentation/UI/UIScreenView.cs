using TMPro;
using UnityEngine;

namespace BusJam.Game.Presentation.UI
{
    /// <summary>
    /// Base for scene-authored UI screens. Layout and styling live in the scene / prefab;
    /// these components only show, hide and fill in text.
    /// </summary>
    public abstract class UIScreenView : MonoBehaviour
    {
        public bool IsVisible => gameObject.activeSelf;
        public void Show() => gameObject.SetActive(true);
        public void Hide() => gameObject.SetActive(false);

        protected static string FormatTime(float seconds)
        {
            int total = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return $"{total / 60:0}:{total % 60:00}";
        }

        protected static void SetText(TMP_Text label, string value)
        {
            if (label != null) label.text = value;
        }
    }
}

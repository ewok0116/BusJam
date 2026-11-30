using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BusJam.Game.Presentation.UI
{
    /// <summary>In-game HUD: level badge, countdown badge and the "tap to start" prompt.</summary>
    public sealed class HudView : UIScreenView
    {
        [SerializeField] private TMP_Text levelNumber;
        [SerializeField] private TMP_Text timerLabel;
        [SerializeField] private Image timerBadge;
        [SerializeField] private float warningThreshold = 10f;
        [SerializeField] private Color normalTextColor = new Color(0.16f, 0.22f, 0.38f);
        [SerializeField] private Color warningBadgeColor = new Color(0.90f, 0.25f, 0.22f);

        [Header("Tap to start")]
        [Tooltip("Optional. Leave empty and a default label is created at runtime; assign your own to restyle it.")]
        [SerializeField] private TMP_Text tapToStartLabel;
        [SerializeField] private float tapToStartFontSize = 72f;

        private bool _pulse;

        public void SetLevel(int level) => SetText(levelNumber, level.ToString());

        public void SetTime(float remaining)
        {
            bool warning = remaining <= warningThreshold;
            SetText(timerLabel, FormatTime(remaining));
            if (timerLabel != null) timerLabel.color = warning ? Color.white : normalTextColor;
            if (timerBadge != null) timerBadge.color = warning ? warningBadgeColor : Color.white;
        }

        /// <summary>Shows the pulsing prompt while the level waits for the first tap.</summary>
        public void ShowTapToStart(bool resumed)
        {
            if (tapToStartLabel == null) tapToStartLabel = CreateTapToStartLabel();
            tapToStartLabel.text = resumed ? "TAP TO CONTINUE" : "TAP TO START";
            tapToStartLabel.gameObject.SetActive(true);
            _pulse = true;
        }

        public void HideTapToStart()
        {
            _pulse = false;
            if (tapToStartLabel != null) tapToStartLabel.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!_pulse || tapToStartLabel == null) return;
            var c = tapToStartLabel.color;
            c.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.5f));
            tapToStartLabel.color = c;
        }

        private TMP_Text CreateTapToStartLabel()
        {
            var go = new GameObject("TapToStart", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = new Vector2(0f, 0.18f);
            rect.anchorMax = new Vector2(1f, 0.30f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var text = go.AddComponent<TextMeshProUGUI>();
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = tapToStartFontSize;
            text.fontStyle = FontStyles.Bold;
            text.color = Color.white;
            text.outlineWidth = 0.25f;
            text.outlineColor = new Color32(30, 40, 70, 255);
            text.raycastTarget = false;
            return text;
        }
    }
}
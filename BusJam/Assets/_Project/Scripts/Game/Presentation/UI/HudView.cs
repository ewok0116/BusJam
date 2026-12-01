using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BusJam.Game.Presentation.UI
{
    /// <summary>In-game HUD: level badge and countdown badge.</summary>
    public sealed class HudView : UIScreenView
    {
        [SerializeField] private TMP_Text levelNumber;
        [SerializeField] private TMP_Text timerLabel;
        [SerializeField] private Image timerBadge;
        [SerializeField] private float warningThreshold = 10f;
        [SerializeField] private Color normalTextColor = new Color(0.16f, 0.22f, 0.38f);
        [SerializeField] private Color warningBadgeColor = new Color(0.90f, 0.25f, 0.22f);

        public void SetLevel(int level) => SetText(levelNumber, level.ToString());

        public void SetTime(float remaining)
        {
            bool warning = remaining <= warningThreshold;
            SetText(timerLabel, FormatTime(remaining));
            if (timerLabel != null) timerLabel.color = warning ? Color.white : normalTextColor;
            if (timerBadge != null) timerBadge.color = warning ? warningBadgeColor : Color.white;
        }
    }
}

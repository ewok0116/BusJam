using TMPro;
using UnityEngine;

namespace BusJam.Game.Presentation.UI
{
    /// <summary>Start screen: level number, the time constraint, and "tap to start".</summary>
    public sealed class StartScreenView : UIScreenView
    {
        [SerializeField] private TMP_Text levelLabel;
        [SerializeField] private TMP_Text timeLabel;
        [SerializeField] private TMP_Text resumeLabel;
        [SerializeField] private TMP_Text hintLabel;

        public void Setup(int levelNumber, float timeLimit, float remaining, bool resumed)
        {
            SetText(levelLabel, $"Level {levelNumber}");
            SetText(timeLabel, $"Time limit: {FormatTime(timeLimit)}");
            SetText(resumeLabel, resumed ? $"Continue where you left off ({FormatTime(remaining)} left)" : string.Empty);
            SetText(hintLabel, resumed ? "TAP TO CONTINUE" : "TAP TO START");
        }

        public void Animate(float time)
        {
            if (hintLabel == null) return;
            var c = hintLabel.color;
            c.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(time * 2.5f));
            hintLabel.color = c;
        }
    }
}

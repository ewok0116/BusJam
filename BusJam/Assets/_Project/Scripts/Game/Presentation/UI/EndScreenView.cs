using BusJam.Core.Logic;
using TMPro;
using UnityEngine;

namespace BusJam.Game.Presentation.UI
{
    /// <summary>Level complete / failed screen.</summary>
    public sealed class EndScreenView : UIScreenView
    {
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text subtitleLabel;
        [SerializeField] private TMP_Text hintLabel;
        [SerializeField] private Color winColor = new Color(0.45f, 1f, 0.5f);
        [SerializeField] private Color failColor = new Color(1f, 0.4f, 0.35f);

        public void ShowWin(int levelNumber, bool testRun)
        {
            SetText(titleLabel, "LEVEL COMPLETE!");
            if (titleLabel != null) titleLabel.color = winColor;
            SetText(subtitleLabel, $"Level {levelNumber} cleared");
            SetText(hintLabel, testRun ? "TAP TO RETURN TO EDITOR" : "TAP FOR NEXT LEVEL");
            Show();
        }

        public void ShowFail(FailReason reason, int levelNumber)
        {
            SetText(titleLabel, reason == FailReason.TimeUp ? "TIME'S UP!" : "NO SPACE LEFT!");
            if (titleLabel != null) titleLabel.color = failColor;
            SetText(subtitleLabel, reason == FailReason.TimeUp
                ? $"Level {levelNumber}: the clock ran out"
                : $"Level {levelNumber}: the waiting area is full");
            SetText(hintLabel, "TAP TO RETRY");
            Show();
        }
    }
}

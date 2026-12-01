using TMPro;
using UnityEngine;

namespace BusJam.Game.Presentation.UI
{
    /// <summary>
    /// "Tap to start" panel shown over the level before the timer runs.
    /// The panel is built in the scene; this only shows/hides it and fills in the optional labels.
    /// </summary>
    public sealed class StartScreenView : UIScreenView
    {
        [Tooltip("Optional. Gets \"Level N\".")]
        [SerializeField] private TMP_Text levelLabel;
        [Tooltip("Optional. Gets \"TAP TO START\" / \"TAP TO CONTINUE\" and pulses.")]
        [SerializeField] private TMP_Text hintLabel;
        [SerializeField] private bool pulseHint = true;

        public void Show(int levelNumber, bool resumed)
        {
            SetText(levelLabel, $"Level {levelNumber}");
            SetText(hintLabel, resumed ? "TAP TO CONTINUE" : "TAP TO START");
            Show();
        }

        private void Update()
        {
            if (!pulseHint || hintLabel == null) return;
            var c = hintLabel.color;
            c.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.5f));
            hintLabel.color = c;
        }
    }
}

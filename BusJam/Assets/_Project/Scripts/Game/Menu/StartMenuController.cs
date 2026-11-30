using BusJam.Game.LevelEditor;
using BusJam.Game.Persistence;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BusJam.Game.Menu
{
    /// <summary>
    /// Start scene: shows the next level on a big button and "tap to start".
    /// Pressing the button or tapping anywhere loads the Game scene.
    /// </summary>
    public sealed class StartMenuController : MonoBehaviour
    {
        [SerializeField] private Button playButton;
        [SerializeField] private TMP_Text playButtonLabel;
        [SerializeField] private TMP_Text hintLabel;
        [SerializeField] private TMP_Text resumeLabel;

        [Tooltip("Ignores taps right after the scene opens (e.g. the tap that closed the end screen).")]
        [SerializeField] private float inputDelay = 0.35f;
        [SerializeField] private float pulseAmount = 0.04f;

        private float _openedAt;
        private bool _loading;

        private void Start()
        {
            var save = new SaveSystem();
            int levelIndex = save.Data.levelIndex;
            bool resumed = save.HasProgressFor(levelIndex);

            if (playButtonLabel != null) playButtonLabel.text = $"Level {levelIndex + 1}";
            if (hintLabel != null) hintLabel.text = resumed ? "TAP TO CONTINUE" : "TAP TO START";
            if (resumeLabel != null) resumeLabel.text = resumed ? "Continue where you left off" : string.Empty;
            if (playButton != null) playButton.onClick.AddListener(Play);

            _openedAt = Time.unscaledTime;
        }

        private void Update()
        {
            float t = Time.unscaledTime;

            if (hintLabel != null)
            {
                var c = hintLabel.color;
                c.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(t * 2.5f));
                hintLabel.color = c;
            }

            if (playButton != null)
            {
                float scale = 1f + pulseAmount * Mathf.Sin(t * 3f);
                playButton.transform.localScale = new Vector3(scale, scale, 1f);
            }

            // Tap anywhere starts too (the button is a clear call to action, not the only way in).
            if (UnityEngine.Input.GetMouseButtonDown(0) && t - _openedAt > inputDelay) Play();
        }

        private void Play()
        {
            if (_loading || Time.unscaledTime - _openedAt <= inputDelay) return;
            _loading = true;
            SceneManager.LoadScene(LevelEditorBridge.GameScene);
        }
    }
}

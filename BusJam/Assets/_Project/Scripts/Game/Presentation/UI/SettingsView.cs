using System;
using BusJam.Game.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BusJam.Game.Presentation.UI
{
    /// <summary>
    /// Settings panel: Restart, Back to start screen and Sound on/off. The panel and its buttons are built
    /// in the scene; this only wires the buttons and reports what the player chose. The game flow decides
    /// what Restart / Home mean, so this view knows nothing about levels or states.
    /// </summary>
    public sealed class SettingsView : UIScreenView
    {
        [Tooltip("The gear button that opens the panel. Keep it outside the panel (e.g. in the HUD).")]
        [SerializeField] private Button openButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button homeButton;
        [SerializeField] private Button soundButton;

        [Header("Sound button look (optional)")]
        [SerializeField] private TMP_Text soundLabel;
        [SerializeField] private Image soundIcon;
        [SerializeField] private Sprite soundOnSprite;
        [SerializeField] private Sprite soundOffSprite;

        public event Action Opened;
        public event Action Closed;
        public event Action RestartRequested;
        public event Action HomeRequested;

        private bool _wired;

        /// <summary>Hooks up the buttons. Called once by the bootstrapper (works while the panel is hidden).</summary>
        public void Init()
        {
            if (_wired) return;
            _wired = true;
            if (openButton != null) openButton.onClick.AddListener(Open);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (restartButton != null) restartButton.onClick.AddListener(() => { Hide(); RestartRequested?.Invoke(); });
            if (homeButton != null) homeButton.onClick.AddListener(() => { Hide(); HomeRequested?.Invoke(); });
            if (soundButton != null) soundButton.onClick.AddListener(ToggleSound);
            RefreshSound();
        }

        public void Open()
        {
            RefreshSound();
            Show();
            Opened?.Invoke();
        }

        public void Close()
        {
            Hide();
            Closed?.Invoke();
        }

        /// <summary>Shows or hides the gear button (only useful while a level is on screen).</summary>
        public void SetOpenButtonVisible(bool visible)
        {
            if (openButton != null) openButton.gameObject.SetActive(visible);
        }

        private void ToggleSound()
        {
            SoundSettings.SetMuted(!SoundSettings.Muted);
            RefreshSound();
        }

        private void RefreshSound()
        {
            bool on = !SoundSettings.Muted;
            SetText(soundLabel, on ? "SOUND: ON" : "SOUND: OFF");
            if (soundIcon != null)
            {
                var sprite = on ? soundOnSprite : soundOffSprite;
                if (sprite != null) soundIcon.sprite = sprite;
            }
        }
    }
}

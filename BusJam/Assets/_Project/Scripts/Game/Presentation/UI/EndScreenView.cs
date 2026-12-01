using System;
using System.Collections;
using BusJam.Core.Logic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BusJam.Game.Presentation.UI
{
    /// <summary>
    /// Level complete / failed screen. Each result has its own layout built in the prefab
    /// (background art, title, subtitle, buttons); this shows the right one, fills in the text,
    /// pops the panel in and reports which button was pressed. What the buttons do is up to the game flow.
    /// </summary>
    public sealed class EndScreenView : UIScreenView
    {
        [Serializable]
        private sealed class ResultLayout
        {
            [Tooltip("Root of this result's layout (background + panel). Only one is shown at a time.")]
            public GameObject root;
            [Tooltip("Optional. Pops in when the screen opens.")]
            public RectTransform panel;
            public TMP_Text title;
            public TMP_Text subtitle;
            [Tooltip("Win: Next Level. Fail: Restart.")]
            public Button primaryButton;
            [Tooltip("Back to the start screen.")]
            public Button homeButton;
        }

        [SerializeField] private ResultLayout win;
        [SerializeField] private ResultLayout fail;

        [Header("Pop-in")]
        [SerializeField] private float popDuration = 0.45f;
        [Tooltip("Bounce strength. 1.7 = grows ~10% past full size, 3 = ~25%.")]
        [SerializeField] private float popBounce = 2.2f;

        /// <summary>Win screen: Next Level.</summary>
        public event Action NextLevelPressed;
        /// <summary>Fail screen: Restart.</summary>
        public event Action RestartPressed;
        /// <summary>Either screen: back to the start screen.</summary>
        public event Action HomePressed;

        private bool _wired;
        private Coroutine _pop;

        /// <summary>Hooks up the buttons. Called once by the bootstrapper.</summary>
        public void Init()
        {
            if (_wired) return;
            _wired = true;
            Wire(win?.primaryButton, () => NextLevelPressed?.Invoke());
            Wire(fail?.primaryButton, () => RestartPressed?.Invoke());
            Wire(win?.homeButton, () => HomePressed?.Invoke());
            Wire(fail?.homeButton, () => HomePressed?.Invoke());
        }

        public void ShowWin(int levelNumber, bool testRun)
        {
            Open(win, fail);
            SetText(win?.title, "LEVEL COMPLETE!");
            SetText(win?.subtitle, $"Level {levelNumber} cleared");
            SetButtonText(win?.primaryButton, testRun ? "BACK TO EDITOR" : "NEXT LEVEL");
        }

        public void ShowFail(FailReason reason, int levelNumber)
        {
            Open(fail, win);
            SetText(fail?.title, reason == FailReason.TimeUp ? "TIME'S UP!" : "NO SPACE LEFT!");
            SetText(fail?.subtitle, reason == FailReason.TimeUp
                ? $"Level {levelNumber}: the clock ran out"
                : $"Level {levelNumber}: the waiting area is full");
        }

        private void Open(ResultLayout show, ResultLayout hide)
        {
            if (hide?.root != null) hide.root.SetActive(false);
            if (show?.root != null) show.root.SetActive(true);
            Show();
            if (show?.panel != null)
            {
                if (_pop != null) StopCoroutine(_pop);
                _pop = StartCoroutine(Pop(show.panel));
            }
        }

        private IEnumerator Pop(RectTransform target)
        {
            for (float t = 0f; t < popDuration; t += Time.unscaledDeltaTime)
            {
                float s = EaseOutBack(t / popDuration);
                target.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            target.localScale = Vector3.one;
            _pop = null;
        }

        private float EaseOutBack(float x)
        {
            float c1 = popBounce, c3 = c1 + 1f, u = x - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private static void Wire(Button button, Action action)
        {
            if (button != null) button.onClick.AddListener(() => action());
        }

        private static void SetButtonText(Button button, string text)
        {
            if (button == null) return;
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = text;
        }

        private void OnDisable() => _pop = null;
    }
}

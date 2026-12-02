using BusJam.Core.Events;
using BusJam.Game.Audio;
using BusJam.Game.Boosters;
using BusJam.Game.Config;
using BusJam.Game.LevelEditor;
using BusJam.Game.Persistence;
using BusJam.Game.Presentation.Animation;
using BusJam.Game.Presentation.InputHandling;
using BusJam.Game.Presentation.UI;
using BusJam.Game.Presentation.Views;
using BusJam.Game.States;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BusJam.Game.Bootstrap
{
    /// <summary>
    /// Composition root. Scene objects (layout anchors, camera, UI screens) are assigned in
    /// the Inspector; plain C# services are created here and wired through constructors.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameBootstrapper : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private GameConfig config;

        [Header("Scene")]
        [SerializeField] private SceneLayout sceneLayout;
        [SerializeField] private Transform boardRoot;
        [SerializeField] private CameraFitter cameraFitter;
        [SerializeField] private AnimationQueue animationQueue;
        [SerializeField] private InputHandler inputHandler;

        [Header("UI")]
        [SerializeField] private StartScreenView startScreen;
        [SerializeField] private HudView hud;
        [SerializeField] private EndScreenView endScreen;

        [Header("Optional")]
        [Tooltip("Settings panel (restart, back to start, sound). Leave empty if the scene has none.")]
        [SerializeField] private SettingsView settings;
        [Tooltip("Leave empty for no sound. It only listens to game events; nothing depends on it.")]
        [SerializeField] private AudioManager audioManager;
        [Tooltip("Leave empty for no booster bar.")]
        [SerializeField] private BoosterBarView boosterBar;

        private GameContext _context;
        private GameFlow _flow;

        private void Awake()
        {
            if (!ValidateReferences())
            {
                enabled = false;
                return;
            }

            Application.targetFrameRate = 60;

            SoundSettings.Apply();
            var events = new EventBus();
            if (audioManager != null) audioManager.Bind(events);
            var levels = new LevelRepository();
            levels.Load();
            var save = new SaveSystem();

            inputHandler.Init(cameraFitter.Camera);
            var board = new BoardView(boardRoot, events, animationQueue, config, sceneLayout, cameraFitter.Camera.transform);

            startScreen.Hide();
            hud.Hide();
            endScreen.Init();
            endScreen.Hide();
            if (settings != null)
            {
                settings.Init();
                settings.Hide();
            }

            _context = new GameContext(config, events, levels, save, sceneLayout, board, cameraFitter,
                animationQueue, inputHandler, startScreen, hud, endScreen)
            {
                TestLevelIndex = LevelEditorBridge.ConsumeTestLevel(),
                Settings = settings,
                Boosters = boosterBar
            };
            _flow = new GameFlow(_context);
        }

        private void Start() => _flow?.GoToStart();

        private void Update()
        {
            if (_flow == null) return;
            _flow.Tick(Time.deltaTime);

            if (_context.IsTestRun && UnityEngine.Input.GetKeyDown(KeyCode.Escape))
                SceneManager.LoadScene(LevelEditorBridge.EditorScene);
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) _context?.SaveProgress();
        }

        private void OnApplicationQuit() => _context?.SaveProgress();

        private bool ValidateReferences()
        {
            string missing = null;
            if (config == null) missing = "Config";
            else if (config.passengerPrefab == null || config.busPrefab == null || config.tilePrefab == null || config.obstaclePrefab == null)
                missing = "prefabs in the GameConfig asset";
            else if (sceneLayout == null) missing = "Scene Layout";
            else if (!sceneLayout.IsValid(out string layoutError)) missing = "Scene Layout anchors (" + layoutError + ")";
            else if (boardRoot == null) missing = "Board Root";
            else if (cameraFitter == null) missing = "Camera Fitter";
            else if (animationQueue == null) missing = "Animation Queue";
            else if (inputHandler == null) missing = "Input Handler";
            else if (startScreen == null) missing = "Start Screen (a panel with a StartScreenView component)";
            else if (hud == null || endScreen == null) missing = "UI screens";

            if (missing == null) return true;

            Debug.LogError($"[BusJam] GameBootstrapper is missing: {missing}. Run 'Bus Jam > Setup Project' to (re)create the scene.", this);
            return false;
        }
    }
}

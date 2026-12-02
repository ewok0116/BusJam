using BusJam.Core.Data;
using BusJam.Core.Events;
using BusJam.Core.Logic;
using BusJam.Game.Config;
using BusJam.Game.Persistence;
using BusJam.Game.Presentation.Animation;
using BusJam.Game.Presentation.InputHandling;
using BusJam.Game.Presentation.UI;
using BusJam.Game.Presentation.Views;
using UnityEngine;

namespace BusJam.Game.Bootstrap
{
    /// <summary>
    /// Everything the game states need, created once by the composition root and passed in
    /// explicitly (no singletons, no FindObjectOfType, no service locator).
    /// </summary>
    public sealed class GameContext
    {
        public GameConfig Config { get; }
        public EventBus Events { get; }
        public LevelRepository Levels { get; }
        public SaveSystem Save { get; }
        public SceneLayout SceneLayout { get; }
        public BoardView Board { get; }
        public CameraFitter CameraFitter { get; }
        public AnimationQueue Animations { get; }
        public InputHandler Input { get; }
        public StartScreenView StartScreen { get; }
        public HudView Hud { get; }
        public EndScreenView EndScreen { get; }

        /// <summary>Optional settings panel (null if the scene has none).</summary>
        public SettingsView Settings { get; set; }

        /// <summary>True while the settings panel is open: the timer and taps stop.</summary>
        public bool Paused { get; set; }

        /// <summary>Optional booster bar under the board (null if the scene has none).</summary>
        public Boosters.BoosterBarView Boosters { get; set; }

        public GameSession Session { get; private set; }
        public int LevelIndex { get; private set; }
        public int LevelNumber => LevelIndex + 1;
        public bool Resumed { get; private set; }

        /// <summary>Set when the level editor launched the game to test one level.</summary>
        public int? TestLevelIndex { get; set; }
        public bool IsTestRun => TestLevelIndex.HasValue;

        public GameContext(GameConfig config, EventBus events, LevelRepository levels, SaveSystem save,
            SceneLayout sceneLayout, BoardView board, CameraFitter cameraFitter, AnimationQueue animations,
            InputHandler input, StartScreenView startScreen, HudView hud, EndScreenView endScreen)
        {
            Config = config;
            Events = events;
            Levels = levels;
            Save = save;
            SceneLayout = sceneLayout;
            Board = board;
            CameraFitter = cameraFitter;
            Animations = animations;
            Input = input;
            StartScreen = startScreen;
            Hud = hud;
            EndScreen = endScreen;
        }

        /// <summary>Creates the session for the current level, restoring saved progress if any.</summary>
        public void PrepareLevel()
        {
            LevelIndex = TestLevelIndex ?? Save.Data.levelIndex;
            var level = LoadLevelData(LevelIndex);

            Session = CreateSession(level);
            Resumed = false;

            if (!IsTestRun && Save.HasProgressFor(LevelIndex))
            {
                Session.Replay(Save.GetMoves(), Save.Data.remainingTime);
                Resumed = Session.IsPlaying;

                if (!Resumed)
                {
                    // Saved data no longer fits this level (e.g. level was edited): start fresh.
                    Save.ClearProgress();
                    Session = CreateSession(level);
                }
            }

            Board.Build(Session);
            var framed = Board.ContentBounds;
            framed.Encapsulate(new Vector3(framed.center.x, 0f, framed.min.z - Config.cameraBottomReserve));
            framed.Encapsulate(new Vector3(framed.center.x, 0f, framed.max.z + Config.cameraTopReserve));
            CameraFitter.Fit(framed, Config.cameraPitch, Config.cameraFieldOfView,
                Config.cameraPadding, Config.cameraTopOffset);
        }

        public void SaveProgress()
        {
            if (IsTestRun || Session == null || !Session.IsPlaying) return;

            bool started = Session.History.Count > 0 || Session.Timer.Remaining < Session.Timer.Duration;
            if (!started) return;

            Save.SaveProgress(LevelIndex, Session.History.GetMoves(), Session.Timer.Remaining);
        }

        public void CompleteLevel()
        {
            if (!IsTestRun) Save.CompleteLevel(LevelIndex);
        }

        public void ClearProgress()
        {
            if (!IsTestRun) Save.ClearProgress();
        }

        // The waiting-area capacity comes from the scene: one slot anchor = one slot.
        private GameSession CreateSession(LevelData level) =>
            new GameSession(level.Clone(), Events, SceneLayout.WaitingSlots.Length);

        private LevelData LoadLevelData(int index)
        {
            if (Levels.Count == 0)
            {
                Debug.LogError("[BusJam] No levels available, using a placeholder level.");
                return new LevelData { width = 3, height = 1, rows = new[] { "RRR" }, buses = "R", timeLimit = 30f };
            }

            // After the last level the game loops, while the level number keeps counting up.
            return Levels.Get(index % Levels.Count);
        }
    }
}

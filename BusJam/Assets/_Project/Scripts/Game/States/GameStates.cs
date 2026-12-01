using BusJam.Core.Logic;
using BusJam.Core.StateMachine;
using BusJam.Game.Bootstrap;
using BusJam.Game.LevelEditor;
using BusJam.Game.Presentation.Views;
using BusJam.Game.Boosters;
using BusJam.Game.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BusJam.Game.States
{
    /// <summary>
    /// The game flow: Start (tap to start panel) -> Playing -> Win / Fail -> Start.
    /// Wraps the generic StateMachine and owns one instance of each state.
    /// </summary>
    public sealed class GameFlow
    {
        private readonly StateMachine _machine = new StateMachine();
        private readonly StartState _start;
        private readonly PlayingState _playing;
        private readonly WinState _win;
        private readonly FailState _fail;

        private readonly GameContext _context;

        public GameFlow(GameContext context)
        {
            _context = context;
            _start = new StartState(context, this);
            _playing = new PlayingState(context, this);
            _win = new WinState(context, this);
            _fail = new FailState(context, this);

            if (context.Settings != null)
            {
                context.Settings.Opened += () => context.Paused = true;
                context.Settings.Closed += () => context.Paused = false;
                context.Settings.RestartRequested += Restart;
                context.Settings.HomeRequested += BackToStartScreen;
            }
        }

        public IState Current => _machine.Current;

        public void GoToStart() => _machine.ChangeState(_start);

        /// <summary>Settings → Restart: the same level from scratch, straight into play (no start panel).</summary>
        public void Restart()
        {
            _context.Paused = false;
            _context.ClearProgress();
            EnterStart(showPanel: false);
        }

        /// <summary>Settings → Back to start screen: keeps the progress, shows the start panel ("tap to continue").</summary>
        public void BackToStartScreen()
        {
            _context.Paused = false;
            _context.SaveProgress();
            EnterStart(showPanel: true);
        }

        /// <summary>End screen → Next Level / Restart: straight into play, no start panel.</summary>
        public void PlayCurrentLevel() => EnterStart(showPanel: false);

        /// <summary>End screen → Home: the start panel for the current level.</summary>
        public void ShowStartScreen() => EnterStart(showPanel: true);

        private void EnterStart(bool showPanel)
        {
            _start.ShowPanel = showPanel;
            if (ReferenceEquals(_machine.Current, _start))
            {
                _start.Exit();
                _start.Enter();
            }
            else
            {
                _machine.ChangeState(_start);
            }
            _start.ShowPanel = true;
        }
        public void GoToPlaying() => _machine.ChangeState(_playing);
        public void GoToWin() => _machine.ChangeState(_win);
        public void GoToFail() => _machine.ChangeState(_fail);
        public void Tick(float deltaTime) => _machine.Tick(deltaTime);
    }

    public abstract class GameState : IState
    {
        private const float TapCooldown = 0.35f;

        protected readonly GameContext Context;
        protected readonly GameFlow Flow;
        private float _enteredAt;

        protected GameState(GameContext context, GameFlow flow)
        {
            Context = context;
            Flow = flow;
        }

        /// <summary>Ignores the tap that caused the previous transition.</summary>
        protected bool AcceptsTap => Time.unscaledTime - _enteredAt > TapCooldown;

        public virtual void Enter() => _enteredAt = Time.unscaledTime;

        public virtual void Exit() { }
        public virtual void Tick(float deltaTime) { }
    }

    /// <summary>
    /// Builds the level (restoring saved progress), shows it with "TAP TO START" and waits.
    /// The timer only starts once the player taps.
    /// </summary>
    public sealed class StartState : GameState
    {
        private bool _tapped;

        /// <summary>False when restarting from the settings: the level starts without the "tap to start" panel.</summary>
        public bool ShowPanel { get; set; } = true;

        public StartState(GameContext context, GameFlow flow) : base(context, flow) { }

        public override void Enter()
        {
            base.Enter();
            Context.EndScreen.Hide();
            Context.PrepareLevel();

            Context.Hud.SetLevel(Context.LevelNumber);
            Context.Hud.SetTime(Context.Session.Timer.Remaining);
            Context.Hud.Show();
            Context.Settings?.SetOpenButtonVisible(true);

            _tapped = !ShowPanel;
            if (ShowPanel) Context.StartScreen.Show(Context.LevelNumber, Context.Resumed);
            Context.Input.Tapped += OnTap;
        }

        public override void Exit()
        {
            Context.Input.Tapped -= OnTap;
            Context.StartScreen.Hide();
        }

        // Switch on the next Tick so the starting tap is not also read as a passenger tap.
        public override void Tick(float deltaTime)
        {
            if (_tapped) Flow.GoToPlaying();
        }

        private void OnTap()
        {
            if (AcceptsTap && !Context.Paused) _tapped = true;
        }
    }

    /// <summary>Runs the timer, forwards taps to the session and waits for the result.</summary>
    public sealed class PlayingState : GameState
    {
        private const float AutosaveInterval = 3f;
        private float _autosaveTimer;
        private bool _clockStarted;

        public PlayingState(GameContext context, GameFlow flow) : base(context, flow) { }

        public override void Enter()
        {
            base.Enter();
            var session = Context.Session;

            Context.Hud.SetLevel(Context.LevelNumber);
            Context.Hud.SetTime(session.Timer.Remaining);
            Context.Hud.Show();

            Context.Events.Subscribe<TimerTicked>(OnTimerTicked);
            Context.Input.PassengerTapped += OnPassengerTapped;
            Context.Input.GameplayEnabled = true;

            // Boosters work only during play and only when no animation is running.
            Context.Events.Subscribe<BoosterUsed>(OnBoosterUsed);
            Context.Boosters?.Bind(new BoosterContext(session, Context.Events,
                () => session.IsPlaying && !Context.Paused && Context.Animations.IsIdle));

            _autosaveTimer = AutosaveInterval;
            // The clock starts with the first move (see OnPassengerTapped), not when the level appears.
            _clockStarted = false;
        }

        public override void Exit()
        {
            Context.Paused = false;
            Context.Settings?.Hide();
            Context.Session.Timer.Stop();
            Context.Input.GameplayEnabled = false;
            Context.Input.PassengerTapped -= OnPassengerTapped;
            Context.Events.Unsubscribe<TimerTicked>(OnTimerTicked);
            Context.Events.Unsubscribe<BoosterUsed>(OnBoosterUsed);
            Context.Boosters?.Unbind();
            Context.Hud.Hide();
        }

        public override void Tick(float deltaTime)
        {
            var session = Context.Session;

            // Settings open: no clock, no taps.
            Context.Input.GameplayEnabled = session.IsPlaying && !Context.Paused;
            if (Context.Paused) return;

            session.Tick(deltaTime);

            if (session.IsPlaying)
            {
                _autosaveTimer -= deltaTime;
                if (_autosaveTimer <= 0f)
                {
                    _autosaveTimer = AutosaveInterval;
                    Context.SaveProgress();
                }
                return;
            }

            // Result is decided; let the queued animations finish before showing the end screen.
            Context.Input.GameplayEnabled = false;
            if (!Context.Animations.IsIdle) return;

            if (session.Result == SessionResult.Won) Flow.GoToWin();
            else Flow.GoToFail();
        }

        private void OnPassengerTapped(PassengerView view)
        {
            if (Context.Paused) return;
            // Every waiting slot is visibly taken (some passengers are still waiting for their bus):
            // only a passenger that can board the bus at the stop may go.
            if (!Context.Board.CanTakeTap(view))
            {
                Context.Board.PlayInvalidTap(view);
                return;
            }
            if (Context.Session.TryMove(view.Cell))
            {
                if (!_clockStarted && Context.Session.IsPlaying)
                {
                    _clockStarted = true;
                    Context.Session.Timer.Start();
                }
                Context.SaveProgress();
            }
            else Context.Board.PlayInvalidTap(view);
        }

        private void OnTimerTicked(TimerTicked e) => Context.Hud.SetTime(e.Remaining);

        private void OnBoosterUsed(BoosterUsed e) => Context.SaveProgress();
    }

    public sealed class WinState : GameState
    {
        public WinState(GameContext context, GameFlow flow) : base(context, flow) { }

        public override void Enter()
        {
            base.Enter();
            Context.CompleteLevel();
            Context.Settings?.SetOpenButtonVisible(false);
            Context.EndScreen.ShowWin(Context.LevelNumber, Context.IsTestRun);
            Context.Events.Publish(new LevelResultShown(true));
            Context.EndScreen.NextLevelPressed += OnNext;
            Context.EndScreen.HomePressed += OnHome;
        }

        public override void Exit()
        {
            Context.EndScreen.NextLevelPressed -= OnNext;
            Context.EndScreen.HomePressed -= OnHome;
            Context.EndScreen.Hide();
        }

        // The level index has already moved on (CompleteLevel), so both open the next level.
        private void OnNext()
        {
            if (Context.IsTestRun) SceneManager.LoadScene(LevelEditorBridge.EditorScene);
            else Flow.PlayCurrentLevel();
        }

        private void OnHome()
        {
            if (Context.IsTestRun) SceneManager.LoadScene(LevelEditorBridge.EditorScene);
            else Flow.ShowStartScreen();
        }
    }

    public sealed class FailState : GameState
    {
        public FailState(GameContext context, GameFlow flow) : base(context, flow) { }

        public override void Enter()
        {
            base.Enter();
            Context.ClearProgress();
            Context.Settings?.SetOpenButtonVisible(false);
            Context.EndScreen.ShowFail(Context.Session.FailReason, Context.LevelNumber);
            Context.Events.Publish(new LevelResultShown(false));
            Context.EndScreen.RestartPressed += OnRestart;
            Context.EndScreen.HomePressed += OnHome;
        }

        public override void Exit()
        {
            Context.EndScreen.RestartPressed -= OnRestart;
            Context.EndScreen.HomePressed -= OnHome;
            Context.EndScreen.Hide();
        }

        // Progress was cleared on entering, so both start the same level from scratch.
        private void OnRestart() => Flow.PlayCurrentLevel();
        private void OnHome() => Flow.ShowStartScreen();
    }
}

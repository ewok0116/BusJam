using BusJam.Core.Logic;
using BusJam.Core.StateMachine;
using BusJam.Game.Bootstrap;
using BusJam.Game.LevelEditor;
using BusJam.Game.Presentation.Views;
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

        public GameFlow(GameContext context)
        {
            _start = new StartState(context, this);
            _playing = new PlayingState(context, this);
            _win = new WinState(context, this);
            _fail = new FailState(context, this);
        }

        public IState Current => _machine.Current;

        public void GoToStart() => _machine.ChangeState(_start);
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

        public StartState(GameContext context, GameFlow flow) : base(context, flow) { }

        public override void Enter()
        {
            base.Enter();
            Context.EndScreen.Hide();
            Context.PrepareLevel();

            Context.Hud.SetLevel(Context.LevelNumber);
            Context.Hud.SetTime(Context.Session.Timer.Remaining);
            Context.Hud.Show();
            Context.Hud.ShowTapToStart(Context.Resumed);

            _tapped = false;
            Context.Input.Tapped += OnTap;
        }

        public override void Exit()
        {
            Context.Input.Tapped -= OnTap;
            Context.Hud.HideTapToStart();
        }

        // Switch on the next Tick so the starting tap is not also read as a passenger tap.
        public override void Tick(float deltaTime)
        {
            if (_tapped) Flow.GoToPlaying();
        }

        private void OnTap()
        {
            if (AcceptsTap) _tapped = true;
        }
    }

    /// <summary>Runs the timer, forwards taps to the session and waits for the result.</summary>
    public sealed class PlayingState : GameState
    {
        private const float AutosaveInterval = 3f;
        private float _autosaveTimer;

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

            _autosaveTimer = AutosaveInterval;
            session.Timer.Start();
        }

        public override void Exit()
        {
            Context.Session.Timer.Stop();
            Context.Input.GameplayEnabled = false;
            Context.Input.PassengerTapped -= OnPassengerTapped;
            Context.Events.Unsubscribe<TimerTicked>(OnTimerTicked);
            Context.Hud.Hide();
        }

        public override void Tick(float deltaTime)
        {
            var session = Context.Session;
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
            if (Context.Session.TryMove(view.Cell)) Context.SaveProgress();
            else Context.Board.PlayInvalidTap(view);
        }

        private void OnTimerTicked(TimerTicked e) => Context.Hud.SetTime(e.Remaining);
    }

    public sealed class WinState : GameState
    {
        public WinState(GameContext context, GameFlow flow) : base(context, flow) { }

        public override void Enter()
        {
            base.Enter();
            Context.CompleteLevel();
            Context.EndScreen.ShowWin(Context.LevelNumber, Context.IsTestRun);
            Context.Input.Tapped += OnTap;
        }

        public override void Exit()
        {
            Context.Input.Tapped -= OnTap;
            Context.EndScreen.Hide();
        }

        private void OnTap()
        {
            if (!AcceptsTap) return;

            if (Context.IsTestRun) SceneManager.LoadScene(LevelEditorBridge.EditorScene);
            else Flow.GoToStart(); // next level opens with "tap to start"
        }
    }

    public sealed class FailState : GameState
    {
        public FailState(GameContext context, GameFlow flow) : base(context, flow) { }

        public override void Enter()
        {
            base.Enter();
            Context.ClearProgress();
            Context.EndScreen.ShowFail(Context.Session.FailReason, Context.LevelNumber);
            Context.Input.Tapped += OnTap;
        }

        public override void Exit()
        {
            Context.Input.Tapped -= OnTap;
            Context.EndScreen.Hide();
        }

        private void OnTap()
        {
            if (!AcceptsTap) return;
            if (Context.IsTestRun) Flow.GoToStart(); // retry in place while testing from the editor
            else Flow.GoToStart(); // same level index -> retry
        }
    }
}
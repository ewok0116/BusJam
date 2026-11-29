namespace BusJam.Core.StateMachine
{
    /// <summary>A single state of a <see cref="StateMachine"/>.</summary>
    public interface IState
    {
        void Enter();
        void Exit();
        void Tick(float deltaTime);
    }

    /// <summary>
    /// State pattern: exactly one state is active at a time, so impossible
    /// combinations (e.g. "won" and "failed" in the same frame) cannot happen.
    /// </summary>
    public sealed class StateMachine
    {
        public IState Current { get; private set; }

        public void ChangeState(IState next)
        {
            if (next == null || ReferenceEquals(next, Current)) return;

            Current?.Exit();
            Current = next;
            Current.Enter();
        }

        public void Tick(float deltaTime) => Current?.Tick(deltaTime);
    }
}

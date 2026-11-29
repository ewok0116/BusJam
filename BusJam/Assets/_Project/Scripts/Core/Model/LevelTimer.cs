using System;

namespace BusJam.Core.Model
{
    /// <summary>
    /// Countdown used as the fail condition. Driven from the outside via <see cref="Tick"/>
    /// (Update Method pattern) so it stays deterministic and testable.
    /// </summary>
    public sealed class LevelTimer
    {
        public float Duration { get; }
        public float Remaining { get; private set; }
        public bool IsRunning { get; private set; }

        public event Action<float> Ticked;
        public event Action Expired;

        public LevelTimer(float duration)
        {
            Duration = Math.Max(1f, duration);
            Remaining = Duration;
        }

        public void Start() => IsRunning = Remaining > 0f;
        public void Stop() => IsRunning = false;

        public void SetRemaining(float remaining)
        {
            Remaining = Math.Max(0f, Math.Min(Duration, remaining));
        }

        public void Tick(float deltaTime)
        {
            if (!IsRunning) return;

            Remaining = Math.Max(0f, Remaining - deltaTime);
            Ticked?.Invoke(Remaining);

            if (Remaining <= 0f)
            {
                IsRunning = false;
                Expired?.Invoke();
            }
        }
    }
}

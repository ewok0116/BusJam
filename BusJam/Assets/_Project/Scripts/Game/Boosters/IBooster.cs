using System;
using BusJam.Core.Events;
using BusJam.Core.Logic;

namespace BusJam.Game.Boosters
{
    /// <summary>
    /// A special move the player can trigger from the booster bar (Strategy pattern).
    /// A booster only talks to the game through <see cref="BoosterContext"/>, so adding one
    /// means writing one class and registering it in <see cref="BoosterRegistry"/>; nothing else changes.
    /// </summary>
    public interface IBooster
    {
        /// <summary>Key used by the booster bar's buttons (e.g. "undo").</summary>
        string Id { get; }

        /// <summary>Can it be used right now? (The bar greys the button out otherwise.)</summary>
        bool CanUse(BoosterContext context);

        /// <summary>Does it. Returns false if nothing happened (no use is spent).</summary>
        bool Use(BoosterContext context);
    }

    /// <summary>What a booster may touch: the current level's session and whether the game is ready for input.</summary>
    public sealed class BoosterContext
    {
        private readonly Func<bool> _ready;

        public GameSession Session { get; }
        public EventBus Events { get; }

        /// <summary>False while animations are still playing or the game is paused.</summary>
        public bool IsReady => _ready == null || _ready();

        public BoosterContext(GameSession session, EventBus events, Func<bool> ready)
        {
            Session = session;
            Events = events;
            _ready = ready;
        }
    }

    /// <summary>Published when a booster was used (e.g. for a sound or analytics).</summary>
    public readonly struct BoosterUsed
    {
        public readonly string Id;
        public BoosterUsed(string id) => Id = id;
    }
}

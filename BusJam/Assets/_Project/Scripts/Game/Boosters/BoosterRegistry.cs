using System.Collections.Generic;

namespace BusJam.Game.Boosters
{
    /// <summary>Registry of boosters by id. Extension point: <see cref="Register"/> a new one.</summary>
    public static class BoosterRegistry
    {
        private static readonly Dictionary<string, IBooster> Registry = new Dictionary<string, IBooster>();

        static BoosterRegistry()
        {
            Register(new UndoBooster());
        }

        public static void Register(IBooster booster) => Registry[booster.Id] = booster;

        public static IBooster Resolve(string id) =>
            id != null && Registry.TryGetValue(id, out var booster) ? booster : null;
    }
}

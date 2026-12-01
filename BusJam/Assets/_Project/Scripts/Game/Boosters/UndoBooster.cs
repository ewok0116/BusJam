namespace BusJam.Game.Boosters
{
    /// <summary>Takes back the last move: the passenger walks from its waiting slot back to its cell.</summary>
    public sealed class UndoBooster : IBooster
    {
        public string Id => "undo";

        public bool CanUse(BoosterContext context) =>
            context.IsReady && context.Session != null && context.Session.CanUndo;

        public bool Use(BoosterContext context) => CanUse(context) && context.Session.TryUndo();
    }
}

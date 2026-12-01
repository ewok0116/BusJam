namespace BusJam.Game.LevelEditor
{
    /// <summary>Hands data between the Level Editor scene and the Game scene.</summary>
    public static class LevelEditorBridge
    {
        public const string GameScene = "Game";
        public const string EditorScene = "LevelEditor";

        private static int? _testLevelIndex;

        /// <summary>The level the editor had open, so returning from a test run reopens it.</summary>
        public static int LastEditedIndex { get; set; }

        public static void RequestTestRun(int levelIndex)
        {
            _testLevelIndex = levelIndex;
            LastEditedIndex = levelIndex;
        }

        /// <summary>Returns the requested test level once, then clears it.</summary>
        public static int? ConsumeTestLevel()
        {
            var value = _testLevelIndex;
            _testLevelIndex = null;
            return value;
        }
    }
}

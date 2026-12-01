using UnityEngine;

namespace BusJam.Game.Audio
{
    /// <summary>
    /// Global sound on/off, saved between sessions. Mutes through the AudioListener, so it works for every
    /// sound in the game without the settings screen and the AudioManager knowing about each other.
    /// </summary>
    public static class SoundSettings
    {
        private const string Key = "busjam.muted";

        public static bool Muted => PlayerPrefs.GetInt(Key, 0) == 1;

        public static void SetMuted(bool muted)
        {
            PlayerPrefs.SetInt(Key, muted ? 1 : 0);
            PlayerPrefs.Save();
            Apply();
        }

        /// <summary>Applies the saved setting (called once at startup).</summary>
        public static void Apply() => AudioListener.volume = Muted ? 0f : 1f;
    }
}

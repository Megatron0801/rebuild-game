using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>Device preferences. They are kept apart from the progress save on purpose.</summary>
    public static class GameSettings
    {
        public static bool Music { get => Get("music"); set => Set("music", value); }
        public static bool Effects { get => Get("effects"); set => Set("effects", value); }
        public static bool Haptics { get => Get("haptics"); set => Set("haptics", value); }

        public static void LoadLanguage()
        {
            if (PlayerPrefs.HasKey("turkish")) Texts.Turkish = PlayerPrefs.GetInt("turkish") == 1;
        }

        public static void SetLanguage(bool turkish)
        {
            Texts.Turkish = turkish;
            Set("turkish", turkish);
        }

        private static bool Get(string key) => PlayerPrefs.GetInt(key, 1) == 1;

        private static void Set(string key, bool value)
        {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}

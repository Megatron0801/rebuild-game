using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Rebuild.Game
{
    /// <summary>Device preferences. They are kept apart from the progress save on purpose.</summary>
    public static class GameSettings
    {
        private static readonly int Calm = Shader.PropertyToID("_Calm");
        private static readonly float[] TextScales = { 1f, 1.15f, 1.3f };

        /// <summary>Volumes in tenths, so that they are saved exactly.</summary>
        public static int Music { get => Get("music.level", 7); set => Set("music.level", value); }
        public static int Effects { get => Get("effects.level", 8); set => Set("effects.level", value); }
        public static bool Haptics { get => Get("haptics", 1) == 1; set => Set("haptics", value ? 1 : 0); }
        /// <summary>0 low, 1 medium, 2 high.</summary>
        public static int Graphics { get => Get("graphics", 2); set => Set("graphics", value); }
        public static int FrameRate { get => Get("frames", 60); set => Set("frames", value); }
        /// <summary>Tenths: 10 moves the city exactly as far as the finger.</summary>
        public static int CameraSpeed { get => Get("camera", 10); set => Set("camera", value); }
        public static int TextSize { get => Get("text", 0); set => Set("text", value); }
        public static bool LeftHand { get => Get("left", 0) == 1; set => Set("left", value ? 1 : 0); }
        public static bool ReducedMotion { get => Get("calm", 0) == 1; set => Set("calm", value ? 1 : 0); }

        public static float TextScale => TextScales[Mathf.Clamp(TextSize, 0, TextScales.Length - 1)];

        public static void SetLanguage(string code)
        {
            Texts.Language = code;
            PlayerPrefs.SetString("language", code);
            PlayerPrefs.Save();
        }

        public static void LoadLanguage()
        {
            if (PlayerPrefs.HasKey("language")) Texts.Language = PlayerPrefs.GetString("language");
        }

        /// <summary>Applies everything that concerns the picture to the loaded scene.</summary>
        public static void ApplyPicture()
        {
            Application.targetFrameRate = FrameRate;
            Shader.SetGlobalFloat(Calm, ReducedMotion ? 1f : 0f);
            foreach (Camera camera in Camera.allCameras)
            {
                camera.allowMSAA = Graphics > 0;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = Graphics > 0;
            }
            foreach (Light light in Object.FindObjectsByType<Light>())
                if (light.type == LightType.Directional) light.shadows = Graphics == 2 ? LightShadows.Soft : LightShadows.Hard;
#if UNITY_ANDROID && !UNITY_EDITOR
            float scale = Graphics == 0 ? 0.7f : Graphics == 1 ? 0.85f : 1f;
            Screen.SetResolution(Mathf.RoundToInt(Display.main.systemWidth * scale), Mathf.RoundToInt(Display.main.systemHeight * scale), true);
#endif
        }

        private static int Get(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);

        private static void Set(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
        }
    }
}

using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>Short taps through Android's own haptic feedback, which needs no permission.</summary>
    public static class Haptics
    {
        public static void Light() => Play(3); // HapticFeedbackConstants.KEYBOARD_TAP
        public static void Strong() => Play(0); // HapticFeedbackConstants.LONG_PRESS

        private static void Play(int constant)
        {
            if (!GameSettings.Haptics) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            {
                AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    using (AndroidJavaObject window = activity.Call<AndroidJavaObject>("getWindow"))
                    using (AndroidJavaObject view = window.Call<AndroidJavaObject>("getDecorView"))
                        view.Call<bool>("performHapticFeedback", constant);
                    activity.Dispose();
                }));
            }
#endif
        }
    }
}

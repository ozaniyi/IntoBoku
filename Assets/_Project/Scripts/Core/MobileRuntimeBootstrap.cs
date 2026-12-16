using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Applies mobile-friendly runtime defaults automatically before the first scene loads.
    /// </summary>
    public static class MobileRuntimeBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitializeMobileDefaults()
        {
            Input.multiTouchEnabled = false;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.Portrait;
        }
    }
}

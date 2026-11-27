using UnityEngine;

namespace Diagnoz
{
    // RC3. Запуск собранной игры в полноэкранном окне (borderless) на родном разрешении монитора.
    // Unity запоминает режим окна прошлых запусков, поэтому режим задаётся и в коде, а не только в Player Settings.
    // В редакторе (Play Mode) ничего не меняется. Выбор режима в настройках появится на уровне B.
    public static class ScreenDefaults
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Apply()
        {
#if !UNITY_EDITOR
            Resolution native = Screen.currentResolution;
            Screen.SetResolution(native.width, native.height, FullScreenMode.FullScreenWindow);
#endif
        }
    }
}

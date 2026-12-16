using UnityEngine;
using UnityEngine.InputSystem;

internal sealed class PcPlayerWindow : MonoBehaviour
{
    internal const int Width = 1280;
    internal const int Height = 720;

    internal static bool EscapeClosesGame => Application.platform == RuntimePlatform.WindowsPlayer;
    internal static bool BackPressed => !EscapeClosesGame && Keyboard.current?.escapeKey.wasPressedThisFrame == true;
    internal static string PauseKeyLabel => EscapeClosesGame ? "P" : "Esc";
    internal static bool PausePressed(Keyboard keys) => (EscapeClosesGame ? keys.pKey : keys.escapeKey).wasPressedThisFrame;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        if (!EscapeClosesGame || Application.isBatchMode) return;

        // Unity may remember the fullscreen mode of a previously installed build.
        Screen.SetResolution(Width, Height, FullScreenMode.Windowed);

        var playerWindow = new GameObject(nameof(PcPlayerWindow));
        DontDestroyOnLoad(playerWindow);
        playerWindow.AddComponent<PcPlayerWindow>();
    }

    private void Update()
    {
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            Application.Quit();
    }
}

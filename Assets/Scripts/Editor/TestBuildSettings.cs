using UnityEditor;
using UnityEngine;

// Player Settings for testing multiplayer with a Mac build next to the editor.
// Run once from: Tools > Wenthill > Use Multiplayer Test Build Settings
public static class TestBuildSettings
{
    [MenuItem("Tools/Wenthill/Use Multiplayer Test Build Settings")]
    public static void Apply()
    {
        // Keep running when another window has focus, or the connection drops.
        PlayerSettings.runInBackground = true;

        // A window instead of fullscreen, small enough to sit next to the editor.
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;

        AssetDatabase.SaveAssets();
        Debug.Log("Test build settings applied: Run In Background on, Windowed, 1280x720.");
    }
}

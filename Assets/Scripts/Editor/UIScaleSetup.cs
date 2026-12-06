using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class UIScaleSetup
{
    // Makes every Canvas Scaler in the open scene scale with the window, using
    // 1920x1080 as the size the UI was laid out at. The UI then looks the same at
    // any window or screen size instead of staying a fixed number of pixels.
    [MenuItem("Tools/Wenthill/Scale UI With Screen Size")]
    public static void Apply()
    {
        int changed = 0;
        foreach (CanvasScaler scaler in Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (EditorUtility.IsPersistent(scaler))
            {
                continue;
            }

            Undo.RecordObject(scaler, "Scale UI With Screen Size");
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            EditorUtility.SetDirty(scaler);
            changed++;
            Debug.Log($"UI scale: '{scaler.name}' now scales with screen size (1920x1080).");
        }

        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"UI scale: updated {changed} canvas(es) and saved the scene.");
    }
}

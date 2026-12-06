using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// One-time scene setup for multiplayer Stage 0. Run it from the menu:
//   Tools > Wenthill > Multiplayer Stage 0 Setup
// It is safe to run again: anything already done is skipped.
//
// What it does:
//   1. Moves the HUD canvas (the "PlayerHealth" canvas with the hearts, vignette,
//      game over grey-out, restart button and level banner) out of the Player, so
//      every spawned player doesn't get its own copy of the whole HUD.
//   2. Adds a PlayerHud to GameManager and fills it in from the Player's current
//      Inspector links (hearts, vignette, camera, shop).
//   3. Turns the Player into a prefab at Assets/Prefabs/Player/Player.prefab.
//   4. Saves the scene.
public static class MultiplayerStage0Setup
{
    private const string PrefabFolder = "Assets/Prefabs/Player";
    private const string PrefabPath = PrefabFolder + "/Player.prefab";

    [MenuItem("Tools/Wenthill/Multiplayer Stage 0 Setup")]
    public static void Run()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Stage 0 Setup", "Stop Play Mode first.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        PlayerHealth playerHealth = Object.FindAnyObjectByType<PlayerHealth>();
        GameObject gameManager = GameObject.Find("GameManager");

        if (playerHealth == null || gameManager == null)
        {
            EditorUtility.DisplayDialog("Stage 0 Setup",
                "Couldn't find the Player (with PlayerHealth) or GameManager. Open SampleScene and try again.", "OK");
            return;
        }

        GameObject player = playerHealth.gameObject;

        // 2 (done first, while the Player's Inspector links are still there).
        PlayerHud hud = gameManager.GetComponent<PlayerHud>();
        if (hud == null)
        {
            hud = Undo.AddComponent<PlayerHud>(gameManager);
            hud.hearts = playerHealth.hearts;
            hud.lowHealthVignette = GetPrivateField<UnityEngine.UI.Image>(playerHealth, "lowHealthVignette");
            hud.cameraFollow = GetPrivateField<CameraFollow>(playerHealth, "cameraFollow");
            if (hud.cameraFollow == null)
            {
                hud.cameraFollow = Object.FindAnyObjectByType<CameraFollow>();
            }

            PlayerAttackManager attackManager = player.GetComponent<PlayerAttackManager>();
            if (attackManager != null)
            {
                hud.shop = attackManager.shop;
            }
            EditorUtility.SetDirty(hud);
            Debug.Log("Stage 0: added PlayerHud to GameManager.");
        }

        // 1. Move any Canvas under the Player up to the top of the scene.
        //    (Overlay canvases ignore their parent's position, so nothing moves on screen.)
        if (!PrefabUtility.IsPartOfPrefabInstance(player))
        {
            foreach (Canvas canvas in player.GetComponentsInChildren<Canvas>(true))
            {
                if (canvas.transform.parent == null || !canvas.isRootCanvas)
                {
                    continue;
                }
                Undo.SetTransformParent(canvas.transform, null, "Move HUD out of Player");
                canvas.transform.SetSiblingIndex(player.transform.GetSiblingIndex() + 1);
                Debug.Log($"Stage 0: moved canvas '{canvas.name}' out of the Player.");
            }
        }

        // 3. Make the Player a prefab.
        if (!PrefabUtility.IsPartOfPrefabInstance(player))
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder))
            {
                Directory.CreateDirectory(PrefabFolder);
                AssetDatabase.Refresh();
            }

            PrefabUtility.SaveAsPrefabAssetAndConnect(player, PrefabPath, InteractionMode.UserAction);
            Debug.Log($"Stage 0: saved the Player as {PrefabPath}.");
        }

        // 4. Save.
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Stage 0 setup finished. Press Play to test.");
    }

    private static T GetPrivateField<T>(Object target, string fieldName) where T : Object
    {
        SerializedProperty property = new SerializedObject(target).FindProperty(fieldName);
        return property != null ? property.objectReferenceValue as T : null;
    }
}

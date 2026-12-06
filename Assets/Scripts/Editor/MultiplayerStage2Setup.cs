using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// One-time setup for multiplayer Stage 2. Run it from the menu:
//   Tools > Wenthill > Multiplayer Stage 2 Setup
// It is safe to run again: anything already done is skipped.
//
// What it does:
//   1. Wasp and Ghost prefabs: adds NetworkObject, NetworkTransform (host
//      authority), NetworkRigidbody2D and EnemyNetwork. Netcode adds them to
//      DefaultNetworkPrefabs on its own once they have a NetworkObject.
//   2. GameManager: adds NetworkObject and LevelNetwork, so the host can show the
//      level banner on every screen.
//   3. Removes enemies placed by hand in the scene (the test Wasp). Waves spawn
//      all enemies now.
//   4. Saves the prefabs and the scene.
public static class MultiplayerStage2Setup
{
    private static readonly string[] EnemyPrefabPaths =
    {
        "Assets/Prefabs/Enemies/Wasp.prefab",
        "Assets/Prefabs/Enemies/Ghost.prefab",
    };

    [MenuItem("Tools/Wenthill/Multiplayer Stage 2 Setup")]
    public static void Run()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Stage 2 Setup", "Stop Play Mode first.", "OK");
            return;
        }

        foreach (string path in EnemyPrefabPaths)
        {
            SetUpEnemyPrefab(path);
        }

        GameObject gameManager = GameObject.Find("GameManager");
        if (gameManager == null)
        {
            EditorUtility.DisplayDialog("Stage 2 Setup", "Couldn't find GameManager. Open SampleScene and try again.", "OK");
            return;
        }

        if (gameManager.GetComponent<NetworkObject>() == null)
        {
            Undo.AddComponent<NetworkObject>(gameManager);
            Debug.Log("Stage 2: added NetworkObject to GameManager.");
        }
        if (gameManager.GetComponent<LevelNetwork>() == null)
        {
            Undo.AddComponent<LevelNetwork>(gameManager);
            Debug.Log("Stage 2: added LevelNetwork to GameManager.");
        }

        RemoveSceneEnemies();

        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Stage 2 setup finished. Host, Join, then press Start Game on the host.");
    }

    private static void RemoveSceneEnemies()
    {
        foreach (EnemyHealth enemy in Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (EditorUtility.IsPersistent(enemy))
            {
                continue;
            }

            GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(enemy.gameObject);
            if (root == null)
            {
                root = enemy.gameObject;
            }

            Debug.Log($"Stage 2: removed test enemy '{root.name}' from the scene.");
            Undo.DestroyObjectImmediate(root);
        }
    }

    private static void SetUpEnemyPrefab(string path)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            Debug.LogWarning($"Stage 2: couldn't find {path}, skipped.");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            if (root.GetComponent<NetworkObject>() == null) root.AddComponent<NetworkObject>();
            // NetworkTransform defaults to host (server) authority, which is what enemies need.
            if (root.GetComponent<NetworkTransform>() == null) root.AddComponent<NetworkTransform>();
            if (root.GetComponent<NetworkRigidbody2D>() == null) root.AddComponent<NetworkRigidbody2D>();
            if (root.GetComponent<EnemyNetwork>() == null) root.AddComponent<EnemyNetwork>();

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log($"Stage 2: networked {path}.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}

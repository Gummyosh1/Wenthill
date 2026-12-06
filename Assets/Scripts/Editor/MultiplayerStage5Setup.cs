using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// One-time setup for multiplayer Stage 5. Run it from the menu with SampleScene open:
//   Tools > Wenthill > Multiplayer Stage 5 Setup
// It is safe to run again.
//
//   1. PlayerTower prefab: adds a NetworkObject, so the host can build towers that
//      appear on every screen. (Towers never move, so no NetworkTransform.)
//   2. GameManager: adds TowerNetwork, which places towers for any player.
//   3. Saves the prefab and the scene.
public static class MultiplayerStage5Setup
{
    private const string TowerPrefabPath = "Assets/Prefabs/Towers/PlayerTower.prefab";

    [MenuItem("Tools/Wenthill/Multiplayer Stage 5 Setup")]
    public static void Run()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Stage 5 Setup", "Stop Play Mode first.", "OK");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(TowerPrefabPath) == null)
        {
            EditorUtility.DisplayDialog("Stage 5 Setup", $"Couldn't find {TowerPrefabPath}.", "OK");
            return;
        }

        GameObject gameManager = GameObject.Find("GameManager");
        if (gameManager == null)
        {
            EditorUtility.DisplayDialog("Stage 5 Setup", "Couldn't find GameManager. Open SampleScene and try again.", "OK");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(TowerPrefabPath);
        try
        {
            if (root.GetComponent<NetworkObject>() == null) root.AddComponent<NetworkObject>();
            PrefabUtility.SaveAsPrefabAsset(root, TowerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        if (gameManager.GetComponent<TowerNetwork>() == null)
        {
            Undo.AddComponent<TowerNetwork>(gameManager);
        }

        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Stage 5 setup finished: built towers are networked.");
    }
}

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PlayerSpawnPointsSetup
{
    private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
    private const int PointCount = 4;
    private const float Spacing = 1.5f;

    // Makes a PlayerSpawnPoints object with 4 points, starting where Player 1
    // spawns now and going left 1.5 units at a time. Move them wherever you like.
    [MenuItem("Tools/Wenthill/Create Player Spawn Points")]
    public static void Create()
    {
        if (Object.FindAnyObjectByType<PlayerSpawnPoints>() != null)
        {
            EditorUtility.DisplayDialog("Player Spawn Points",
                "The scene already has PlayerSpawnPoints. Move its children to change the spawns.", "OK");
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        Vector3 start = prefab != null ? prefab.transform.position : Vector3.zero;

        GameObject root = new GameObject("PlayerSpawnPoints");
        Undo.RegisterCreatedObjectUndo(root, "Create Player Spawn Points");
        root.AddComponent<PlayerSpawnPoints>();

        for (int i = 0; i < PointCount; i++)
        {
            GameObject point = new GameObject($"Spawn {i + 1}");
            point.transform.SetParent(root.transform, false);
            point.transform.position = start + Vector3.left * Spacing * i;
        }

        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Debug.Log("Created PlayerSpawnPoints with 4 points. Drag Spawn 1-4 to where players should appear.");
    }
}

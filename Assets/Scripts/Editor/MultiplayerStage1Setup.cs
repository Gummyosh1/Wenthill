using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// One-time setup for multiplayer Stage 1. Run it from the menu:
//   Tools > Wenthill > Multiplayer Stage 1 Setup
// It is safe to run again: anything already done is skipped.
//
// What it does:
//   1. Player prefab: adds NetworkObject, NetworkTransform (Owner authority),
//      NetworkRigidbody2D and PlayerNetwork. Clears its old scene links (the HUD
//      hands those over at runtime now).
//   2. Scene: adds a NetworkManager (Unity Transport, Player prefab as the player
//      prefab) with the temporary Host / Join buttons.
//   3. Scene: removes the Player from SampleScene. The NetworkManager spawns a
//      player for each person who joins, so a player left in the scene would be
//      an extra, un-networked one.
//   4. Saves the prefab and the scene.
public static class MultiplayerStage1Setup
{
    private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";

    [MenuItem("Tools/Wenthill/Multiplayer Stage 1 Setup")]
    public static void Run()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Stage 1 Setup", "Stop Play Mode first.", "OK");
            return;
        }

        GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (prefabAsset == null)
        {
            EditorUtility.DisplayDialog("Stage 1 Setup",
                $"Couldn't find {PlayerPrefabPath}. Run the Stage 0 setup first.", "OK");
            return;
        }

        SetUpPlayerPrefab();
        prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);

        Scene scene = SceneManager.GetActiveScene();
        SetUpNetworkManager(prefabAsset);
        RemoveScenePlayers();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Stage 1 setup finished. Open Window > Multiplayer > Multiplayer Play Mode, turn on Player 2, then press Play.");
    }

    private static void SetUpPlayerPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            if (root.GetComponent<NetworkObject>() == null)
            {
                root.AddComponent<NetworkObject>();
                Debug.Log("Stage 1: added NetworkObject to the Player prefab.");
            }

            NetworkTransform networkTransform = root.GetComponent<NetworkTransform>();
            if (networkTransform == null)
            {
                networkTransform = root.AddComponent<NetworkTransform>();
                Debug.Log("Stage 1: added NetworkTransform to the Player prefab.");
            }

            // Owner authority: each player's own machine moves that player.
            SerializedObject serialized = new SerializedObject(networkTransform);
            SerializedProperty authority = serialized.FindProperty("AuthorityMode");
            int ownerIndex = authority != null ? System.Array.IndexOf(authority.enumNames, "Owner") : -1;
            if (ownerIndex >= 0)
            {
                authority.enumValueIndex = ownerIndex;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                Debug.LogWarning("Stage 1: couldn't find NetworkTransform's Authority Mode. " +
                    "Set it to Owner by hand on the Player prefab.");
            }

            if (root.GetComponent<NetworkRigidbody2D>() == null)
            {
                root.AddComponent<NetworkRigidbody2D>();
                Debug.Log("Stage 1: added NetworkRigidbody2D to the Player prefab.");
            }

            if (root.GetComponent<PlayerNetwork>() == null)
            {
                root.AddComponent<PlayerNetwork>();
                Debug.Log("Stage 1: added PlayerNetwork to the Player prefab.");
            }

            // A prefab can't point at scene objects, so these were left as empty slots.
            PlayerHealth health = root.GetComponent<PlayerHealth>();
            if (health != null)
            {
                health.hearts = new Image[0];
            }

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void SetUpNetworkManager(GameObject playerPrefab)
    {
        NetworkManager manager = Object.FindAnyObjectByType<NetworkManager>();
        if (manager == null)
        {
            GameObject managerObject = new GameObject("NetworkManager");
            Undo.RegisterCreatedObjectUndo(managerObject, "Create NetworkManager");
            manager = managerObject.AddComponent<NetworkManager>();
            Debug.Log("Stage 1: added a NetworkManager to the scene.");
        }

        UnityTransport transport = manager.GetComponent<UnityTransport>();
        if (transport == null)
        {
            transport = manager.gameObject.AddComponent<UnityTransport>();
        }

        if (manager.NetworkConfig == null)
        {
            manager.NetworkConfig = new NetworkConfig();
        }
        manager.NetworkConfig.NetworkTransport = transport;
        manager.NetworkConfig.PlayerPrefab = playerPrefab;

        if (manager.GetComponent<NetworkConnectUI>() == null)
        {
            manager.gameObject.AddComponent<NetworkConnectUI>();
        }

        EditorUtility.SetDirty(manager);
        EditorUtility.SetDirty(transport);
    }

    private static void RemoveScenePlayers()
    {
        foreach (PlayerHealth player in Object.FindObjectsByType<PlayerHealth>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (EditorUtility.IsPersistent(player))
            {
                continue;
            }

            GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(player.gameObject);
            if (root == null)
            {
                root = player.gameObject;
            }

            Debug.Log($"Stage 1: removed '{root.name}' from the scene (players are spawned by the NetworkManager now).");
            Undo.DestroyObjectImmediate(root);
        }
    }
}

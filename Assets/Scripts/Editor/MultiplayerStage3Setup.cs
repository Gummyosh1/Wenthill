using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;

// One-time setup for multiplayer Stage 3. Run it from the menu:
//   Tools > Wenthill > Multiplayer Stage 3 Setup
// It is safe to run again.
//
// Networks the thrown hat so the host can run it and everyone sees it:
// NetworkObject and NetworkTransform (host authority).
// Netcode adds it to DefaultNetworkPrefabs on its own.
public static class MultiplayerStage3Setup
{
    private const string HatPrefabPath = "Assets/Prefabs/Projectiles/ThrownHat.prefab";

    [MenuItem("Tools/Wenthill/Multiplayer Stage 3 Setup")]
    public static void Run()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Stage 3 Setup", "Stop Play Mode first.", "OK");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(HatPrefabPath) == null)
        {
            EditorUtility.DisplayDialog("Stage 3 Setup", $"Couldn't find {HatPrefabPath}.", "OK");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(HatPrefabPath);
        try
        {
            if (root.GetComponent<Rigidbody2D>() == null) root.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            if (root.GetComponent<NetworkObject>() == null) root.AddComponent<NetworkObject>();
            if (root.GetComponent<NetworkTransform>() == null) root.AddComponent<NetworkTransform>();
            // No NetworkRigidbody2D: it switches the host's hat to a normal physics body,
            // which made it fall through the floor. The hat only needs its transform synced.
            NetworkRigidbody2D networkRigidbody = root.GetComponent<NetworkRigidbody2D>();
            if (networkRigidbody != null) Object.DestroyImmediate(networkRigidbody, true);
            PrefabUtility.SaveAsPrefabAsset(root, HatPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Stage 3 setup finished: the thrown hat is networked.");
    }
}

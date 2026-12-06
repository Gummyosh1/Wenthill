using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;

// One-time setup for multiplayer Stage 4. Run it from the menu:
//   Tools > Wenthill > Multiplayer Stage 4 Setup
// It is safe to run again.
//
// The thrown hat stops streaming its position (NetworkTransform) and uses HatNetwork
// instead, so it flies off straight away on every screen.
public static class MultiplayerStage4Setup
{
    private const string HatPrefabPath = "Assets/Prefabs/Projectiles/ThrownHat.prefab";

    [MenuItem("Tools/Wenthill/Multiplayer Stage 4 Setup")]
    public static void Run()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Stage 4 Setup", "Stop Play Mode first.", "OK");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(HatPrefabPath) == null)
        {
            EditorUtility.DisplayDialog("Stage 4 Setup", $"Couldn't find {HatPrefabPath}.", "OK");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(HatPrefabPath);
        try
        {
            NetworkTransform networkTransform = root.GetComponent<NetworkTransform>();
            if (networkTransform != null) Object.DestroyImmediate(networkTransform, true);
            if (root.GetComponent<HatNetwork>() == null) root.AddComponent<HatNetwork>();
            PrefabUtility.SaveAsPrefabAsset(root, HatPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Stage 4 setup finished: the thrown hat uses HatNetwork instead of NetworkTransform.");
    }
}

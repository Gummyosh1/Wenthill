using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// On GameManager. In a network game, built towers are placed by the host so every
// player (and every enemy, which the host runs) sees the same towers.
public class TowerNetwork : NetworkBehaviour
{
    private TowerBuilder towerBuilder;
    private readonly List<NetworkObject> placedTowers = new List<NetworkObject>();

    // True while a network game is running (host or joined).
    public static bool IsOnline => NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

    private void Awake()
    {
        towerBuilder = GetComponent<TowerBuilder>();
    }

    // Any player: build a tower here. The host places it for everyone.
    public void RequestPlaceTower(Vector3 position)
    {
        if (IsSpawned)
        {
            PlaceTowerRpc(position);
        }
    }

    [Rpc(SendTo.Server)]
    private void PlaceTowerRpc(Vector3 position)
    {
        if (towerBuilder == null || towerBuilder.newTowerPrefab == null)
        {
            return;
        }

        GameObject tower = Instantiate(towerBuilder.newTowerPrefab, position, Quaternion.identity);
        NetworkObject networkObject = tower.GetComponent<NetworkObject>();
        if (networkObject == null)
        {
            Debug.LogWarning("PlayerTower has no NetworkObject, so only the host sees it. " +
                "Run Tools > Wenthill > Multiplayer Stage 5 Setup.");
            return;
        }
        networkObject.Spawn(true);
        placedTowers.Add(networkObject);
    }

    // Host, on restart: remove every built tower.
    public void ClearTowers()
    {
        if (!IsServer)
        {
            return;
        }

        foreach (NetworkObject tower in placedTowers)
        {
            if (tower != null && tower.IsSpawned)
            {
                tower.Despawn(true);
            }
        }
        placedTowers.Clear();
    }
}

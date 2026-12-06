using Unity.Netcode;
using UnityEngine;

// On GameManager. Lets the host share the level banner, game start, tower health,
// game over and restart with everyone.
public class LevelNetwork : NetworkBehaviour
{
    private LevelManager levelManager;
    private TowerHealth towerHealth;

    // The main tower's health, written by the host.
    private readonly NetworkVariable<int> netTowerHealth = new NetworkVariable<int>(7,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private void Awake()
    {
        levelManager = GetComponent<LevelManager>();
        DamageManager damageManager = GetComponent<DamageManager>();
        if (damageManager != null)
        {
            towerHealth = damageManager.towerHealth;
        }
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            if (towerHealth != null)
            {
                netTowerHealth.Value = towerHealth.towerHealth;
            }
        }
        else
        {
            netTowerHealth.OnValueChanged += OnTowerHealthChanged;
            // Joined mid-game: catch up with the tower's current health.
            if (towerHealth != null)
            {
                towerHealth.ApplyRemoteHealth(netTowerHealth.Value);
            }
        }
    }

    public override void OnNetworkDespawn()
    {
        netTowerHealth.OnValueChanged -= OnTowerHealthChanged;
    }

    private void OnTowerHealthChanged(int previous, int current)
    {
        if (towerHealth != null)
        {
            towerHealth.ApplyRemoteHealth(current);
        }
    }

    // Called by TowerHealth on the host.
    public void SetTowerHealth(int health)
    {
        if (IsSpawned && IsServer)
        {
            netTowerHealth.Value = health;
        }
    }

    // ---------------- Game over and restart ----------------

    public void SendGameOver()
    {
        if (IsSpawned && IsServer)
        {
            GameOverRpc();
        }
    }

    [Rpc(SendTo.NotServer)]
    private void GameOverRpc()
    {
        if (levelManager != null)
        {
            levelManager.endGame();
        }
    }

    // A joined player pressed Restart: ask the host to reset the game.
    public void RequestRestart()
    {
        if (IsSpawned)
        {
            RequestRestartRpc();
        }
    }

    [Rpc(SendTo.Server)]
    private void RequestRestartRpc()
    {
        if (levelManager != null)
        {
            levelManager.RestartGame();
        }
    }

    // The host reset the game: clear game over and bring back Start Game everywhere.
    public void SendGameReset()
    {
        if (IsSpawned && IsServer)
        {
            GameResetRpc();
        }
    }

    [Rpc(SendTo.NotServer)]
    private void GameResetRpc()
    {
        if (levelManager != null)
        {
            levelManager.ResetLocalUI();
        }
    }

    // Called by LevelManager on the host.
    public void SendLevelBanner(int spriteIndex, bool visible)
    {
        if (IsSpawned && IsServer)
        {
            LevelBannerRpc(spriteIndex, visible);
        }
    }

    // A joined player pressed Start Game: ask the host to start the waves.
    public void RequestStart()
    {
        if (IsSpawned)
        {
            RequestStartRpc();
        }
    }

    [Rpc(SendTo.Server)]
    private void RequestStartRpc()
    {
        if (levelManager != null)
        {
            levelManager.StartGame();
        }
    }

    // The host started the game: hide Start Game on every screen.
    public void SendGameStarted()
    {
        if (IsSpawned && IsServer)
        {
            GameStartedRpc();
        }
    }

    [Rpc(SendTo.NotServer)]
    private void GameStartedRpc()
    {
        if (levelManager != null)
        {
            levelManager.HideStartButton();
        }
    }

    [Rpc(SendTo.NotServer)]
    private void LevelBannerRpc(int spriteIndex, bool visible)
    {
        if (levelManager != null)
        {
            levelManager.ShowLevelBanner(spriteIndex, visible);
        }
    }
}

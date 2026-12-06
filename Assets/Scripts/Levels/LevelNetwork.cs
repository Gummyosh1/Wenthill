using Unity.Netcode;
using UnityEngine;

// On GameManager. Lets the host show the level banner on everyone's screen.
public class LevelNetwork : NetworkBehaviour
{
    private LevelManager levelManager;

    private void Awake()
    {
        levelManager = GetComponent<LevelManager>();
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

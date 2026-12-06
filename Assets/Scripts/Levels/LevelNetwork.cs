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

    [Rpc(SendTo.NotServer)]
    private void LevelBannerRpc(int spriteIndex, bool visible)
    {
        if (levelManager != null)
        {
            levelManager.ShowLevelBanner(spriteIndex, visible);
        }
    }
}

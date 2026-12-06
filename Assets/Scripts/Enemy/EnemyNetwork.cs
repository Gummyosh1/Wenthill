using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

// The networked part of an enemy (on the Wasp and Ghost prefabs).
//
// The host runs the enemy for real: AI, physics, damage and death. Everyone else
// sees a copy that the NetworkTransform moves. This script sends the few things
// the transform doesn't cover:
//   - which way it faces (sent on its own so turning is instant, not squashed),
//   - whether a Ghost is faded out (clients need it so their own player passes through),
//   - the hit flash and the death explosion.
public class EnemyNetwork : NetworkBehaviour
{
    private readonly NetworkVariable<bool> netFacingRight = new NetworkVariable<bool>(true);
    private readonly NetworkVariable<bool> netFadedOut = new NetworkVariable<bool>(false);

    private EnemyHealth enemyHealth;
    private GhostMove ghostMove;

    private void Awake()
    {
        enemyHealth = GetComponent<EnemyHealth>();
        ghostMove = GetComponent<GhostMove>();

        // Facing is sent by netFacingRight, so don't sync (and smooth) scale.
        NetworkTransform networkTransform = GetComponent<NetworkTransform>();
        if (networkTransform != null)
        {
            networkTransform.SyncScaleX = false;
            networkTransform.SyncScaleY = false;
            networkTransform.SyncScaleZ = false;
        }
    }

    private void Update()
    {
        if (!IsSpawned)
        {
            return;
        }

        if (IsServer)
        {
            bool facingRight = transform.localScale.x >= 0f;
            if (netFacingRight.Value != facingRight) netFacingRight.Value = facingRight;

            if (ghostMove != null && netFadedOut.Value != ghostMove.IsFadedOut)
            {
                netFadedOut.Value = ghostMove.IsFadedOut;
            }
            return;
        }

        // Client: show what the host decided.
        Vector3 scale = transform.localScale;
        float facing = netFacingRight.Value ? 1f : -1f;
        if (Mathf.Sign(scale.x) != facing)
        {
            scale.x = Mathf.Abs(scale.x) * facing;
            transform.localScale = scale;
        }

        if (ghostMove != null && ghostMove.IsFadedOut != netFadedOut.Value)
        {
            ghostMove.SetFaded(netFadedOut.Value);
        }
    }

    // Called by EnemyHealth on the host when the enemy takes a hit.
    public void SendHitFlash()
    {
        if (IsSpawned && IsServer)
        {
            HitFlashRpc();
        }
    }

    [Rpc(SendTo.NotServer)]
    private void HitFlashRpc()
    {
        if (enemyHealth != null)
        {
            enemyHealth.PlayHitFlash();
        }
    }

    // Called by EnemyHealth on the host when the enemy dies.
    public void SendDeath()
    {
        if (IsSpawned && IsServer)
        {
            PlayDeathRpc();
        }
    }

    // Clients play the explosion. The host removes the enemy for everyone when it ends.
    [Rpc(SendTo.NotServer)]
    private void PlayDeathRpc()
    {
        if (enemyHealth != null)
        {
            enemyHealth.PlayDeathVisuals();
        }
    }
}

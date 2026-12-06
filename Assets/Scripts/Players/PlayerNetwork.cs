using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

// The networked part of a player. Every player prefab has one.
//
// Each player's own machine moves that player (the NetworkTransform is set to
// Owner authority), so platforming has no input delay. Everyone else sees an
// interpolated copy. This script also:
//   - hooks the HUD and camera up to *your* player when it spawns,
//   - spreads players out so they don't all appear on the same spot,
//   - shares the walk/slide animation state and the dash trail, which aren't
//     part of the transform, so other players' animations play on your screen.
public class PlayerNetwork : NetworkBehaviour
{
    // If the scene has no PlayerSpawnPoints, players appear this far apart (to the left).
    private const float SpawnSpacing = 1.5f;
    private const int MaxPlayers = 4;

    // Only the owner writes these; everyone reads them.
    private readonly NetworkVariable<bool> netIsMoving = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<bool> netIsSliding = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    // Which way the player faces. Sent on its own instead of through the transform's
    // scale, because the NetworkTransform smooths scale: a flip from 1 to -1 would
    // squash through 0 on other screens instead of turning around instantly.
    private readonly NetworkVariable<bool> netFacingRight = new NetworkVariable<bool>(
        true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    // Health and alive/dead. Each player's own machine applies hits (the host tells
    // it when an enemy touched it), and everyone else follows these.
    private readonly NetworkVariable<int> netHealth = new NetworkVariable<int>(
        7, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<bool> netAlive = new NetworkVariable<bool>(
        true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<bool> netTrailOn = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    // Player 1 (host), 2, 3, 4. The sprite's color multiplies the art, so white
    // means "no change". Pure red/blue/black would wipe out the art's detail, so
    // these are softened. Change them on the Player prefab's PlayerNetwork component.
    public Color[] playerColors =
    {
        Color.white,                  // Player 1: standard
        new Color(1f, 0.45f, 0.45f),  // Player 2: red
        new Color(0.45f, 0.6f, 1f),   // Player 3: blue
        new Color(0.3f, 0.3f, 0.3f),  // Player 4: black
    };

    private PlayerMove playerMove;
    private TrailRenderer trail;
    private PlayerSlashAttack slashAttack;
    private PlayerHatAttack hatAttack;
    private PlayerHealth playerHealth;

    // The host ignores slash hits on enemies further than this from the attacker
    // (generous, because the host sees the attacker slightly in the past).
    private const float MaxSlashReach = 4f;

    // True if this machine controls this player. Also true when no network game
    // is running at all, so the player still works on its own.
    public bool IsLocal
    {
        get
        {
            if (IsSpawned)
            {
                return IsOwner;
            }
            NetworkManager manager = NetworkManager.Singleton;
            return manager == null || !manager.IsListening;
        }
    }

    private void Awake()
    {
        playerMove = GetComponent<PlayerMove>();
        trail = playerMove != null ? playerMove.trailRenderer : null;
        slashAttack = GetComponent<PlayerSlashAttack>();
        hatAttack = GetComponent<PlayerHatAttack>();
        playerHealth = GetComponent<PlayerHealth>();

        // Facing is sent by netFacingRight instead (see above), so don't sync scale.
        // Set here on every copy, before the player spawns.
        NetworkTransform networkTransform = GetComponent<NetworkTransform>();
        if (networkTransform != null)
        {
            networkTransform.SyncScaleX = false;
            networkTransform.SyncScaleY = false;
            networkTransform.SyncScaleZ = false;
        }
    }

    public override void OnNetworkSpawn()
    {
        gameObject.name = IsOwner ? "Player (You)" : $"Player {OwnerClientId}";

        // Every screen colors each player by their slot (host = Player 1).
        int colorSlot = (int)(OwnerClientId % MaxPlayers);
        PlayerHealth health = GetComponent<PlayerHealth>();
        if (health != null && playerColors != null && colorSlot < playerColors.Length)
        {
            health.SetPlayerColor(playerColors[colorSlot]);
        }

        if (!IsOwner)
        {
            return;
        }

        // Host gets spawn point 1, the first player to join gets point 2, and so on.
        int slot = (int)(OwnerClientId % MaxPlayers);
        firstSpawnPosition = transform.position + Vector3.left * SpawnSpacing * slot;
        MoveTo(GetSpawnPosition(), false);

        // Your hearts, low health vignette, camera and shop follow this player.
        PlayerHud hud = FindAnyObjectByType<PlayerHud>();
        if (hud != null)
        {
            hud.BindLocalPlayer(gameObject);
        }
    }

    // Where this player (re)spawns: their PlayerSpawnPoints point, or a spot near
    // where they first appeared if the scene has none.
    private Vector3 firstSpawnPosition;

    public Vector3 GetSpawnPosition()
    {
        int slot = (int)(OwnerClientId % MaxPlayers);
        Transform spawnPoint = PlayerSpawnPoints.GetSpawnPoint(slot);
        return spawnPoint != null ? spawnPoint.position : firstSpawnPosition;
    }

    // Owner: move this player instantly. With teleport, other screens jump straight
    // there instead of sliding across the map.
    public void MoveTo(Vector3 position, bool teleport)
    {
        if (playerMove != null && playerMove.rb != null)
        {
            playerMove.rb.position = position;
            playerMove.rb.linearVelocity = Vector2.zero;
        }

        NetworkTransform networkTransform = GetComponent<NetworkTransform>();
        if (teleport && IsSpawned && networkTransform != null)
        {
            networkTransform.Teleport(position, transform.rotation, transform.localScale);
        }
        else
        {
            transform.position = position;
        }
    }

    // ---------------- Damage, death and new games ----------------

    // Host: an enemy touched this (other) player. Their own machine applies the hit,
    // because it's the one moving them (knockback) and showing their hearts.
    public void SendHit(int damage, Vector2 hitDirection, float knockbackSpeed, float knockbackLift, float knockbackDuration)
    {
        if (IsSpawned && IsServer && !IsOwner)
        {
            HitRpc(damage, hitDirection, knockbackSpeed, knockbackLift, knockbackDuration);
        }
    }

    [Rpc(SendTo.Owner)]
    private void HitRpc(int damage, Vector2 hitDirection, float knockbackSpeed, float knockbackLift, float knockbackDuration)
    {
        if (playerHealth != null)
        {
            playerHealth.ApplyHit(damage, hitDirection, knockbackSpeed, knockbackLift, knockbackDuration);
        }
    }

    // Host: start a new game for this player (full health, back at their spawn).
    public void SendResetForNewGame()
    {
        if (IsSpawned && IsServer)
        {
            ResetForNewGameRpc();
        }
    }

    [Rpc(SendTo.Owner)]
    private void ResetForNewGameRpc()
    {
        if (playerHealth != null)
        {
            playerHealth.ResetForNewGame();
        }
    }

    // ---------------- Attacks ----------------

    // Owner: show our slash on everyone else's screen (visual only, no damage).
    public void SendSlash(bool right)
    {
        if (IsSpawned && IsOwner)
        {
            SlashVisualRpc(right);
        }
    }

    [Rpc(SendTo.NotMe)]
    private void SlashVisualRpc(bool right)
    {
        if (slashAttack != null)
        {
            slashAttack.PlayVisualOnly(right);
        }
    }

    // Client owner: our slash hit this enemy on our screen. The host checks it and deals the damage.
    public void RequestSlashHit(NetworkObject enemy, Vector2 attackerPosition)
    {
        if (IsSpawned && IsOwner && enemy != null && enemy.IsSpawned)
        {
            SlashHitRpc(enemy, attackerPosition);
        }
    }

    [Rpc(SendTo.Server)]
    private void SlashHitRpc(NetworkObjectReference enemyReference, Vector2 attackerPosition)
    {
        if (slashAttack == null || !enemyReference.TryGet(out NetworkObject enemyObject))
        {
            return;
        }

        // Sanity check: the enemy has to be near this player on the host too.
        if (Vector2.Distance(enemyObject.transform.position, transform.position) > MaxSlashReach)
        {
            return;
        }

        EnemyHealth enemy = enemyObject.GetComponent<EnemyHealth>();
        if (enemy != null)
        {
            slashAttack.ApplyHit(enemy, attackerPosition);
        }
    }

    // Client owner: ask the host to throw our hat (the host runs the hat for everyone).
    public void RequestHatThrow(Vector3 throwPosition, bool right)
    {
        if (IsSpawned && IsOwner)
        {
            ThrowHatRpc(throwPosition, right);
        }
    }

    [Rpc(SendTo.Server)]
    private void ThrowHatRpc(Vector3 throwPosition, bool right)
    {
        if (hatAttack != null)
        {
            hatAttack.ThrowHat(throwPosition, right);
        }
    }

    private void Update()
    {
        if (!IsSpawned || playerMove == null)
        {
            return;
        }

        if (IsOwner)
        {
            // Send our animation state (only when it changes).
            if (netIsMoving.Value != playerMove.isMoving) netIsMoving.Value = playerMove.isMoving;
            if (netIsSliding.Value != playerMove.isSliding) netIsSliding.Value = playerMove.isSliding;
            bool facingRight = playerMove.getIsFacingRight();
            if (netFacingRight.Value != facingRight) netFacingRight.Value = facingRight;
            bool trailOn = trail != null && trail.emitting;
            if (netTrailOn.Value != trailOn) netTrailOn.Value = trailOn;

            if (playerHealth != null)
            {
                if (netHealth.Value != playerHealth.currentHealth) netHealth.Value = playerHealth.currentHealth;
                if (netAlive.Value != playerHealth.isAlive) netAlive.Value = playerHealth.isAlive;
            }
        }
        else
        {
            // Show the other player's animation state.
            playerMove.isMoving = netIsMoving.Value;
            playerMove.isSliding = netIsSliding.Value;
            if (trail != null) trail.emitting = netTrailOn.Value;

            // Health: flash when they get hurt, hide them while they're dead.
            if (playerHealth != null)
            {
                bool wasAlive = playerHealth.isAlive;
                playerHealth.ApplyRemoteState(netHealth.Value, netAlive.Value);

                // Host: if that was the last player standing, it's game over.
                if (IsServer && wasAlive && !netAlive.Value)
                {
                    LevelManager levelManager = FindAnyObjectByType<LevelManager>();
                    if (levelManager != null)
                    {
                        levelManager.CheckAllPlayersDown();
                    }
                }
            }

            // Turn around instantly.
            Vector3 scale = transform.localScale;
            float facing = netFacingRight.Value ? 1f : -1f;
            if (Mathf.Sign(scale.x) != facing)
            {
                scale.x = Mathf.Abs(scale.x) * facing;
                transform.localScale = scale;
            }
        }
    }
}

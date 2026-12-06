using System.Collections.Generic;
using UnityEngine;

// Keeps track of every player in the game, so enemies and attacks never have to
// look a player up by name. Each player's PlayerHealth adds itself when it is
// enabled and removes itself when it is disabled or destroyed.
public static class PlayerRegistry
{
    private static readonly List<PlayerHealth> players = new List<PlayerHealth>();

    public static IReadOnlyList<PlayerHealth> Players => players;

    // Fires when a player joins, so things like faded Ghosts can include them.
    public static event System.Action<PlayerHealth> PlayerAdded;

    // Domain reload is turned off in this project (Enter Play Mode Options), so
    // static lists survive between play sessions. Clear it at the start of each one.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        players.Clear();
        PlayerAdded = null;
    }

    public static void Register(PlayerHealth player)
    {
        if (player == null || players.Contains(player))
        {
            return;
        }

        // Players pass through each other instead of pushing or standing on each other.
        Collider2D newCollider = player.GetComponent<Collider2D>();
        foreach (PlayerHealth other in players)
        {
            Collider2D otherCollider = other != null ? other.GetComponent<Collider2D>() : null;
            if (newCollider != null && otherCollider != null)
            {
                Physics2D.IgnoreCollision(newCollider, otherCollider, true);
            }
        }

        players.Add(player);
        PlayerAdded?.Invoke(player);
    }

    public static void Unregister(PlayerHealth player)
    {
        players.Remove(player);
    }

    // The closest player that is still alive, or null if there isn't one.
    public static PlayerHealth GetNearestPlayer(Vector2 position)
    {
        PlayerHealth nearest = null;
        float nearestDistance = float.MaxValue;

        foreach (PlayerHealth player in players)
        {
            if (player == null || !player.isAlive)
            {
                continue;
            }

            float distance = Vector2.Distance(position, player.transform.position);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = player;
            }
        }

        return nearest;
    }
}

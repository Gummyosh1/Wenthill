using System.Collections.Generic;
using UnityEngine;

// Keeps track of every player in the game, so enemies and attacks never have to
// look a player up by name. Each player's PlayerHealth adds itself when it is
// enabled and removes itself when it is disabled or destroyed.
public static class PlayerRegistry
{
    private static readonly List<PlayerHealth> players = new List<PlayerHealth>();

    public static IReadOnlyList<PlayerHealth> Players => players;

    // Domain reload is turned off in this project (Enter Play Mode Options), so
    // static lists survive between play sessions. Clear it at the start of each one.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        players.Clear();
    }

    public static void Register(PlayerHealth player)
    {
        if (player != null && !players.Contains(player))
        {
            players.Add(player);
        }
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

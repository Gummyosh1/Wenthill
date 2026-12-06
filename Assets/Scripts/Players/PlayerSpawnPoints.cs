using UnityEngine;

// Where players appear. Put this on an object in the scene and give it child
// objects (Spawn 1, Spawn 2, ...). The host uses the first child, the first
// player to join uses the second, and so on. Drag the children around in the
// Scene view to move the spawns.
//
// Create one from: Tools > Wenthill > Create Player Spawn Points
public class PlayerSpawnPoints : MonoBehaviour
{
    // The spawn point for this player slot (0 = host), or null if there are none.
    public static Transform GetSpawnPoint(int slot)
    {
        PlayerSpawnPoints spawns = FindAnyObjectByType<PlayerSpawnPoints>();
        if (spawns == null || spawns.transform.childCount == 0)
        {
            return null;
        }

        // More players than points: wrap around rather than fail.
        return spawns.transform.GetChild(slot % spawns.transform.childCount);
    }

    // Draw the spawn points in the Scene view so they're easy to find and move.
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        foreach (Transform point in transform)
        {
            Gizmos.DrawWireSphere(point.position, 0.3f);
        }
    }
}

using UnityEngine;

public static class PlayerChildFinder
{
    // Finds a child (at any depth) of this player by name. Unlike GameObject.Find,
    // this never returns a point that belongs to a different player.
    public static Transform Find(Transform root, string childName)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == childName)
            {
                return child;
            }
        }

        Debug.LogError($"{root.name} has no child called '{childName}'.");
        return null;
    }
}

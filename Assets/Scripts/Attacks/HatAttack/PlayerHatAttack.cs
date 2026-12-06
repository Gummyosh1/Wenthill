using System;
using UnityEngine;

public class PlayerHatAttack : MonoBehaviour
{
    private PlayerMove playerMove;
    public GameObject hatPrefab;
    [NonSerialized] public GameObject hatInstance;
    private Transform throwPosition;
    private PlayerNetwork playerNetwork;

    public void Start()
    {
        playerMove = GetComponent<PlayerMove>();
        playerNetwork = GetComponent<PlayerNetwork>();
        // Look inside this player only, so each player throws from their own hand.
        throwPosition = PlayerChildFinder.Find(transform, "HatThrowPoint");
    }

    public void attack()
    {
        // In a network game the host runs every hat, so clients ask the host to throw.
        if (NetRole.IsClientOnly)
        {
            if (playerNetwork != null)
            {
                playerNetwork.RequestHatThrow(throwPosition.position, playerMove.getIsFacingRight());
            }
            return;
        }

        ThrowHat(throwPosition.position, playerMove.getIsFacingRight());
    }

    // Runs on the host (or with no network game). One hat per player at a time.
    public void ThrowHat(Vector3 position, bool right)
    {
        if (hatInstance != null)
        {
            return;
        }

        hatInstance = Instantiate(hatPrefab, position, Quaternion.identity);
        HatProjectile hat = hatInstance.GetComponent<HatProjectile>();
        hat.right = right;
        // The hat needs to know who threw it, so only that player can catch it.
        hat.thrower = this;

        // Show it on every screen.
        Unity.Netcode.NetworkObject networkObject = hatInstance.GetComponent<Unity.Netcode.NetworkObject>();
        if (NetRole.IsNetworkServer && networkObject != null)
        {
            networkObject.Spawn(true);
        }
    }
}

using System;
using UnityEngine;

public class PlayerHatAttack : MonoBehaviour
{
    private PlayerMove playerMove;
    public GameObject hatPrefab;
    [NonSerialized] public GameObject hatInstance;
    private Transform throwPosition;

    public void Start()
    {
        playerMove = GetComponent<PlayerMove>();
        // Look inside this player only, so each player throws from their own hand.
        throwPosition = PlayerChildFinder.Find(transform, "HatThrowPoint");
    }

    public void attack()
    {
        if (hatInstance == null)
        {
            hatInstance = Instantiate(hatPrefab, throwPosition.position, Quaternion.identity);
            HatProjectile hat = hatInstance.GetComponent<HatProjectile>();
            hat.right = playerMove.getIsFacingRight();
            // The hat needs to know who threw it, so only that player can catch it.
            hat.thrower = this;
        }
    }
}

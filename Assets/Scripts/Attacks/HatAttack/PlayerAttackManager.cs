using UnityEngine;
using System;

public class PlayerAttackManager : MonoBehaviour
{
    private PlayerHatAttack playerHatAttack;
    private PlayerSlashAttack playerSlashAttack;
    public GameObject shop;

    public void Start()
    {
        playerHatAttack = GetComponent<PlayerHatAttack>();
        playerSlashAttack = GetComponent<PlayerSlashAttack>();
    }

    public void Update()
    {
        if (shop.activeSelf)
        {
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            playerSlashAttack.attack();
        }

        if (Input.GetKeyDown(KeyCode.Q))
        {
            playerHatAttack.attack();
        }
    }
}

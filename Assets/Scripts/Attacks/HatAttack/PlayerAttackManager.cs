using UnityEngine;
using System;

public class PlayerAttackManager : MonoBehaviour
{
    private PlayerHatAttack playerHatAttack;
    private PlayerSlashAttack playerSlashAttack;
    public GameObject shop;
    private LevelManager levelManager;
    private PlayerMove playerMove;

    public void Start()
    {
        playerHatAttack = GetComponent<PlayerHatAttack>();
        playerSlashAttack = GetComponent<PlayerSlashAttack>();
        levelManager = FindAnyObjectByType<LevelManager>();
        playerMove = GetComponent<PlayerMove>();
    }

    public void Update()
    {
        // Only the player you control reads your mouse and keyboard.
        if (playerMove != null && !playerMove.IsLocallyControlled)
        {
            return;
        }

        // No attacking while the shop is open or after the game ends.
        if ((shop != null && shop.activeSelf) || levelManager.isGameOver)
        {
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            playerSlashAttack.attack();
        }

        // Hat throw: the 2 key (top row or number pad).
        if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
        {
            playerHatAttack.attack();
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LevelManager : MonoBehaviour
{
    [NonSerialized] public int currentLevel = 1;
    public Transform rightSpawnTransform;
    public Transform leftSpawnTransform;
    public Transform enemyHolder;

    public GameObject waspPrefab;
    public GameObject ghostPrefab;

    public Sprite[] levelSprites;
    public Image levelHolder;
    public GameObject gameOverGrey;
    public GameObject restartGameButton;
    public Sprite gameOverSprite;

    private float spawnRate = 3f;
    private float spawnDelay = 2f;

    public Coroutine gameplayCoroutine = null;

    // True once the tower or the player dies. The player's movement and attacks check this.
    [NonSerialized] public bool isGameOver = false;

    Dictionary<int, int> enemySpawnCounts = new Dictionary<int, int>
    {
        {1, 1},
        {2, 2},
        {3, 6},
        {4, 10},
        {5, 10}
    };

    private bool rightSpawn = true;

    public void StartGame()
    {
        // In a network game only the host runs the waves. (Enemies become networked
        // in Stage 2; until then they only appear on the host's screen.)
        NetworkManager network = NetworkManager.Singleton;
        if (network != null && network.IsListening && !network.IsServer)
        {
            return;
        }

        if (gameplayCoroutine == null)
        {
            gameplayCoroutine = StartCoroutine(PlayGame());
        }
    }


    private IEnumerator PlayGame()
    {
        while (true)
        {
            levelHolder.sprite = levelSprites[currentLevel - 1];
            levelHolder.gameObject.SetActive(true);
            yield return new WaitForSeconds(3f);
            levelHolder.gameObject.SetActive(false);

            while (enemySpawnCounts[currentLevel] > 0)
            {
                if (rightSpawn)
                {
                    Instantiate(waspPrefab, rightSpawnTransform.position, Quaternion.identity, enemyHolder);
                }
                else
                {
                    Instantiate(waspPrefab, leftSpawnTransform.position, Quaternion.identity, enemyHolder);
                }
                enemySpawnCounts[currentLevel]--;
                rightSpawn = !rightSpawn;
                yield return new WaitForSeconds(spawnRate);
            }
            while (enemyHolder.childCount > 0)
            {
                yield return new WaitForSeconds(0.12f);
            }
            nextLevel(); 
        }
    }

    public void endGame()
    {
        // The tower and the player can both end the game, so only run this once.
        if (isGameOver)
        {
            return;
        }
        isGameOver = true;

        levelHolder.sprite = gameOverSprite;
        levelHolder.gameObject.SetActive(true);
        gameOverGrey.SetActive(true);
        restartGameButton.SetActive(true);
        int totalEnemies = enemyHolder.childCount;
        if (gameplayCoroutine != null)
        {
            StopCoroutine(gameplayCoroutine);
            gameplayCoroutine = null;
        }

        for (int i = 0; i < totalEnemies; i++)
        {
            Destroy(enemyHolder.GetChild(i).gameObject);
        }

    }

    // Hook this up to a Button's OnClick to start over after losing.
    // Reloading the scene puts everything back the way it was when the game
    // first opened: level, enemies, tower and player health, the shop and towers.
    public void RestartGame()
    {
        // Safety net in case anything ever pauses the game (nothing does right now).
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void nextLevel()
    {
        currentLevel++;
    }
}

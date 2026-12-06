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

    // Waves grow with more players: each extra player adds this share of the
    // wave's normal size (0.5 = 2 players get 1.5x the enemies, 4 players 2.5x).
    public float extraEnemiesPerPlayer = 0.5f;

    // The enemies this LevelManager spawned that are still alive.
    private readonly List<GameObject> spawnedEnemies = new List<GameObject>();
    private LevelNetwork levelNetwork;

    private void Awake()
    {
        levelNetwork = GetComponent<LevelNetwork>();
    }

    public void StartGame()
    {
        // In a network game only the host runs the waves; enemies it spawns appear for
        // everyone. A joined player's Start Game asks the host to start.
        if (NetRole.IsClientOnly)
        {
            if (levelNetwork != null)
            {
                levelNetwork.RequestStart();
            }
            return;
        }

        if (gameplayCoroutine == null)
        {
            gameplayCoroutine = StartCoroutine(PlayGame());

            // The game is on: nobody needs Start Game any more.
            HideStartButton();
            if (levelNetwork != null)
            {
                levelNetwork.SendGameStarted();
            }
        }
    }


    private IEnumerator PlayGame()
    {
        while (true)
        {
            SetLevelBanner(currentLevel - 1, true);
            yield return new WaitForSeconds(3f);
            SetLevelBanner(currentLevel - 1, false);

            int waveSize = WaveSizeForPlayers(enemySpawnCounts[currentLevel]);
            for (int i = 0; i < waveSize; i++)
            {
                Transform spawn = rightSpawn ? rightSpawnTransform : leftSpawnTransform;
                SpawnEnemy(waspPrefab, spawn.position);
                rightSpawn = !rightSpawn;
                yield return new WaitForSeconds(spawnRate);
            }

            // Wait for this wave's enemies to be killed or blow up.
            spawnedEnemies.RemoveAll(enemy => enemy == null);
            while (spawnedEnemies.Count > 0)
            {
                yield return new WaitForSeconds(0.12f);
                spawnedEnemies.RemoveAll(enemy => enemy == null);
            }
            nextLevel(); 
        }
    }

    // Start Game lives in the shop window. Hide it once the game is running.
    public void HideStartButton()
    {
        PlayerHud hud = FindAnyObjectByType<PlayerHud>();
        if (hud == null || hud.shop == null)
        {
            return;
        }

        foreach (Transform child in hud.shop.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == "StartGame")
            {
                child.gameObject.SetActive(false);
            }
        }
    }

    private int WaveSizeForPlayers(int baseCount)
    {
        int players = Mathf.Max(1, PlayerRegistry.Players.Count);
        return Mathf.CeilToInt(baseCount * (1f + extraEnemiesPerPlayer * (players - 1)));
    }

    // In a network game, enemies are spawned by the host so they appear for everyone.
    private void SpawnEnemy(GameObject prefab, Vector3 position)
    {
        GameObject enemy;
        if (NetRole.IsNetworkServer)
        {
            // Networked enemies can't sit under EnemyHolder (it isn't networked),
            // so they're tracked in spawnedEnemies instead.
            enemy = Instantiate(prefab, position, Quaternion.identity);
            NetworkObject networkObject = enemy.GetComponent<NetworkObject>();
            if (networkObject != null)
            {
                networkObject.Spawn(true);
            }
            else
            {
                Debug.LogWarning($"{prefab.name} has no NetworkObject, so only the host sees it. " +
                    "Run Tools > Wenthill > Multiplayer Stage 2 Setup.");
            }
        }
        else
        {
            enemy = Instantiate(prefab, position, Quaternion.identity, enemyHolder);
        }
        spawnedEnemies.Add(enemy);
    }

    // Shows or hides the "Level N" banner, on every screen when we're the host.
    private void SetLevelBanner(int spriteIndex, bool visible)
    {
        ShowLevelBanner(spriteIndex, visible);
        if (levelNetwork != null)
        {
            levelNetwork.SendLevelBanner(spriteIndex, visible);
        }
    }

    public void ShowLevelBanner(int spriteIndex, bool visible)
    {
        if (spriteIndex >= 0 && spriteIndex < levelSprites.Length)
        {
            levelHolder.sprite = levelSprites[spriteIndex];
        }
        levelHolder.gameObject.SetActive(visible);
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
        if (gameplayCoroutine != null)
        {
            StopCoroutine(gameplayCoroutine);
            gameplayCoroutine = null;
        }

        // Clients can't remove networked enemies; the host does it for everyone.
        // (Game over itself is shared with every screen in Stage 4.)
        if (!NetRole.IsAuthority)
        {
            return;
        }

        foreach (GameObject enemy in spawnedEnemies)
        {
            if (enemy == null)
            {
                continue;
            }

            NetworkObject networkObject = enemy.GetComponent<NetworkObject>();
            if (networkObject != null && networkObject.IsSpawned)
            {
                networkObject.Despawn(true);
            }
            else
            {
                Destroy(enemy);
            }
        }
        spawnedEnemies.Clear();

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
